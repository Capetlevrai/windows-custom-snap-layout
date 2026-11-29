namespace CustomFancyZone;

/// <summary>
/// Aperçu en taille réelle d'une disposition sur un écran : zones numérotées avec leur taille en pixels.
/// Laisse passer la souris et reste juste sous la fenêtre des paramètres.
/// </summary>
internal sealed class ZoneOverlayForm : Form
{
    private static readonly Color Key = Color.FromArgb(1, 2, 3);

    private Theme _theme = Theme.Current();
    private readonly List<Rectangle> _zones = [];
    private int _selected = -1;
    private float _scale = 1;

    public ZoneOverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = TransparencyKey = Key;
        Opacity = 0.6;
        Text = "CustomFancyZone on-screen preview";
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style = Native.WS_POPUP;
            cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED;
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case Native.WM_MOUSEACTIVATE:
                m.Result = Native.MA_NOACTIVATE;
                return;
            case Native.WM_DPICHANGED:
                m.Result = IntPtr.Zero;
                return;
        }
        base.WndProc(ref m);
    }

    /// <summary>
    /// Affiche <paramref name="zones"/> (pixels physiques, relatifs à <paramref name="work"/>) sur l'écran,
    /// juste sous <paramref name="below"/> dans l'ordre d'empilement.
    /// </summary>
    public void ShowZones(Rectangle work, IEnumerable<Rectangle> zones, int selected, double scale, Theme theme, IntPtr below)
    {
        _ = Handle;
        _theme = theme;
        _scale = (float)scale;
        _zones.Clear();
        _zones.AddRange(zones);
        _selected = selected;
        if (Bounds != work) Bounds = work;
        if (!Visible) Show();
        Native.SetWindowPos(Handle, below, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Key);
        // WM_DPICHANGED est ignoré (Bounds en pixels physiques), donc DeviceDpi reste celui de l'écran de création.
        float scale = _scale;
        int border = Math.Max(2, (int)Math.Round(3 * scale));
        using var fill = new SolidBrush(_theme.Accent);
        using var selectedFill = new SolidBrush(ControlPaint.Light(_theme.Accent, 0.4f));
        using var shadow = new SolidBrush(Color.FromArgb(0x20, 0x20, 0x20));
        using var pen = new Pen(Color.White, border) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset };
        using var big = new Font(Font.FontFamily, 40 * scale, FontStyle.Bold, GraphicsUnit.Pixel);
        using var small = new Font(Font.FontFamily, 18 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        int pad = (int)Math.Round(16 * scale);
        for (int i = 0; i < _zones.Count; i++)
        {
            var r = _zones[i];
            g.FillRectangle(i == _selected ? selectedFill : fill, r);
            g.DrawRectangle(pen, r);
            // En haut à gauche : le centre de l'écran est souvent caché par la fenêtre des paramètres.
            var number = (i + 1).ToString(System.Globalization.CultureInfo.CurrentCulture);
            var size = $"{r.Width} × {r.Height} px";
            var numberSize = TextRenderer.MeasureText(g, number, big);
            var sizeSize = TextRenderer.MeasureText(g, size, small);
            var label = new Rectangle(r.Left + pad, r.Top + pad, Math.Max(numberSize.Width, sizeSize.Width) + pad,
                numberSize.Height + sizeSize.Height + pad / 2);
            g.FillRectangle(shadow, label);
            TextRenderer.DrawText(g, number, big, new Point(label.Left + pad / 2, label.Top + pad / 4), Color.White, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, size, small, new Point(label.Left + pad / 2, label.Top + pad / 4 + numberSize.Height), Color.White,
                TextFormatFlags.NoPadding);
        }
    }
}
