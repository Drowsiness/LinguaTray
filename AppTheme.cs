namespace LinguaTray;

internal static class AppTheme
{
    internal static AppThemeMode Mode { get; private set; } = AppThemeMode.Light;
    internal static Color Canvas => Mode == AppThemeMode.Dark ? Color.FromArgb(24, 28, 36) : Color.FromArgb(245, 247, 251);
    internal static Color Surface => Mode == AppThemeMode.Dark ? Color.FromArgb(33, 39, 50) : Color.White;
    internal static Color SoftSurface => Mode == AppThemeMode.Dark ? Color.FromArgb(43, 51, 65) : Color.FromArgb(239, 242, 249);
    internal static Color Border => Mode == AppThemeMode.Dark ? Color.FromArgb(53, 62, 77) : Color.FromArgb(225, 230, 239);
    internal static Color Text => Mode == AppThemeMode.Dark ? Color.FromArgb(235, 239, 247) : Color.FromArgb(28, 36, 52);
    internal static Color SecondaryText => Mode == AppThemeMode.Dark ? Color.FromArgb(166, 176, 194) : Color.FromArgb(102, 112, 133);
    internal static Color Primary => Mode == AppThemeMode.Dark ? Color.FromArgb(145, 157, 255) : Color.FromArgb(83, 101, 222);
    internal static Color PrimaryHover => Mode == AppThemeMode.Dark ? Color.FromArgb(123, 138, 247) : Color.FromArgb(69, 86, 204);
    internal static Color PrimaryDown => Mode == AppThemeMode.Dark ? Color.FromArgb(104, 121, 230) : Color.FromArgb(57, 73, 183);
    internal static Color PrimaryTint => Mode == AppThemeMode.Dark ? Color.FromArgb(48, 56, 83) : Color.FromArgb(237, 240, 255);
    internal static Color Error => Mode == AppThemeMode.Dark ? Color.FromArgb(255, 157, 157) : Color.FromArgb(180, 67, 67);
    internal const string FontFamily = "Microsoft YaHei UI";

    internal static void SetMode(AppThemeMode mode) => Mode = mode;

    internal static void ApplyScrollBarTheme(Control control)
    {
        void Apply() => NativeMethods.SetWindowTheme(control.Handle,
            Mode == AppThemeMode.Dark ? "DarkMode_Explorer" : "Explorer", null);

        if (control.IsHandleCreated)
            Apply();
        else
            control.HandleCreated += (_, _) => Apply();
    }

    internal static Font CreateFont(float size, FontStyle style = FontStyle.Regular) => new(FontFamily, size, style);

    internal static ToolStripRenderer CreateToolStripRenderer() => new ToolStripProfessionalRenderer(new PaletteColorTable());

    internal static void StyleButton(Button button, bool primary = false)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = primary ? PrimaryHover : SoftSurface;
        button.FlatAppearance.MouseDownBackColor = primary ? PrimaryDown : Border;
        button.BackColor = primary ? Primary : SoftSurface;
        button.ForeColor = primary ? Color.White : Text;
        button.Font = CreateFont(9F, FontStyle.Bold);
        button.Cursor = Cursors.Hand;
    }

    internal static void StyleTextBox(TextBox box)
    {
        box.BackColor = Surface;
        box.ForeColor = Text;
        box.BorderStyle = BorderStyle.FixedSingle;
        box.Font = CreateFont(9F);
    }

    internal static void ApplyTitleBar(IntPtr windowHandle)
    {
        var darkMode = Mode == AppThemeMode.Dark ? 1 : 0;
        try
        {
            NativeMethods.DwmSetWindowAttribute(windowHandle, NativeMethods.DwmwaUseImmersiveDarkMode,
                ref darkMode, sizeof(int));
        }
        catch (DllNotFoundException)
        {
        }
        catch (EntryPointNotFoundException)
        {
        }
    }

    private sealed class PaletteColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Surface;
        public override Color ImageMarginGradientBegin => Surface;
        public override Color ImageMarginGradientMiddle => Surface;
        public override Color ImageMarginGradientEnd => Surface;
        public override Color MenuBorder => Border;
        public override Color MenuItemBorder => Border;
        public override Color MenuItemSelected => PrimaryTint;
        public override Color MenuItemSelectedGradientBegin => PrimaryTint;
        public override Color MenuItemSelectedGradientEnd => PrimaryTint;
        public override Color MenuItemPressedGradientBegin => SoftSurface;
        public override Color MenuItemPressedGradientEnd => SoftSurface;
        public override Color ToolStripBorder => Border;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Surface;
    }
}
