using SysBot.Pokemon;
using SysBot.Pokemon.WinForms;
using System.Collections.Generic;
using System.Drawing;

public static class ThemeManager
{
    // All controls share the same roles, including the native property grid and pop-up lists.
    public static Dictionary<string, ThemeColors> ThemePresets { get; } = new()
    {
        ["Game"]     = Palette(0x0C1630, 0x15264A, 0x233964, 0x324B78, 0x52E6DE, 0xACBFDB),
        ["Graphite"] = Palette(0x0E1421, 0x182132, 0x232F45, 0x303F57, 0x55E5C9, 0xA9B9CF),
        ["Onyx"]     = Palette(0x090D13, 0x111822, 0x1C2633, 0x2C3947, 0x77B9FF, 0xA3B1C4),
        ["Slate"]    = Palette(0x171E2E, 0x212D41, 0x2C3B54, 0x405471, 0x8ADFFD, 0xB7C8DE),
        ["Mono"]     = Palette(0x101114, 0x1A1C21, 0x26292F, 0x393C43, 0xEDF1F6, 0xAFB5C0),
        ["Cute"]     = Palette(0x1D1423, 0x291E32, 0x3B2940, 0x553953, 0xFF95BA, 0xD7B2CC)
    };

    private static ThemeColors Palette(int background, int surface, int hover, int border, int accent, int muted)
    {
        static Color Rgb(int value) => Color.FromArgb(255, Color.FromArgb(value));
        return new ThemeColors
        {
            Background = Rgb(background), PanelBase = Rgb(surface), Hover = Rgb(hover),
            Shadow = Rgb(border), Accent = Rgb(accent), Muted = Rgb(muted), ForeColor = Rgb(0xF2F6FC)
        };
    }

    private static readonly Dictionary<ProgramMode, ThemeColors> Games = new()
    {
        [ProgramMode.SV] = Palette(0x0C1630, 0x15264A, 0x233964, 0x324B78, 0x52E6DE, 0xACBFDB),
        [ProgramMode.SWSH] = Palette(0x10121B, 0x1D202D, 0x282D40, 0x394157, 0xFFDA42, 0xB6BDD6),
        [ProgramMode.BDSP] = Palette(0x111D32, 0x1D3050, 0x294369, 0x425E83, 0x88D5FF, 0xBAD0EF),
        [ProgramMode.LA] = Palette(0x191D1B, 0x262D2A, 0x343D37, 0x4A554C, 0xEFCA87, 0xC8C3AF),
        [ProgramMode.LGPE] = Palette(0x0A1C20, 0x123036, 0x1D4348, 0x32595F, 0x83F1B2, 0xB0D2CC),
        [ProgramMode.PLZA] = Palette(0x121127, 0x201E3F, 0x302D54, 0x4A4570, 0x92F9C7, 0xC1BCDF)
    };

    public static string CurrentThemeName { get; private set; } = "Game";
    public static ThemeColors CurrentColors { get; private set; } = Games[ProgramMode.SV];

    // A saved surface preference survives a game change. Art and the two
    // identifying colors always follow the running game.
    internal static Color GameAccent => AccentFor(Main.Config.Mode);
    internal static Color GameDetail => DetailFor(Main.Config.Mode);

    internal static Color AccentFor(ProgramMode mode) => Games.TryGetValue(mode, out var style)
        ? style.Accent : Games[ProgramMode.SV].Accent;
    internal static Color DetailFor(ProgramMode mode) => mode switch
    {
        ProgramMode.SWSH => Color.FromArgb(255, 48, 94),
        ProgramMode.BDSP => Color.FromArgb(255, 139, 170),
        ProgramMode.LA => Color.FromArgb(210, 94, 66),
        ProgramMode.LGPE => Color.FromArgb(255, 215, 82),
        ProgramMode.PLZA => Color.FromArgb(199, 255, 47),
        _ => Color.FromArgb(255, 213, 60)
    };

