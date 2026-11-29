using System.Drawing.Drawing2D;

namespace CustomFancyZone;

/// <summary>
/// Aperçu d'une disposition sur l'écran visé, comme le ferait CustomFancyZone : on y fait glisser les séparateurs
/// (ou on les déplace au clavier) et on y choisit une zone.
/// </summary>
internal sealed class LayoutPreview : Control
{
    private readonly record struct Divider(bool Vertical, double Position);

    private EditableLayout? _layout;
    private Size _work = new(1920, 1032);
    private int _gap;
    private Theme _theme = Theme.Current();
    private Divider? _active, _hover;
    private bool _dragging;
    private double _dragMin, _dragMax;

    /// <summary>Zone choisie (-1 = aucune).</summary>
    public int SelectedZone { get; private set; } = -1;

    public event Action? ZonesChanged;
    public event Action? SelectionChanged;

    public LayoutPreview()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        AccessibleRole = AccessibleRole.Diagram;
    }

    public void SetLayout(EditableLayout? layout)
    {
        _layout = layout;
        _active = _hover = null;
        _dragging = false;
        SelectedZone = -2;
        SelectZone(layout is { Invalid: false, Zones.Count: > 0 } ? 0 : -1);
        Invalidate();
    }

    /// <summary>Les zones ont changé hors de l'aperçu (découpe, suppression, largeurs saisies).</summary>
    public void ZonesReplaced(int select)
    {
        _active = _hover = null;
        _dragging = false;
        SelectedZone = -2;
        SelectZone(_layout is null ? -1 : Math.Clamp(select, -1, _layout.Zones.Count - 1));
        Invalidate();
    }

    public void SetTarget(Size work, int gapPixels, Theme theme)
    {
        _work = new Size(Math.Max(1, work.Width), Math.Max(1, work.Height));
        _gap = Math.Max(0, gapPixels);
        _theme = theme;
        Invalidate();
    }

    public void SelectZone(int index)
    {
        if (_layout is null || index >= _layout.Zones.Count) index = -1;
        if (index == SelectedZone) return;
        SelectedZone = index;
        AccessibleName = index >= 0 ? Strings.SelectedZone(index + 1) : null;
        Invalidate();
        SelectionChanged?.Invoke();
    }

    // ---------------------------------------------------------------- Géométrie

    private float Px(float v) => v * DeviceDpi / 96f;

    /// <summary>L'écran visé, aux proportions de sa zone de travail, centré dans le contrôle.</summary>
    private RectangleF Monitor
    {
        get
        {
            float pad = Px(12);
            float availW = Math.Max(1, Width - 2 * pad), availH = Math.Max(1, Height - 2 * pad);
            float ratio = _work.Width / (float)_work.Height;
            float w = availW, h = w / ratio;
            if (h > availH)
            {
                h = availH;
                w = h * ratio;
            }
            return new RectangleF((Width - w) / 2, (Height - h) / 2, w, h);
        }
    }

    /// <summary>Rectangle d'une zone dans l'aperçu, écarts compris (même calcul que lors du placement).</summary>
    private RectangleF ZoneBounds(ZonePct zone)
    {
        var real = WindowPlacer.ZoneRect(zone.ToFraction(), new Rectangle(Point.Empty, _work), _gap);
        var m = Monitor;
        float s = m.Width / _work.Width;
        return new RectangleF(m.Left + real.Left * s, m.Top + real.Top * s, real.Width * s, real.Height * s);
    }

    private (PointF A, PointF B) DividerLine(Divider d)
    {
        var m = Monitor;
        var (start, end) = LayoutMath.EdgeSpan(_layout!.Zones, d.Vertical, d.Position);
        if (d.Vertical)
        {
            float x = m.Left + (float)(d.Position / 100) * m.Width;
            return (new PointF(x, m.Top + (float)(start / 100) * m.Height), new PointF(x, m.Top + (float)(end / 100) * m.Height));
        }
        float y = m.Top + (float)(d.Position / 100) * m.Height;
        return (new PointF(m.Left + (float)(start / 100) * m.Width, y), new PointF(m.Left + (float)(end / 100) * m.Width, y));
    }

    private IEnumerable<Divider> Dividers()
    {
        if (_layout is not { Invalid: false }) yield break;
        foreach (var c in LayoutMath.Edges(_layout.Zones, true)) yield return new Divider(true, c);
        foreach (var c in LayoutMath.Edges(_layout.Zones, false)) yield return new Divider(false, c);
    }

    private Divider? DividerAt(Point p)
    {
        float tolerance = Px(6);
        Divider? best = null;
        float bestDistance = float.MaxValue;
        foreach (var d in Dividers())
        {
            var (a, b) = DividerLine(d);
            float distance = d.Vertical
                ? (p.Y >= a.Y - tolerance && p.Y <= b.Y + tolerance ? Math.Abs(p.X - a.X) : float.MaxValue)
                : (p.X >= a.X - tolerance && p.X <= b.X + tolerance ? Math.Abs(p.Y - a.Y) : float.MaxValue);
            if (distance <= tolerance && distance < bestDistance)
            {
                best = d;
                bestDistance = distance;
            }
        }
        return best;
    }

    private int ZoneAt(Point p)
    {
        if (_layout is not { Invalid: false }) return -1;
        var m = Monitor;
        double x = (p.X - m.Left) / m.Width * 100, y = (p.Y - m.Top) / m.Height * 100;
        for (int i = _layout.Zones.Count - 1; i >= 0; i--)
        {
            var z = _layout.Zones[i];
            if (x >= z.X && x < z.Right && y >= z.Y && y < z.Bottom) return i;
        }
        return -1;
    }

    // ---------------------------------------------------------------- Souris et clavier

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left || _layout is not { Invalid: false }) return;
        if (DividerAt(e.Location) is Divider d)
        {
            BeginMove(d);
            _dragging = true;
            Capture = true;
        }
        else
        {
            _active = null;
            SelectZone(ZoneAt(e.Location));
        }
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging && _active is Divider d)
        {
            var m = Monitor;
            double pct = d.Vertical ? (e.X - m.Left) / m.Width * 100 : (e.Y - m.Top) / m.Height * 100;
            MoveActive(pct);
            return;
        }
        var hover = DividerAt(e.Location);
        if (hover != _hover)
        {
            _hover = hover;
            Invalidate();
        }
        Cursor = hover is Divider h ? (h.Vertical ? Cursors.SizeWE : Cursors.SizeNS) : Cursors.Default;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _dragging = false;
        Capture = false;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hover is null) return;
        _hover = null;
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_layout is not { Invalid: false }) return;
        bool horizontalKey = e.KeyCode is Keys.Left or Keys.Right;
        bool verticalKey = e.KeyCode is Keys.Up or Keys.Down;
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            // Passe au séparateur suivant.
            var all = Dividers().ToList();
            if (all.Count == 0) return;
            int i = _active is Divider a ? all.FindIndex(x => x.Vertical == a.Vertical && Math.Abs(x.Position - a.Position) < 0.01) : -1;
            BeginMove(all[(i + 1) % all.Count]);
            Invalidate();
            e.Handled = true;
            return;
        }
        if (!horizontalKey && !verticalKey) return;

        if (_active is not Divider d || d.Vertical != horizontalKey)
        {
            if (Dividers().Where(x => x.Vertical == horizontalKey).Cast<Divider?>().FirstOrDefault() is not Divider first)
                return;
            BeginMove(first);
            d = first;
        }
        int length = d.Vertical ? _work.Width : _work.Height;
        double step = e.Shift ? 1 : 100.0 / length;
        int sign = e.KeyCode is Keys.Left or Keys.Up ? -1 : 1;
        MoveActive(d.Position + sign * step);
        e.Handled = true;
    }

    private void BeginMove(Divider d)
    {
        _active = d;
        int length = d.Vertical ? _work.Width : _work.Height;
        (_dragMin, _dragMax) = LayoutMath.EdgeRange(_layout!.Zones, d.Vertical, d.Position, LayoutMath.MinSize(length));
        AccessibleDescription = $"{Math.Round(d.Position, 2)} %";
    }

    private void MoveActive(double pct)
    {
        if (_active is not Divider d || _layout is null) return;
        int length = d.Vertical ? _work.Width : _work.Height;
        double to = LayoutMath.SnapToPixel(Math.Clamp(pct, _dragMin, _dragMax), length);
        if (to < _dragMin || to > _dragMax) to = Math.Clamp(to, _dragMin, _dragMax);
        if (Math.Abs(to - d.Position) < 0.00005) return;
        LayoutMath.MoveEdge(_layout.Zones, d.Vertical, d.Position, to);
        _active = _hover = d with { Position = EditableLayout.R(to) };
        AccessibleDescription = $"{Math.Round(to, 2)} %";
        _layout.MarkEdited();
        Invalidate();
        ZonesChanged?.Invoke();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    // ---------------------------------------------------------------- Dessin

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var m = Monitor;
        using (var screen = Rounded(m, Px(6)))
        using (var fill = new SolidBrush(_theme.Dark ? Color.FromArgb(0x1F, 0x1F, 0x1F) : Color.FromArgb(0xDD, 0xE3, 0xEA)))
        using (var border = new Pen(_theme.TileBorder, Px(1)))
        {
            g.FillPath(fill, screen);
            g.DrawPath(border, screen);
        }

        if (_layout is null) return;
        if (_layout.Invalid)
        {
            TextRenderer.DrawText(g, Strings.InvalidLayout(_layout.Problem!), Font, Rectangle.Round(RectangleF.Inflate(m, -Px(16), -Px(16))),
                _theme.SubText, TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        using var bold = new Font(Font.FontFamily, Font.Size * 1.6f, FontStyle.Bold);
        for (int i = 0; i < _layout.Zones.Count; i++)
        {
            var z = _layout.Zones[i];
            var r = RectangleF.Inflate(ZoneBounds(z), -Px(1), -Px(1));
            bool selected = i == SelectedZone;
            using (var path = Rounded(r, Px(4)))
            using (var fill = new SolidBrush(selected ? Color.FromArgb(_theme.Dark ? 90 : 60, _theme.Accent) : _theme.Tile))
            using (var pen = new Pen(selected ? _theme.Accent : _theme.TileBorder, Px(selected ? 2 : 1)))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            int w = LayoutMath.Px(z.Right, _work.Width) - LayoutMath.Px(z.X, _work.Width);
            int h = LayoutMath.Px(z.Bottom, _work.Height) - LayoutMath.Px(z.Y, _work.Height);
            var lines = $"{w} × {h} px\n{z.W:0.##} % × {z.H:0.##} %" +
                        (_layout.Zoom[i] is int zoom ? $"\nZoom {zoom} %" : "");
            var box = Rectangle.Round(r);
            var number = (i + 1).ToString();
            var numberSize = TextRenderer.MeasureText(g, number, bold);
            var textSize = TextRenderer.MeasureText(g, lines, Font);
            int top = box.Top + (box.Height - numberSize.Height - textSize.Height) / 2;
            if (box.Height >= numberSize.Height + textSize.Height && box.Width >= textSize.Width)
            {
                TextRenderer.DrawText(g, number, bold, new Rectangle(box.Left, top, box.Width, numberSize.Height),
                    selected ? _theme.Text : _theme.SubText, TextFormatFlags.HorizontalCenter);
                TextRenderer.DrawText(g, lines, Font, new Rectangle(box.Left, top + numberSize.Height, box.Width, textSize.Height),
                    _theme.Text, TextFormatFlags.HorizontalCenter);
            }
            else
            {
                TextRenderer.DrawText(g, number, Font, box, _theme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        foreach (var d in Dividers())
        {
            bool active = _active is Divider a && a.Vertical == d.Vertical && Math.Abs(a.Position - d.Position) < 0.01;
            bool hover = _hover is Divider hv && hv.Vertical == d.Vertical && Math.Abs(hv.Position - d.Position) < 0.01;
            if (!active && !hover) continue;
            var (p1, p2) = DividerLine(d);
            using var pen = new Pen(_theme.Accent, Px(active && Focused ? 4 : 3)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, p1, p2);
            var mid = new PointF((p1.X + p2.X) / 2, (p1.Y + p2.Y) / 2);
            var grip = d.Vertical
                ? new RectangleF(mid.X - Px(5), mid.Y - Px(14), Px(10), Px(28))
                : new RectangleF(mid.X - Px(14), mid.Y - Px(5), Px(28), Px(10));
            using var gripPath = Rounded(grip, Px(5));
            using var gripFill = new SolidBrush(_theme.Accent);
            g.FillPath(gripFill, gripPath);
        }

        if (Focused)
            ControlPaint.DrawFocusRectangle(g, Rectangle.Round(RectangleF.Inflate(m, Px(4), Px(4))), _theme.Text, BackColor);
    }

    private static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
