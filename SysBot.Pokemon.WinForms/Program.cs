using FontAwesome.Sharp;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SysBot.Pokemon.WinForms
{
    static class Program
    {
        //////////////////////////////////////////////////
        // Set working directory to executable location //
        //////////////////////////////////////////////////

        public static readonly string WorkingDirectory = Environment.CurrentDirectory = Path.GetDirectoryName(Environment.ProcessPath)!;

        /////////////////////////////
        // Configuration file path //
        /////////////////////////////
        public static string ConfigPath { get; private set; } = Path.Combine(WorkingDirectory, "config.json");

        //////////////////////////////////////////////////
        // Get the main entry point for the program //////
        //////////////////////////////////////////////////
        [STAThread]
        private static void Main()
        {
            // Enable high DPI support for .NET Core apps
#if NETCOREAPP
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
#endif
            // Standard WinForms setup to enable visual styles
            Application.EnableVisualStyles();

            // NB: we deliberately do NOT call Application.SetColorMode(SystemColorMode.Dark).
            // Enabling it globally also restyled flat IconButtons in the sidebar with a
            // visible dark-mode border. Per-control dark scrollbars are handled via
            // DarkScrollHelper instead, which leaves the rest of the chrome untouched.

            LocalizedPropertyGrid.Register();
            ThemedCollectionEditors.Register();

            // Set text rendering to be compatible
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetDefaultFont(new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point));

            InitializeFontAwesome();

            ///////////////////////////////////////////
            /// Load fonts before showing main form ///
            ///////////////////////////////////////////
            LoadFonts();

            ///////////////////////////////////////////
            /// Prevent crashes from missing fonts ////
            ///////////////////////////////////////////
            Application.ThreadException += (sender, e) =>
            {
                if (e.Exception is ArgumentException && e.Exception.Message.Contains("Font"))
                {
                    // Log the font error but don't crash
                    Console.WriteLine(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FontWarning_1891F6566C, new object?[] { e.Exception.Message }));

                    // Global fallback to avoid crashes from missing fonts
                    Application.UseWaitCursor = false;

                    // Switch default font for all controls
                    var fallback = SystemFonts.DefaultFont;

                    Application.OpenForms
                        .Cast<Form>()
                        .ToList()
                        .ForEach(f => ApplyFallbackFont(f, fallback));

                    return; // Handle gracefully, don't crash
                }

                if (e.Exception is InvalidOperationException && e.Exception.Message.Contains("Font"))
                {
                    // Log and handle Font Awesome loading errors
                    Console.WriteLine(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FontWarning_1891F6566C, new object?[] { e.Exception.Message }));
                    return; // Handle gracefully, don't crash
                }

                // For other exceptions, log them but don't crash the entire application
                Console.WriteLine(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.UnhandledException_5207CAA6E4, new object?[] { e.Exception.GetType().Name, e.Exception.Message }));
                Console.WriteLine(e.Exception.StackTrace);
            };

            /// Recursively apply fallback font to control and its children
            static void ApplyFallbackFont(Control control, Font fallback)
            {
                try
                {
                    control.Font = fallback;
                }
                catch { }

                // Apply to all child controls recursively
                foreach (Control child in control.Controls)
                    ApplyFallbackFont(child, fallback);
            }


            ///////////////////////////////////////////
            /// Start main form ////////////////////////
            ///////////////////////////////////////////
            try
            {
                Application.Run(new Main());
            }
            finally
            {
                GameCursors.Shutdown();
            }
        }

        ////////////////////////////////////////////
        // Load fonts synchronously on startup ////
        ////////////////////////////////////////////
        private static void LoadFonts()
        {
            try
            {
                FontManager.LoadFonts(
                    "bahnschrift.ttf",
                    "Bobbleboddy_light.ttf",
                    "EnterTheGrid.ttf",
                    "gadugi.ttf",
                    "gadugib.ttf",
                    "GNUOLANERG.ttf",
                    "Montserrat-Bold.ttf",
                    "Montserrat-Regular.ttf",
                    "segoeui.ttf",
                    "segoeuib.ttf",
                    "segoeuii.ttf",
                    "segoeuil.ttf",
                    "segoeuisl.ttf",
                    "segoeuiz.ttf",
                    "seguibl.ttf",
                    "seguibli.ttf",
                    "seguili.ttf",
                    "seguisb.ttf",
                    "seguisbi.ttf",
                    "seguisli.ttf",
                    "SegUIVar.ttf",
                    "UbuntuMono-R.ttf",
                    "UbuntuMono-B.ttf",
                    "UbuntuMono-BI.ttf",
                    "UbuntuMono-RI.ttf"
                );
            }
            catch (Exception ex)
            {
                // Log font loading errors but don't fail startup
                Console.WriteLine(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FontLoadingWarningSomeFonts_1CF13420FB, new object?[] { ex.Message }));
                Console.WriteLine(global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.FontLoadingWarningApplicationWill_A10604B3A6));
            }
        }

        private static void InitializeFontAwesome()
        {
            try
            {
                var assembly = typeof(IconChar).Assembly;
                _ = FormsIconHelper.LoadResourceFont(assembly, "fonts", "fa-solid-900.ttf");
                _ = FormsIconHelper.LoadResourceFont(assembly, "fonts", "fa-regular-400.ttf");
                _ = FormsIconHelper.LoadResourceFont(assembly, "fonts", "fa-brands-400.ttf");
                using var warmupIcon = FormsIconHelper.ToBitmap(IconChar.Robot, IconFont.Solid, 16, Color.White, 0, FlipOrientation.Normal);
            }
            catch (Exception ex)
            {
                Console.WriteLine(global::SysBot.Pokemon.Localization.AppLocalization.Format(global::SysBot.Pokemon.Localization.UserMessageKeys.FontawesomeWarningIconFontInitialization_28D9EA2C51, new object?[] { ex.Message }));
                FormsIconHelper.ThrowOnNullFonts = false;
            }
        }
    }
}