    public static void ApplyTheme(Main form, string themeName)
    {
        if (!ThemePresets.ContainsKey(themeName)) themeName = "Game";
        var colors = ThemePresets[themeName];
        if (themeName == "Game")
            colors = Games.TryGetValue(Main.Config.Mode, out var game) ? game : Games[ProgramMode.SV];
        CurrentThemeName = themeName;
        CurrentColors = colors;

        form.BackColor = colors.Shadow;

        // Workspace background — slightly deeper than the chrome for subtle depth.
        form.panelMain.BackColor = colors.Background;

        // Sidebar + title bar.
        form.panelLeftSide.BackColor = colors.PanelBase;
        form.panelTitleBar.BackColor = colors.PanelBase;

        // Hairlines/dividers — the old "shadow rim" panels are repurposed as 1px hairlines.
        form.shadowPanelTop.BackColor = colors.Shadow;
        form.shadowPanelLeft.BackColor = colors.Shadow;
        form.panel1.BackColor = colors.PanelBase;
        form.panel2.BackColor = colors.PanelBase;
        form.panel3.BackColor = colors.PanelBase;
        form.panel4.BackColor = colors.PanelBase;
        form.panel5.BackColor = colors.PanelBase;
        form.panel6.BackColor = colors.PanelBase;

        // Sidebar nav buttons — flat, no border.
        form.btnBots.BackColor = colors.PanelBase;
        form.btnHub.BackColor = colors.PanelBase;
        form.btnLogs.BackColor = colors.PanelBase;

        form.btnBots.ForeColor = colors.ForeColor;
        form.btnHub.ForeColor = colors.ForeColor;
        form.btnLogs.ForeColor = colors.ForeColor;
        form.lblTitle.ForeColor = colors.Muted;

        form.ApplyThemeArtwork();

        // Cascade the theme into the child forms (Bots/Hub/Logs) and their controls
        form.RefreshChildThemes();
        GameCursors.Apply(form);
    }

    public static ThemeColors? GetCurrentColors()
        => CurrentColors;

    // ──────────────────────────────────────────────────────────────────────
    //  Color helpers — used to derive the secondary surface colors so every
    //  preset themes the child forms without having to declare extra colors.
    // ──────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Lightens (factor &gt; 0, toward white) or darkens (factor &lt; 0, toward
    /// black) a color. <paramref name="factor"/> is a 0–1 ratio.
    /// </summary>
    public static Color Shade(Color c, float factor)
    {
        if (factor < 0)
        {
            float f = 1f + factor; // e.g. -0.30 -> scale channels by 0.70
            return Color.FromArgb(c.A, Clamp(c.R * f), Clamp(c.G * f), Clamp(c.B * f));
        }

        return Color.FromArgb(c.A,
            Clamp(c.R + (255 - c.R) * factor),
            Clamp(c.G + (255 - c.G) * factor),
            Clamp(c.B + (255 - c.B) * factor));
    }

    /// <summary>Linearly blends <paramref name="a"/> toward <paramref name="b"/> by <paramref name="t"/> (0–1).</summary>
    public static Color Blend(Color a, Color b, float t)
        => Color.FromArgb(
            Clamp(a.R + (b.R - a.R) * t),
            Clamp(a.G + (b.G - a.G) * t),
            Clamp(a.B + (b.B - a.B) * t));

    private static int Clamp(float v) => (int)(v < 0 ? 0 : v > 255 ? 255 : v);
}

public class ThemeColors
{
    public Color PanelBase { get; set; }
    public Color Shadow { get; set; }
    public Color Hover { get; set; }
    public Color ForeColor { get; set; }

    // New refined-palette additions. Existing call sites still work via PanelBase/Shadow/Hover/ForeColor.
    public Color Accent { get; set; } = Color.FromArgb(96, 165, 250);
    public Color Muted { get; set; } = Color.FromArgb(140, 144, 152);
    public Color Background { get; set; } = Color.FromArgb(15, 16, 19);
    public Color ControlBackground => Hover;
    public Color ControllerForeColor => ForeColor;
    public Color Border => Shadow;
    public Color Highlight => Accent;
    public Color ListBackground => Background;
    public Color CommandButtonForeColor => ForeColor;
}
