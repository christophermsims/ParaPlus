namespace ParaPlus.Windows;

internal static class ReportTheme
{
    private static readonly Color Canvas = Color.FromArgb(248, 250, 252);
    private static readonly Color Border = Color.FromArgb(221, 229, 240);
    private static readonly Color Ink = Color.FromArgb(16, 28, 50);
    private static readonly Color Muted = Color.FromArgb(82, 101, 129);
    private static readonly Color Blue = Color.FromArgb(11, 92, 255);
    private static readonly Color BlueWash = Color.FromArgb(234, 242, 255);

    public static void Apply(Form form, params Button[] primaryActions)
    {
        if (SystemInformation.HighContrast)
        {
            return;
        }

        ApplyPalette(form);
        foreach (var button in primaryActions)
        {
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(9, 74, 207);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(8, 60, 168);
            SetActionColors(button);
            button.EnabledChanged += (_, _) => SetActionColors(button);
        }
    }

    private static void ApplyPalette(Control control)
    {
        control.ForeColor = Ink;
        switch (control)
        {
            case Form or MdiClient:
                control.BackColor = Canvas;
                break;
            case TabPage page:
                page.UseVisualStyleBackColor = false;
                page.BackColor = Canvas;
                break;
            case GroupBox or ComboBox:
                control.BackColor = Color.White;
                break;
            case TextBoxBase input:
                input.BackColor = input.ReadOnly ? Canvas : Color.White;
                input.BorderStyle = BorderStyle.FixedSingle;
                break;
            case Button button:
                button.BackColor = Color.White;
                button.FlatStyle = FlatStyle.Flat;
                button.UseVisualStyleBackColor = false;
                button.FlatAppearance.BorderColor = Border;
                button.FlatAppearance.MouseOverBackColor = BlueWash;
                button.FlatAppearance.MouseDownBackColor = Border;
                break;
            case LinkLabel link:
                link.LinkColor = Blue;
                link.ActiveLinkColor = Ink;
                link.VisitedLinkColor = Blue;
                break;
            case MenuStrip menu:
                menu.Renderer = new ToolStripProfessionalRenderer(new ReportMenuColors());
                break;
        }

        foreach (Control child in control.Controls)
        {
            ApplyPalette(child);
        }
    }

    private static void SetActionColors(Button button)
    {
        button.BackColor = button.Enabled ? Blue : BlueWash;
        button.ForeColor = button.Enabled ? Color.White : Muted;
    }

    private sealed class ReportMenuColors : ProfessionalColorTable
    {
        public override Color MenuStripGradientBegin => Color.White;
        public override Color MenuStripGradientEnd => Color.White;
        public override Color ToolStripDropDownBackground => Color.White;
        public override Color ImageMarginGradientBegin => Canvas;
        public override Color ImageMarginGradientMiddle => Canvas;
        public override Color ImageMarginGradientEnd => Canvas;
        public override Color MenuItemSelected => BlueWash;
        public override Color MenuItemBorder => Border;
    }
}
