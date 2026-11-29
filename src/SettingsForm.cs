using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace CustomFancyZone;

/// <summary>
/// Fenêtre des paramètres, à la PowerToys : dispositions avec aperçu modifiable sur l'écran visé (séparateurs
/// à faire glisser, largeurs en pixels, zoom par zone) et réglages du menu. Enregistre dans layouts.json.
/// </summary>
internal sealed class SettingsForm : Form
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    /// <summary>Écran (ou résolution personnalisée si <paramref name="Area"/> est vide) ; Area en pixels physiques.</summary>
    private sealed record Target(string Label, Size Work, double Scale, Rectangle Area)
    {
        public string? Device { get; init; }
        public override string ToString() => Label;
    }

    private readonly ConfigStore _store;
    private readonly Action<List<string>> _saved;
    private readonly Theme _theme = Theme.Current();
    private readonly List<EditableLayout> _layouts = [];
    private AppConfig _base = new();
    private string? _baseText; // texte exact du fichier lu : les changements y sont appliqués sur place
    private DateTime _loadedWriteTime;
    private string? _fileProblem;
    private bool _dirty, _loading;

    private readonly Button _navLayouts, _navBehavior;
    private readonly Control _layoutsPage, _behaviorPage;

    private readonly ListBox _list = new() { DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false, Dock = DockStyle.Fill };
    private readonly ContextMenuStrip _presets = new();
    private readonly Button _new, _duplicate, _delete, _up, _down;
    private readonly TextBox _name = new() { Width = 260 };
    private readonly ComboBox _target = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 460 };
    private readonly CheckBox _onScreen = new() { AutoSize = true, Text = Strings.ShowOnScreen, Margin = new Padding(12, 5, 4, 0) };
    private ZoneOverlayForm? _overlay;
    private readonly FlowLayoutPanel _custom = Flow();
    private readonly NumericUpDown _customWidth = Number(320, 16384, 5120);
    private readonly NumericUpDown _customHeight = Number(240, 16384, 1440);
    private readonly NumericUpDown _customTaskbar = Number(0, 400, 48);
    private readonly LayoutPreview _preview = new() { Dock = DockStyle.Fill, MinimumSize = new Size(300, 200) };
    private readonly TextBox _pixels = new() { Width = 240 };
    private readonly Button _applyPixels;
    private readonly Label _pixelsHint = Hint("");
    private readonly Label _zoneTitle = new() { AutoSize = true, Margin = new Padding(0, 6, 12, 0) };
    private readonly CheckBox _zoomOn = new() { AutoSize = true, Text = Strings.ZoomWindow, Margin = new Padding(0, 5, 4, 0) };
    private readonly NumericUpDown _zoom = Number(25, 500, 100);
    private readonly Button _splitLeftRight, _splitTopBottom, _deleteZone;
    private readonly ListView _zones = new()
    {
        View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
        HeaderStyle = ColumnHeaderStyle.Nonclickable, Dock = DockStyle.Fill, OwnerDraw = true,
    };

    private readonly NumericUpDown _hoverDelay = Number(0, 10000, 400);
    private readonly NumericUpDown _hideDelay = Number(0, 10000, 350);
    private readonly NumericUpDown _columns = Number(1, 20, 3);
    private readonly NumericUpDown _tileWidth = Number(32, 512, 96);
    private readonly NumericUpDown _gap = Number(0, 200, 0);
    private readonly CheckBox _showPreview = Check(Strings.ShowPreview);
    private readonly CheckBox _showNames = Check(Strings.ShowNames);
    private readonly CheckBox _snapAssist = Check(Strings.SnapAssist);
    private readonly CheckBox _showZoomBar = Check(Strings.ShowZoomBar);
    private readonly CheckBox _debugLog = Check(Strings.DebugLog);

    private readonly Label _status = new() { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Button _openJson, _discard, _save;

    public SettingsForm(ConfigStore store, Action<List<string>> saved)
    {
        _store = store;
        _saved = saved;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = SystemFonts.MessageBoxFont ?? Font;
        Text = Strings.SettingsTitle;
        Icon = AppIcon.Create();
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1200, 780);
        MinimumSize = new Size(960, 680);
        KeyPreview = true;

        _navLayouts = NavButton(Strings.NavLayouts);
        _navBehavior = NavButton(Strings.NavBehavior);
        _new = Btn(Strings.NewLayout, (s, _) => _presets.Show((Control)s!, new Point(0, ((Control)s!).Height)));
        _duplicate = Btn(Strings.Duplicate, (_, _) => DuplicateLayout());
        _delete = Btn(Strings.Delete, (_, _) => DeleteLayout());
        _up = Btn("↑", (_, _) => MoveLayout(-1));
        _down = Btn("↓", (_, _) => MoveLayout(1));
        _applyPixels = Btn(Strings.Apply, (_, _) => ApplyPixels());
        _splitLeftRight = Btn(Strings.SplitLeftRight, (_, _) => SplitZone(true));
        _splitTopBottom = Btn(Strings.SplitTopBottom, (_, _) => SplitZone(false));
        _deleteZone = Btn(Strings.DeleteZone, (_, _) => DeleteZone());
        _openJson = Btn(Strings.OpenJson, (_, _) => OpenJson());
        _discard = Btn(Strings.Discard, (_, _) => LoadFromDisk(_list.SelectedIndex));
        _save = Btn(Strings.Save, (_, _) => Save());
        _save.Font = new Font(Font, FontStyle.Bold);

        _layoutsPage = BuildLayoutsPage();
        _behaviorPage = BuildBehaviorPage();
        var content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 16, 24, 8) };
        content.Controls.Add(_layoutsPage);
        content.Controls.Add(_behaviorPage);

        var nav = new FlowLayoutPanel
        {
            Dock = DockStyle.Left, Width = 200, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = new Padding(8, 16, 8, 8), Tag = "nav",
        };
        nav.Controls.Add(new Label
        {
            Text = "CustomFancyZone", AutoSize = true, Margin = new Padding(8, 0, 0, 16),
            Font = new Font(Font.FontFamily, 11f, FontStyle.Bold),
        });
        nav.Controls.Add(_navLayouts);
        nav.Controls.Add(_navBehavior);

        var bottom = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 4, Padding = new Padding(24, 8, 24, 12),
        };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++) bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.Controls.Add(_status, 0, 0);
        bottom.Controls.Add(_openJson, 1, 0);
        bottom.Controls.Add(_discard, 2, 0);
        bottom.Controls.Add(_save, 3, 0);

        Controls.Add(content);
        Controls.Add(nav);
        Controls.Add(bottom);
        ResumeLayout(false);
        PerformLayout();

        foreach (var (name, zones) in LayoutMath.Presets())
            _presets.Items.Add(name, null, (_, _) => AddLayout(EditableLayout.Create(name, zones)));

        WireEvents();
        ApplyTheme(this);
        ShowPage(_layoutsPage);
        LoadFromDisk(0);
    }

    // ---------------------------------------------------------------- Construction

    private Control BuildLayoutsPage()
    {
        var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 270));
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var header = Header(Strings.NavLayouts, Strings.LayoutsIntro);
        page.Controls.Add(header, 0, 0);
        page.SetColumnSpan(header, 2);

        var left = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Margin = new Padding(0, 0, 16, 0) };
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.Controls.Add(_list, 0, 0);
        var listButtons = Flow();
        listButtons.Controls.AddRange([_new, _duplicate, _delete, _up, _down]);
        left.Controls.Add(listButtons, 0, 1);
        page.Controls.Add(left, 0, 1);

        var editor = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Margin = Padding.Empty };
        editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));

        var nameRow = Flow();
        nameRow.Controls.Add(FieldLabel(Strings.LayoutName, _name));
        nameRow.Controls.Add(_name);
        editor.Controls.Add(nameRow, 0, 0);

        var targetRow = Flow();
        targetRow.Controls.Add(FieldLabel(Strings.TargetDisplay, _target));
        targetRow.Controls.Add(_target);
        targetRow.Controls.Add(_onScreen);
        _custom.Controls.Add(FieldLabel(Strings.CustomWidth, _customWidth));
        _custom.Controls.Add(_customWidth);
        _custom.Controls.Add(FieldLabel(Strings.CustomHeight, _customHeight));
        _custom.Controls.Add(_customHeight);
        _custom.Controls.Add(FieldLabel(Strings.CustomTaskbar, _customTaskbar));
        _custom.Controls.Add(_customTaskbar);
        targetRow.Controls.Add(_custom);
        editor.Controls.Add(targetRow, 0, 1);

        _preview.AccessibleName = Strings.NavLayouts;
        editor.Controls.Add(_preview, 0, 2);
        editor.Controls.Add(Hint(Strings.PreviewHint), 0, 3);

        var pixelsRow = Flow();
        pixelsRow.Controls.Add(FieldLabel(Strings.ColumnWidths, _pixels));
        pixelsRow.Controls.Add(_pixels);
        pixelsRow.Controls.Add(_applyPixels);
        _pixelsHint.Margin = new Padding(8, 7, 0, 0);
        pixelsRow.Controls.Add(_pixelsHint);
        editor.Controls.Add(pixelsRow, 0, 4);

        var zoneRow = Flow();
        _zoneTitle.Font = new Font(Font, FontStyle.Bold);
        _zoom.Width = 70;
        _zoom.AccessibleName = Strings.ZoomWindow;
        zoneRow.Controls.AddRange([_zoneTitle, _zoomOn, _zoom, new Label { Text = "%", AutoSize = true, Margin = new Padding(2, 6, 16, 0) },
            _splitLeftRight, _splitTopBottom, _deleteZone]);
        editor.Controls.Add(zoneRow, 0, 5);

        foreach (var column in new[] { Strings.ColumnZone, Strings.ColumnPosition, Strings.ColumnSize, Strings.ColumnPercent,
                     Strings.ColumnWindow, Strings.ColumnZoom })
            _zones.Columns.Add(column);
        editor.Controls.Add(_zones, 0, 6);
        page.Controls.Add(editor, 1, 1);

        // Les lignes à largeur automatique repoussent sinon la colonne au-delà de la fenêtre au lieu de passer à la ligne.
        var hint = (Label)editor.GetControlFromPosition(0, 3)!;
        void Cap()
        {
            int width = Math.Max(100, page.ClientSize.Width - page.GetColumnWidths()[0] - editor.Margin.Horizontal);
            foreach (var row in new[] { nameRow, targetRow, pixelsRow, zoneRow }) row.MaximumSize = new Size(width, 0);
            hint.MaximumSize = _pixelsHint.MaximumSize = new Size(width, 0);
        }
        page.SizeChanged += (_, _) => Cap();
        return page;
    }

    private Control BuildBehaviorPage()
    {
        var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        int row = 0;
        var header = Header(Strings.NavBehavior, Strings.BehaviorIntro);
        page.Controls.Add(header, 0, row++);
        page.SetColumnSpan(header, 2);

        void NumberRow(string label, NumericUpDown input, string? hint)
        {
            input.Width = 90;
            page.Controls.Add(FieldLabel(label, input), 0, row);
            var cell = Flow();
            cell.Controls.Add(input);
            if (hint is not null)
            {
                var h = Hint(hint);
                h.Margin = new Padding(8, 7, 0, 0);
                cell.Controls.Add(h);
            }
            page.Controls.Add(cell, 1, row++);
        }

        NumberRow(Strings.HoverDelay, _hoverDelay, Strings.HoverDelayHint);
        NumberRow(Strings.HideDelay, _hideDelay, Strings.HideDelayHint);
        NumberRow(Strings.Columns, _columns, null);
        NumberRow(Strings.TileWidth, _tileWidth, null);
        NumberRow(Strings.ZoneGap, _gap, Strings.ZoneGapHint);
        foreach (var check in new[] { _showPreview, _showNames, _snapAssist, _showZoomBar, _debugLog })
        {
            check.Margin = new Padding(3, 10, 3, 0);
            page.Controls.Add(check, 0, row);
            page.SetColumnSpan(check, 2);
            row++;
        }
        page.RowCount = row + 1;
        return page;
    }

    private Control Header(string title, string intro)
    {
        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 12),
        };
        panel.Controls.Add(new Label { Text = title, AutoSize = true, Font = new Font(Font.FontFamily, 18f, FontStyle.Bold) });
        panel.Controls.Add(Hint(intro));
        return panel;
    }

    private static FlowLayoutPanel Flow() => new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Dock = DockStyle.Fill,
        Margin = new Padding(0, 2, 0, 2),
    };

    private static NumericUpDown Number(int min, int max, int value) =>
        new() { Minimum = min, Maximum = max, Value = value, Width = 80, TextAlign = HorizontalAlignment.Right };

    private static CheckBox Check(string text) => new() { Text = text, AutoSize = true };

    private static Label Hint(string text) =>
        new() { Text = text, AutoSize = true, Tag = "hint", Margin = new Padding(0, 4, 0, 4), MaximumSize = new Size(900, 0) };

    private static Label FieldLabel(string text, Control target)
    {
        target.AccessibleName ??= text;
        return new Label { Text = text, AutoSize = true, Margin = new Padding(0, 7, 6, 0) };
    }

    private static Button Btn(string text, EventHandler click)
    {
        var b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 2, 8, 2) };
        b.Click += click;
        return b;
    }

    private Button NavButton(string text)
    {
        var b = new Button
        {
            Text = "   " + text, Width = 180, Height = 36, TextAlign = ContentAlignment.MiddleLeft, Tag = "nav",
            Margin = new Padding(0, 2, 0, 2), AccessibleName = text,
        };
        b.Click += (_, _) => ShowPage(b == _navLayouts ? _layoutsPage : _behaviorPage);
        b.Paint += (_, e) =>
        {
            if (b.Tag is not "nav-active") return;
            int w = b.LogicalToDeviceUnits(3), h = b.Height / 2;
            using var accent = new SolidBrush(_theme.Accent);
            e.Graphics.FillRectangle(accent, b.LogicalToDeviceUnits(4), (b.Height - h) / 2, w, h);
        };
        return b;
    }

    private void WireEvents()
    {
        _list.DrawItem += DrawLayoutItem;
        _list.SelectedIndexChanged += (_, _) => ShowSelectedLayout();
        _name.TextChanged += (_, _) =>
        {
            if (_loading || Current is not EditableLayout layout) return;
            layout.Name = _name.Text;
            _list.Invalidate();
            MarkDirty();
        };
        _target.SelectedIndexChanged += (_, _) => TargetChanged();
        foreach (var n in new[] { _customWidth, _customHeight, _customTaskbar }) n.ValueChanged += (_, _) => TargetChanged();
        _preview.ZonesChanged += () =>
        {
            MarkDirty();
            RefreshZones();
        };
        _preview.SelectionChanged += () =>
        {
            SyncZoneSelection();
            UpdateOverlay();
        };
        _onScreen.CheckedChanged += (_, _) => UpdateOverlay();
        Activated += (_, _) => UpdateOverlay();
        Resize += (_, _) => UpdateOverlay();
        FormClosed += (_, _) =>
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplaysChanged;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged -= PreferenceChanged;
            _overlay?.Dispose();
            _overlay = null;
        };
        _zones.SelectedIndexChanged += (_, _) =>
        {
            if (_loading || _zones.SelectedIndices.Count == 0) return;
            _preview.SelectZone(_zones.SelectedIndices[0]);
        };
        _zones.DrawColumnHeader += (_, e) =>
        {
            using var back = new SolidBrush(_theme.Background);
            e.Graphics.FillRectangle(back, e.Bounds);
            TextRenderer.DrawText(e.Graphics, e.Header?.Text, _zones.Font, Rectangle.Inflate(e.Bounds, -4, 0), _theme.SubText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        };
        _zones.DrawItem += (_, e) => e.DrawDefault = true;
        _zones.DrawSubItem += (_, e) => e.DrawDefault = true;
        _pixels.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            ApplyPixels();
        };
        _zoomOn.CheckedChanged += (_, _) => ZoomChanged();
        _zoom.ValueChanged += (_, _) => ZoomChanged();
        foreach (var n in new[] { _hoverDelay, _hideDelay, _columns, _tileWidth, _gap }) n.ValueChanged += (_, _) => MarkDirty();
        _gap.ValueChanged += (_, _) => TargetChanged();
        foreach (var c in new[] { _showPreview, _showNames, _snapAssist, _showZoomBar, _debugLog }) c.CheckedChanged += (_, _) => MarkDirty();
    }

    // ---------------------------------------------------------------- Thème

    private void ApplyTheme(Control root)
    {
        var nav = _theme.Dark ? Color.FromArgb(0x20, 0x20, 0x20) : Color.FromArgb(0xEB, 0xEB, 0xEB);
        void Apply(Control c, Color back)
        {
            if (c.Tag is "nav") back = nav;
            switch (c)
            {
                case TextBox or NumericUpDown or ComboBox or ListBox or ListView:
                    c.BackColor = _theme.Tile;
                    c.ForeColor = _theme.Text;
                    if (c is TextBox t) t.BorderStyle = BorderStyle.FixedSingle;
                    if (c is ListBox l) l.BorderStyle = BorderStyle.None;
                    if (c is ComboBox cb) cb.FlatStyle = FlatStyle.Flat;
                    break;
                case Button b:
                    b.FlatStyle = FlatStyle.Flat;
                    b.UseVisualStyleBackColor = false;
                    bool primary = b == _save;
                    bool navButton = b.Tag is "nav" or "nav-active";
                    b.BackColor = primary ? _theme.Accent : navButton ? nav : _theme.Tile;
                    b.ForeColor = primary ? Contrast(_theme.Accent) : _theme.Text;
                    b.FlatAppearance.BorderColor = primary ? _theme.Accent : navButton ? nav : _theme.TileBorder;
                    b.FlatAppearance.MouseOverBackColor = primary ? ControlPaint.Light(_theme.Accent, 0.15f) : _theme.TileHot;
                    break;
                default:
                    c.BackColor = back;
                    c.ForeColor = c.Tag is "hint" ? _theme.SubText : _theme.Text;
                    break;
            }
            foreach (Control child in c.Controls) Apply(child, back);
        }
        Apply(root, _theme.Background);
        _preview.BackColor = _theme.Background;
    }

    private static Color Contrast(Color c) => c.R * 0.299 + c.G * 0.587 + c.B * 0.114 > 150 ? Color.Black : Color.White;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark = _theme.Dark ? 1 : 0;
        Native.DwmSetWindowAttribute(Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        _list.ItemHeight = Math.Min(255, _list.LogicalToDeviceUnits(48));
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        _list.ItemHeight = Math.Min(255, _list.LogicalToDeviceUnits(48));
    }

    private void ShowPage(Control page)
    {
        _layoutsPage.Visible = page == _layoutsPage;
        _behaviorPage.Visible = page == _behaviorPage;
        _navLayouts.Tag = page == _layoutsPage ? "nav-active" : "nav";
        _navBehavior.Tag = page == _behaviorPage ? "nav-active" : "nav";
        foreach (var b in new[] { _navLayouts, _navBehavior })
        {
            b.Font = new Font(Font, b.Tag is "nav-active" ? FontStyle.Bold : FontStyle.Regular);
            b.BackColor = b.Tag is "nav-active" ? _theme.TileHot : (_theme.Dark ? Color.FromArgb(0x20, 0x20, 0x20) : Color.FromArgb(0xEB, 0xEB, 0xEB));
            b.FlatAppearance.BorderColor = b.BackColor;
            b.AccessibleDescription = b.Tag is "nav-active" ? "selected" : null;
            b.Invalidate();
        }
    }

    // ---------------------------------------------------------------- Chargement

    private EditableLayout? Current =>
        _list.SelectedIndex >= 0 && _list.SelectedIndex < _layouts.Count ? _layouts[_list.SelectedIndex] : null;

    private void LoadFromDisk(int select)
    {
        var cfg = _store.ReadFile(out var text, out var error);
        _fileProblem = cfg is null ? Strings.FileUnreadable(error ?? "?") : null;
        _baseText = cfg is null ? null : text;
        cfg ??= Clone(_store.Config);
        _base = cfg;
        _loadedWriteTime = WriteTime();

        _loading = true;
        _layouts.Clear();
        for (int i = 0; i < cfg.Layouts.Count; i++) _layouts.Add(EditableLayout.FromDef(cfg.Layouts[i], i));
        _list.Items.Clear();
        foreach (var layout in _layouts) _list.Items.Add(layout);
        _hoverDelay.Value = Clamp(_hoverDelay, cfg.HoverDelayMs);
        _hideDelay.Value = Clamp(_hideDelay, cfg.HideDelayMs);
        _columns.Value = Clamp(_columns, cfg.Columns);
        _tileWidth.Value = Clamp(_tileWidth, cfg.TileWidth);
        _gap.Value = Clamp(_gap, cfg.ZoneGap);
        _showPreview.Checked = cfg.ShowPreview;
        _showNames.Checked = cfg.ShowNames;
        _snapAssist.Checked = cfg.SnapAssist;
        _showZoomBar.Checked = cfg.ShowZoomBar;
        _debugLog.Checked = cfg.DebugLog;
        _loading = false;

        if (_layouts.Count > 0) _list.SelectedIndex = Math.Clamp(select, 0, _layouts.Count - 1);
        else ShowSelectedLayout();
        SetDirty(false);
    }

    private static bool SameLayoutList(AppConfig a, AppConfig b) =>
        a.Layouts.Select(l => l.Name).SequenceEqual(b.Layouts.Select(l => l.Name));

    private static decimal Clamp(NumericUpDown n, int value) => Math.Clamp(value, n.Minimum, n.Maximum);

    private static AppConfig Clone(AppConfig cfg) => JsonSerializer.Deserialize<AppConfig>(JsonSerializer.Serialize(cfg))!;

    private DateTime WriteTime() => File.Exists(_store.FilePath) ? File.GetLastWriteTimeUtc(_store.FilePath) : DateTime.MinValue;

    /// <summary>Appelé quand l'outil a relu layouts.json (modifié ailleurs, ou après notre enregistrement).</summary>
    public void StoreReloaded()
    {
        if (WriteTime() == _loadedWriteTime || _dirty) return;
        LoadFromDisk(_list.SelectedIndex);
        _status.Text = Strings.ReloadedFromDisk;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        FillTargets(Screen.PrimaryScreen?.DeviceName);
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplaysChanged;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += PreferenceChanged;
        _preview.Focus();
    }

    /// <summary>Barre des tâches déplacée, redimensionnée ou masquée : la zone de travail change sans WM_DISPLAYCHANGE.</summary>
    private void PreferenceChanged(object? sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (e.Category == Microsoft.Win32.UserPreferenceCategory.Desktop) DisplaysChanged(sender, e);
    }

    private string? _selectedDevice;

    /// <summary>Écrans branchés, débranchés ou redimensionnés : la liste est refaite en gardant l'écran choisi.</summary>
    private void DisplaysChanged(object? sender, EventArgs e)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(() => DisplaysChanged(sender, e));
            return;
        }
        bool custom = CustomTarget;
        FillTargets(_selectedDevice ?? Screen.PrimaryScreen?.DeviceName);
        if (custom) _target.SelectedIndex = _target.Items.Count - 1;
    }

    private void FillTargets(string? device)
    {
        _loading = true;
        _target.Items.Clear();
        int selected = -1, primary = 0;
        var screens = Screen.AllScreens.OrderBy(s => s.Bounds.X).ThenBy(s => s.Bounds.Y).ToArray();
        for (int i = 0; i < screens.Length; i++)
        {
            var s = screens[i];
            var center = new Native.POINT(s.Bounds.X + s.Bounds.Width / 2, s.Bounds.Y + s.Bounds.Height / 2);
            double scale = Native.ScaleOf(Native.MonitorFromPoint(center, Native.MONITOR_DEFAULTTONEAREST));
            _target.Items.Add(new Target(Strings.DisplayItem(i + 1, s.Bounds.Size, s.Primary, s.WorkingArea.Size), s.WorkingArea.Size, scale, s.WorkingArea)
            {
                Device = s.DeviceName,
            });
            if (s.DeviceName == device) selected = i;
            if (s.Primary) primary = i;
        }
        _target.Items.Add(new Target(Strings.CustomDisplay, Size.Empty, 1, Rectangle.Empty));
        _target.SelectedIndex = selected >= 0 ? selected : primary;
        _loading = false;
        TargetChanged();
    }

    // ---------------------------------------------------------------- Écran visé

    private bool CustomTarget => _target.SelectedItem is Target { Work.IsEmpty: true };

    private Size Work => _target.SelectedItem is Target { Work.IsEmpty: false } t
        ? t.Work
        : new Size((int)_customWidth.Value, Math.Max(1, (int)(_customHeight.Value - _customTaskbar.Value)));

    private double TargetScale => _target.SelectedItem is Target t ? t.Scale : 1;

    private int GapPixels => (int)Math.Round((double)_gap.Value * TargetScale);

    private void TargetChanged()
    {
        if (_loading) return;
        _custom.Visible = CustomTarget;
        _onScreen.Enabled = !CustomTarget;
        if (_target.SelectedItem is Target { Device: not null } t) _selectedDevice = t.Device;
        _preview.SetTarget(Work, GapPixels, _theme);
        RefreshZones();
    }

    /// <summary>Montre (ou cache) la disposition choisie en taille réelle sur l'écran visé.</summary>
    private void UpdateOverlay()
    {
        if (_loading) return;
        bool show = _onScreen.Checked && Visible && WindowState != FormWindowState.Minimized &&
                    _target.SelectedItem is Target { Area.IsEmpty: false } && Current is { Invalid: false };
        if (!show)
        {
            _overlay?.Hide();
            return;
        }
        var area = ((Target)_target.SelectedItem!).Area;
        var local = new Rectangle(Point.Empty, area.Size);
        var zones = Current!.Zones.Select(z => WindowPlacer.ZoneRect(z.ToFraction(), local, GapPixels)).ToList();
        _overlay ??= new ZoneOverlayForm();
        _overlay.ShowZones(area, zones, _preview.SelectedZone, TargetScale, _theme, Handle);
    }

    // ---------------------------------------------------------------- Disposition choisie

    private void ShowSelectedLayout()
    {
        var layout = Current;
        bool wasLoading = _loading;
        _loading = true;
        _name.Text = layout?.Name ?? "";
        _name.Enabled = layout is not null;
        _preview.SetLayout(layout);
        _loading = wasLoading;
        bool editable = layout is { Invalid: false };
        _pixels.Enabled = _applyPixels.Enabled = editable;
        _duplicate.Enabled = editable;
        _delete.Enabled = layout is not null;
        _up.Enabled = _list.SelectedIndex > 0;
        _down.Enabled = _list.SelectedIndex >= 0 && _list.SelectedIndex < _layouts.Count - 1;
        RefreshZones();
    }

    /// <summary>Met à jour la largeur des colonnes, le tableau des zones et la zone choisie.</summary>
    private void RefreshZones()
    {
        if (_loading) return;
        var layout = Current;
        var work = Work;
        _list.Invalidate();
        _zones.BeginUpdate();
        _zones.Items.Clear();
        if (layout is { Invalid: false })
        {
            var widths = LayoutMath.ColumnPixels(layout.Zones, work.Width);
            _pixels.Text = widths is null ? "" : string.Join(" / ", widths);
            SetPixelsHint(widths is null ? Strings.NotColumns + " " + Strings.ColumnsHint(work.Width) : Strings.ColumnsHint(work.Width), false);
            for (int i = 0; i < layout.Zones.Count; i++)
            {
                var z = layout.Zones[i];
                int x = LayoutMath.Px(z.X, work.Width), y = LayoutMath.Px(z.Y, work.Height);
                int w = LayoutMath.Px(z.Right, work.Width) - x, h = LayoutMath.Px(z.Bottom, work.Height) - y;
                var window = WindowPlacer.ZoneRect(z.ToFraction(), new Rectangle(Point.Empty, work), GapPixels);
                _zones.Items.Add(new ListViewItem([
                    (i + 1).ToString(CultureInfo.CurrentCulture), $"{x}, {y}", $"{w} × {h}",
                    $"{z.W:0.##} % × {z.H:0.##} %", $"{window.Width} × {window.Height}",
                    layout.Zoom[i] is int zoom ? $"{zoom} %" : "—",
                ]));
            }
        }
        else
        {
            _pixels.Text = "";
            SetPixelsHint(layout is null ? "" : Strings.InvalidLayout(layout.Problem!), false);
        }
        SizeZoneColumns();
        _zones.EndUpdate();
        SyncZoneSelection();
        UpdateOverlay();
    }

    /// <summary>Colonnes assez larges pour leur titre (dessiné avec une marge) et leur contenu ; la dernière remplit.</summary>
    private void SizeZoneColumns()
    {
        int pad = LogicalToDeviceUnits(20);
        for (int c = 0; c < _zones.Columns.Count; c++)
        {
            var column = _zones.Columns[c];
            if (c == _zones.Columns.Count - 1)
            {
                column.Width = -2; // LVSCW_AUTOSIZE_USEHEADER : jusqu'au bord
                continue;
            }
            int width = TextRenderer.MeasureText(column.Text, _zones.Font).Width;
            foreach (ListViewItem item in _zones.Items)
                width = Math.Max(width, TextRenderer.MeasureText(item.SubItems[c].Text, _zones.Font).Width);
            column.Width = width + pad;
        }
    }

    private void SyncZoneSelection()
    {
        var layout = Current;
        int index = _preview.SelectedZone;
        bool has = layout is { Invalid: false } && index >= 0 && index < layout.Zones.Count;
        bool wasLoading = _loading;
        _loading = true;
        _zoneTitle.Text = has ? Strings.SelectedZone(index + 1) : "";
        _zoomOn.Enabled = _zoom.Enabled = has;
        _splitLeftRight.Enabled = _splitTopBottom.Enabled = has;
        _deleteZone.Enabled = has && layout!.Zones.Count > 1;
        _zoomOn.Checked = has && layout!.Zoom[index] is not null;
        _zoom.Value = has && layout!.Zoom[index] is int zoom ? zoom : 100;
        _zoom.Enabled = has && _zoomOn.Checked;
        if (has && index < _zones.Items.Count)
        {
            _zones.Items[index].Selected = true;
            _zones.Items[index].Focused = true;
            _zones.EnsureVisible(index);
        }
        _loading = wasLoading;
    }

    private void SetPixelsHint(string text, bool error)
    {
        _pixelsHint.Text = text;
        _pixelsHint.ForeColor = error ? (_theme.Dark ? Color.FromArgb(0xFF, 0x99, 0xA4) : Color.FromArgb(0xC4, 0x2B, 0x1C)) : _theme.SubText;
    }

    private void ApplyPixels()
    {
        if (Current is not { Invalid: false } layout) return;
        int total = Work.Width;
        if (!LayoutMath.TryParsePixels(_pixels.Text, out var widths))
        {
            SetPixelsHint(Strings.PixelsInvalid, true);
            return;
        }
        if (widths.Any(w => w < LayoutMath.MinZonePixels))
        {
            SetPixelsHint(Strings.PixelsTooSmall, true);
            return;
        }
        if (widths.Sum() != total)
        {
            SetPixelsHint(Strings.PixelsSum(widths.Sum(), total), true);
            return;
        }

        var columns = LayoutMath.ColumnsFromPixels(widths);
        // Mêmes colonnes en nombre : chaque colonne garde son zoom (de gauche à droite).
        var oldZoom = LayoutMath.ColumnPixels(layout.Zones, total)?.Length == widths.Length
            ? layout.Zones.Select((z, i) => (z.X, Zoom: layout.Zoom[i])).OrderBy(p => p.X).Select(p => p.Zoom).ToList()
            : widths.Select(_ => (int?)null).ToList();
        layout.Zones.Clear();
        layout.Zones.AddRange(columns);
        layout.Zoom.Clear();
        layout.Zoom.AddRange(oldZoom);
        layout.MarkEdited();
        _preview.ZonesReplaced(_preview.SelectedZone);
        MarkDirty();
        RefreshZones();
    }

    private void ZoomChanged()
    {
        if (_loading || Current is not { Invalid: false } layout || _preview.SelectedZone < 0) return;
        _zoom.Enabled = _zoomOn.Checked;
        layout.Zoom[_preview.SelectedZone] = _zoomOn.Checked ? (int)_zoom.Value : null;
        layout.MarkEdited();
        _preview.Invalidate();
        MarkDirty();
        RefreshZones();
    }

    private void SplitZone(bool leftRight)
    {
        if (Current is not { Invalid: false } layout || _preview.SelectedZone < 0) return;
        if (!LayoutMath.Split(layout.Zones, layout.Zoom, _preview.SelectedZone, leftRight, Work))
        {
            _status.Text = Strings.ZoneTooSmallToSplit;
            return;
        }
        layout.MarkEdited();
        _preview.ZonesReplaced(_preview.SelectedZone);
        MarkDirty();
        RefreshZones();
    }

    private void DeleteZone()
    {
        if (Current is not { Invalid: false, Zones.Count: > 1 } layout || _preview.SelectedZone < 0) return;
        int index = _preview.SelectedZone;
        layout.Zones.RemoveAt(index);
        layout.Zoom.RemoveAt(index);
        layout.MarkEdited();
        _preview.ZonesReplaced(Math.Min(index, layout.Zones.Count - 1));
        MarkDirty();
        RefreshZones();
    }

    // ---------------------------------------------------------------- Liste des dispositions

    private void AddLayout(EditableLayout layout)
    {
        int index = _list.SelectedIndex < 0 ? _layouts.Count : _list.SelectedIndex + 1;
        _layouts.Insert(index, layout);
        _list.Items.Insert(index, layout);
        _list.SelectedIndex = index;
        MarkDirty();
        _name.Focus();
        _name.SelectAll();
    }

    private void DuplicateLayout()
    {
        if (Current is { Invalid: false } layout) AddLayout(layout.Duplicate(Strings.CopyName(layout.Name)));
    }

    private void DeleteLayout()
    {
        int index = _list.SelectedIndex;
        if (index < 0) return;
        _layouts.RemoveAt(index);
        _list.Items.RemoveAt(index);
        if (_layouts.Count > 0) _list.SelectedIndex = Math.Min(index, _layouts.Count - 1);
        else ShowSelectedLayout();
        MarkDirty();
    }

    private void MoveLayout(int direction)
    {
        int index = _list.SelectedIndex, to = index + direction;
        if (index < 0 || to < 0 || to >= _layouts.Count) return;
        (_layouts[index], _layouts[to]) = (_layouts[to], _layouts[index]);
        _list.Items[index] = _layouts[index];
        _list.Items[to] = _layouts[to];
        _list.SelectedIndex = to;
        MarkDirty();
    }

    private void DrawLayoutItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _layouts.Count) return;
        var layout = _layouts[e.Index];
        bool selected = (e.State & DrawItemState.Selected) != 0;
        var g = e.Graphics;
        using (var back = new SolidBrush(selected ? _theme.TileHot : _theme.Tile)) g.FillRectangle(back, e.Bounds);
        if (selected)
        {
            using var accent = new SolidBrush(_theme.Accent);
            g.FillRectangle(accent, e.Bounds.Left, e.Bounds.Top + e.Bounds.Height / 4, _list.LogicalToDeviceUnits(3), e.Bounds.Height / 2);
        }

        int pad = _list.LogicalToDeviceUnits(10);
        var thumb = new Rectangle(e.Bounds.Left + pad, e.Bounds.Top + pad, _list.LogicalToDeviceUnits(52), e.Bounds.Height - 2 * pad);
        using (var screen = new SolidBrush(_theme.Background)) g.FillRectangle(screen, thumb);
        using (var zoneFill = new SolidBrush(selected ? _theme.Accent : _theme.TileBorder))
        {
            foreach (var z in layout.Zones)
            {
                var r = new RectangleF(thumb.Left + (float)(z.X / 100) * thumb.Width + 1, thumb.Top + (float)(z.Y / 100) * thumb.Height + 1,
                    (float)(z.W / 100) * thumb.Width - 2, (float)(z.H / 100) * thumb.Height - 2);
                g.FillRectangle(zoneFill, r);
            }
        }
        var textBounds = Rectangle.FromLTRB(thumb.Right + pad, e.Bounds.Top, e.Bounds.Right - pad, e.Bounds.Bottom);
        var text = layout.Invalid ? "⚠ " + layout.Name : layout.Name;
        TextRenderer.DrawText(g, text, _list.Font, textBounds, layout.Invalid ? _theme.SubText : _theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        if ((e.State & DrawItemState.Focus) != 0 && _list.Focused) ControlPaint.DrawFocusRectangle(g, e.Bounds, _theme.Text, _theme.Tile);
    }

    // ---------------------------------------------------------------- Enregistrement

    private void MarkDirty()
    {
        if (!_loading) SetDirty(true);
    }

    private void SetDirty(bool dirty)
    {
        _dirty = dirty;
        _save.Enabled = _discard.Enabled = dirty;
        Text = Strings.SettingsTitle + (dirty ? " •" : "");
        _status.Text = dirty ? Strings.Unsaved : _fileProblem ?? Strings.SaveNote;
    }

    private bool Save()
    {
        if (!_layouts.Any(l => !l.Invalid))
        {
            _status.Text = Strings.NeedOneLayout;
            return false;
        }
        string? baseText = _baseText;
        if (baseText is null)
        {
            // Fichier illisible à l'ouverture : s'il se relit maintenant avec les mêmes dispositions, on le modifie
            // sur place ; sinon tout réécrire effacerait ce qui est écrit à la main, donc on demande d'abord.
            var now = _store.ReadFile(out var nowText, out var error);
            if (now is not null && nowText is not null && SameLayoutList(_base, now))
                baseText = nowText;
            else if (MessageBox.Show(this, Strings.AskReplaceUnreadable(error ?? "?"), Strings.SettingsTitle,
                         MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return false;
        }
        else if (WriteTime() != _loadedWriteTime)
        {
            // Modifié à la main depuis l'ouverture : si la liste des dispositions n'a pas bougé, nos changements
            // s'appliquent sur le fichier actuel et ceux faits à la main sont gardés.
            var now = _store.ReadFile(out var nowText, out _);
            if (now is not null && nowText is not null && SameLayoutList(_base, now))
                baseText = nowText;
            else if (MessageBox.Show(this, Strings.AskOverwrite, Strings.SettingsTitle, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return false;
        }

        string json;
        if (baseText is not null)
        {
            // Cas normal : seules les valeurs changées sont modifiées dans le fichier, le reste ne bouge pas.
            var settings = new List<KeyValuePair<string, string>>();
            void Num(string key, NumericUpDown input, int loaded)
            {
                if ((int)input.Value != Clamp(input, loaded))
                    settings.Add(new(key, ((int)input.Value).ToString(CultureInfo.InvariantCulture)));
            }
            void Flag(string key, CheckBox input, bool loaded)
            {
                if (input.Checked != loaded) settings.Add(new(key, input.Checked ? "true" : "false"));
            }
            Num("hoverDelayMs", _hoverDelay, _base.HoverDelayMs);
            Num("hideDelayMs", _hideDelay, _base.HideDelayMs);
            Num("columns", _columns, _base.Columns);
            Num("tileWidth", _tileWidth, _base.TileWidth);
            Num("zoneGap", _gap, _base.ZoneGap);
            Flag("showPreview", _showPreview, _base.ShowPreview);
            Flag("showNames", _showNames, _base.ShowNames);
            Flag("snapAssist", _snapAssist, _base.SnapAssist);
            Flag("showZoomBar", _showZoomBar, _base.ShowZoomBar);
            Flag("debugLog", _debugLog, _base.DebugLog);
            try
            {
                json = JsonFileEditor.Apply(baseText, settings, _layouts.Select(l => l.ToEdit()).ToList());
            }
            catch (JsonException ex)
            {
                _status.Text = Strings.SaveFailed(ex.Message);
                return false;
            }
        }
        else
        {
            // Fichier illisible : on ne peut pas le corriger sur place, on écrit une configuration complète.
            var cfg = Clone(_base);
            cfg.HoverDelayMs = (int)_hoverDelay.Value;
            cfg.HideDelayMs = (int)_hideDelay.Value;
            cfg.Columns = (int)_columns.Value;
            cfg.TileWidth = (int)_tileWidth.Value;
            cfg.ZoneGap = (int)_gap.Value;
            cfg.ShowPreview = _showPreview.Checked;
            cfg.ShowNames = _showNames.Checked;
            cfg.SnapAssist = _snapAssist.Checked;
            cfg.ShowZoomBar = _showZoomBar.Checked;
            cfg.DebugLog = _debugLog.Checked;
            cfg.Layouts = _layouts.Select(l => l.ToDef()).ToList();
            json = ConfigStore.Serialize(cfg);
        }
        if (ConfigStore.TryRead(json) is null)
        {
            // Sécurité : ne jamais écrire un fichier que l'application ne saurait pas relire.
            _status.Text = Strings.SaveFailed(Strings.EmptyFile);
            return false;
        }

        List<string> problems;
        try
        {
            problems = _store.Save(json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status.Text = Strings.SaveFailed(ex.Message);
            return false;
        }
        _saved(problems);
        LoadFromDisk(_list.SelectedIndex);
        _status.Text = Strings.SavedStatus + (problems.Count > 0 ? " " + string.Join(" ", problems.Take(2)) : "");
        return true;
    }

    private void OpenJson()
    {
        try { Process.Start(new ProcessStartInfo(_store.FilePath) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Write($"Ouverture de {_store.FilePath} impossible : {ex.Message}"); }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Control && e.KeyCode == Keys.S)
        {
            e.SuppressKeyPress = true;
            if (_dirty) Save();
        }
    }

    /// <summary>Fermeture à l'arrêt de l'outil : les modifications non enregistrées sont abandonnées.</summary>
    public void CloseDiscarding()
    {
        _dirty = false;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (!_dirty || e.CloseReason != CloseReason.UserClosing) return;
        switch (MessageBox.Show(this, Strings.AskSaveOnClose, Strings.SettingsTitle, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question))
        {
            case DialogResult.Yes:
                if (!Save()) e.Cancel = true;
                break;
            case DialogResult.Cancel:
                e.Cancel = true;
                break;
        }
    }
}
