using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using FontAwesome.Sharp;
using SysBot.Pokemon.Localization;
using SysBot.Pokemon.WinForms.Controls;
using SysBot.Pokemon.WinForms.Helpers;
using static DesktopPaint;

namespace SysBot.Pokemon.WinForms
{
    public class UpdateForm : Form
    {
        private Button buttonDownload = null!;
        private Label labelUpdateInfo = null!;
        private Label labelChangelogTitle = null!;
        private WebBrowser changelogBrowser = null!;
        private readonly bool isUpdateRequired;
        private readonly bool isUpdateAvailable;
        private readonly string newVersion;

        public UpdateForm(bool updateRequired, string newVersion, bool updateAvailable)
        {
            isUpdateRequired = updateRequired;
            this.newVersion = newVersion;
            isUpdateAvailable = updateAvailable;

            InitializeComponent();
            ConfigureDynamicUpdateInfo();
            labelChangelogTitle.Text = $"{SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.Changelog_ED652AD207)} ({newVersion})";
            DarkScrollHelper.Apply(changelogBrowser);
            DarkScrollHelper.ApplyNativeTree(changelogBrowser);
            Load += async (sender, e) => await FetchAndDisplayChangelog();
            UpdateFormText();
        }

        public void PerformUpdate()
        {
            Application.Restart();
        }

        private void ConfigureDynamicUpdateInfo()
        {
            if (isUpdateRequired)
            {
                labelUpdateInfo.Text = SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.RequiredUpdateIsAvailableYou_7389E12489);
                ControlBox = false;
            }
            else if (isUpdateAvailable)
            {
                labelUpdateInfo.Text = SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.NewVersionIsAvailablePlease_4EAD15F4DE);
            }
            else
            {
                labelUpdateInfo.Text = SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.YouAreOnTheLatest_FDD1BEBEEA);
                buttonDownload.Text = SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.ReDownloadLatestVersion_9CE8933786);
            }

            if (string.IsNullOrWhiteSpace(buttonDownload.Text))
                buttonDownload.Text = SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.DownloadUpdate_18AF6E5923);
        }

        private void InitializeComponent()
        {
            var theme = ThemeManager.CurrentColors;
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            BackColor = theme.Background;
            Padding = new Padding(1);
            ClientSize = new Size(Px(708), Px(420));
            ForeColor = theme.ForeColor;
            Font = new Font("Segoe UI", 9.75F);
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "UpdateForm";
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            KeyDown += (_, ke) => { if (ke.KeyCode == Keys.Escape) Close(); };

            var titleBar = DialogChrome.Header(this);
            labelUpdateInfo = new Label
            {
                Name = "labelUpdateInfo",
                ForeColor = theme.ForeColor,
                Location = new Point(Px(20), Px(58)),
                Size = new Size(Px(668), Px(42)),
                TextAlign = ContentAlignment.MiddleLeft,
                TabIndex = 0,
                Text = AppLocalization.Get(UserMessageKeys.CheckingForUpdates_E512407E02),
            };
            labelChangelogTitle = new Label
            {
                Name = "labelChangelogTitle",
                ForeColor = theme.Accent,
                Font = new Font("Segoe UI Semibold", 10F),
                Location = new Point(Px(20), Px(106)),
                Size = new Size(Px(668), Px(23)),
                TabIndex = 3,
            };

            changelogBrowser = new WebBrowser
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                AllowWebBrowserDrop = false,
                BackColor = theme.PanelBase,
                IsWebBrowserContextMenuEnabled = false,
                Location = new Point(Px(30), Px(145)),
                MinimumSize = new Size(Px(20), Px(20)),
                Name = "changelogBrowser",
                ScriptErrorsSuppressed = true,
                ScrollBarsEnabled = true,
                Size = new Size(Px(648), Px(188)),
                TabIndex = 2,
                WebBrowserShortcutsEnabled = true,
            };
            changelogBrowser.DocumentText = BuildChangelogHtml(AppLocalization.Get(UserMessageKeys.LoadingChangelog_8C58BF3435));
            changelogBrowser.DocumentCompleted += (_, _) => DarkScrollHelper.ApplyNativeTree(changelogBrowser);
            changelogBrowser.Navigating += ChangelogBrowser_Navigating;
            Paint += (_, e) =>
            {
                using var pen = new Pen(theme.Shadow);
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                var frame = Rectangle.Inflate(changelogBrowser.Bounds, Px(10), Px(10));
                DesktopPaint.PanelSurface(e.Graphics, frame, theme.PanelBase, theme.Shadow);
            };

            buttonDownload = new FancyButton
            {
                Name = "buttonDownload",
                Glyph = IconChar.CloudArrowDown,
                Primary = true,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                Location = new Point(Px(348), Px(359)),
                Size = new Size(Px(340), Px(42)),
                TabIndex = 1,
                Text = AppLocalization.Get(UserMessageKeys.DownloadUpdate_18AF6E5923),
            };
            buttonDownload.Click += ButtonDownload_Click;
            Controls.AddRange(new Control[] { buttonDownload, labelUpdateInfo, labelChangelogTitle, changelogBrowser, titleBar });
            ResumeLayout(true);
        }

        private void UpdateFormText()
        {
            Text = isUpdateAvailable ? $"{SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.UpdateAvailable_11C8DF2A62)} ({newVersion})" : SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.ReDownloadLatestVersion_9CE8933786);
        }

        private async Task FetchAndDisplayChangelog()
        {
            _ = new UpdateChecker();
            string changelog = await UpdateChecker.FetchChangelogAsync();
            changelogBrowser.DocumentText = BuildChangelogHtml(changelog);
        }

        private void ChangelogBrowser_Navigating(object? sender, WebBrowserNavigatingEventArgs e)
        {
            if (e.Url == null || e.Url.AbsoluteUri == "about:blank")
                return;

            e.Cancel = true;

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = e.Url.AbsoluteUri,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Unable to open changelog link: {ex.Message}");
            }
        }

        private static string BuildChangelogHtml(string markdown)
        {
            var theme = ThemeManager.CurrentColors;
            string body = MarkdownToHtml(markdown);
            string background = ToHex(theme.PanelBase);
            string surface = ToHex(theme.Hover);
            string border = ToHex(theme.Shadow);
            string text = ToHex(theme.ForeColor);
            string muted = ToHex(theme.Muted);
            string accent = ToHex(theme.Accent);
            string scrollTrack = ToHex(Mix(theme.Hover, theme.PanelBase, 0.45));
            string scrollButton = ToHex(Mix(theme.PanelBase, theme.Shadow, 0.30));
            string scrollThumb = ToHex(Mix(theme.Shadow, theme.Accent, 0.38));
            string scrollThumbHover = ToHex(Mix(theme.Accent, theme.ForeColor, 0.16));
            string scrollArrow = ToHex(Mix(theme.Muted, theme.Accent, 0.22));

            return $$"""
                <!doctype html>
                <html>
                <head>
                    <meta http-equiv="X-UA-Compatible" content="IE=edge" />
                    <meta charset="utf-8" />
                    <style>
                        html, body {
                            margin: 0;
                            padding: 0;
                            background: {{background}};
                            color: {{text}};
                            font-family: "Segoe UI", Arial, sans-serif;
                            font-size: 13px;
                            line-height: 1.48;
                            overflow-x: hidden;
                            scrollbar-base-color: {{scrollButton}};
                            scrollbar-face-color: {{scrollThumb}};
                            scrollbar-track-color: {{scrollTrack}};
                            scrollbar-arrow-color: {{scrollArrow}};
                            scrollbar-highlight-color: {{scrollThumbHover}};
                            scrollbar-shadow-color: {{surface}};
                            scrollbar-3dlight-color: {{scrollButton}};
                            scrollbar-darkshadow-color: {{background}};
                        }

                        * {
                            scrollbar-base-color: {{scrollButton}};
                            scrollbar-face-color: {{scrollThumb}};
                            scrollbar-track-color: {{scrollTrack}};
                            scrollbar-arrow-color: {{scrollArrow}};
                            scrollbar-highlight-color: {{scrollThumbHover}};
                            scrollbar-shadow-color: {{surface}};
                            scrollbar-3dlight-color: {{scrollButton}};
                            scrollbar-darkshadow-color: {{background}};
                        }

                        ::-webkit-scrollbar {
                            width: 10px;
                            height: 10px;
                            background: {{scrollTrack}};
                        }

                        ::-webkit-scrollbar-track {
                            background: {{scrollTrack}};
                            border-left: 1px solid {{surface}};
                        }

                        ::-webkit-scrollbar-thumb {
                            min-height: 32px;
                            background: linear-gradient(180deg, {{scrollThumbHover}}, {{scrollThumb}});
                            border: 2px solid {{scrollTrack}};
                            border-radius: 999px;
                        }

                        ::-webkit-scrollbar-thumb:hover {
                            background: {{scrollThumbHover}};
                        }

                        ::-webkit-scrollbar-button {
                            background: {{scrollButton}};
                            height: 10px;
                        }

                        body {
                            padding: 14px 16px;
                            box-sizing: border-box;
                        }

                        h1, h2, h3, h4, h5, h6 {
                            color: {{text}};
                            font-weight: 650;
                            line-height: 1.25;
                            margin: 18px 0 8px;
                        }

                        h1:first-child, h2:first-child, h3:first-child {
                            margin-top: 0;
                        }

                        h1 { font-size: 22px; padding-bottom: 9px; border-bottom: 1px solid {{border}}; }
                        h2 { font-size: 18px; padding-bottom: 7px; border-bottom: 1px solid {{border}}; }
                        h3 { font-size: 15px; }
                        h4, h5, h6 { font-size: 13px; color: {{muted}}; }
                        p { margin: 8px 0; }
                        ul, ol { margin: 8px 0 12px; padding-left: 24px; }
                        li { margin: 3px 0; }
                        a { color: {{accent}}; text-decoration: none; }
                        a:hover { text-decoration: underline; }
                        strong { font-weight: 700; }
                        em { color: {{muted}}; }
                        code {
                            font-family: Consolas, "Courier New", monospace;
                            font-size: 12px;
                            color: {{text}};
                            background: {{surface}};
                            border: 1px solid {{border}};
                            border-radius: 3px;
                            padding: 1px 4px;
                        }

                        pre {
                            margin: 10px 0;
                            padding: 10px 12px;
                            overflow-x: auto;
                            background: {{surface}};
                            border: 1px solid {{border}};
                            border-radius: 4px;
                        }

                        pre code {
                            padding: 0;
                            border: 0;
                            background: transparent;
                            white-space: pre;
                        }

                        blockquote {
                            margin: 10px 0;
                            padding: 0 0 0 12px;
                            color: {{muted}};
                            border-left: 3px solid {{border}};
                        }

                        hr {
                            height: 3px;
                            margin: 20px 0 24px;
                            background: {{border}};
                            border: 0;
                            border-radius: 999px;
                        }
                    </style>
                </head>
                <body>{{body}}</body>
                </html>
                """;
        }

        private static string MarkdownToHtml(string markdown)
        {
            if (string.IsNullOrWhiteSpace(markdown))
                return "<p>No changelog available.</p>";

            var html = new StringBuilder();
            var paragraph = new List<string>();
            bool inCodeBlock = false;
            bool inUnorderedList = false;
            bool inOrderedList = false;
            string codeLanguage = string.Empty;

            foreach (var rawLine in markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string line = rawLine.TrimEnd();
                string trimmed = line.Trim();

                if (trimmed.StartsWith("```", StringComparison.Ordinal))
                {
                    FlushParagraph();
                    CloseLists();

                    if (!inCodeBlock)
                    {
                        inCodeBlock = true;
                        codeLanguage = WebUtility.HtmlEncode(trimmed.Length > 3 ? trimmed[3..].Trim() : string.Empty);
                        html.Append("<pre><code");
                        if (!string.IsNullOrEmpty(codeLanguage))
                            html.Append($" class=\"language-{codeLanguage}\"");
                        html.Append('>');
                    }
                    else
                    {
                        html.Append("</code></pre>");
                        inCodeBlock = false;
                        codeLanguage = string.Empty;
                    }

                    continue;
                }

                if (inCodeBlock)
                {
                    html.Append(WebUtility.HtmlEncode(line));
                    html.Append('\n');
                    continue;
                }

                if (string.IsNullOrWhiteSpace(trimmed))
                {
                    FlushParagraph();
                    CloseLists();
                    continue;
                }

                if (Regex.IsMatch(trimmed, @"^([-*_])(?:\s*\1){2,}$"))
                {
                    FlushParagraph();
                    CloseLists();
                    html.Append("<hr>");
                    continue;
                }

                if (trimmed.StartsWith("> ", StringComparison.Ordinal))
                {
                    FlushParagraph();
                    CloseLists();
                    html.Append("<blockquote>");
                    html.Append(RenderInline(trimmed[2..].Trim()));
                    html.Append("</blockquote>");
                    continue;
                }

                var heading = Regex.Match(trimmed, @"^(#{1,6})\s+(.+)$");
                if (heading.Success)
                {
                    FlushParagraph();
                    CloseLists();

                    int level = heading.Groups[1].Value.Length;
                    html.Append($"<h{level}>");
                    html.Append(RenderInline(heading.Groups[2].Value.Trim()));
                    html.Append($"</h{level}>");
                    continue;
                }

                var unordered = Regex.Match(trimmed, @"^[-*+]\s+(.+)$");
                if (unordered.Success)
                {
                    FlushParagraph();
                    if (inOrderedList)
                    {
                        html.Append("</ol>");
                        inOrderedList = false;
                    }
                    if (!inUnorderedList)
                    {
                        html.Append("<ul>");
                        inUnorderedList = true;
                    }

                    html.Append("<li>");
                    html.Append(RenderInline(unordered.Groups[1].Value));
                    html.Append("</li>");
                    continue;
                }

                var ordered = Regex.Match(trimmed, @"^\d+\.\s+(.+)$");
                if (ordered.Success)
                {
                    FlushParagraph();
                    if (inUnorderedList)
                    {
                        html.Append("</ul>");
                        inUnorderedList = false;
                    }
                    if (!inOrderedList)
                    {
                        html.Append("<ol>");
                        inOrderedList = true;
                    }

                    html.Append("<li>");
                    html.Append(RenderInline(ordered.Groups[1].Value));
                    html.Append("</li>");
                    continue;
                }

                CloseLists();
                paragraph.Add(trimmed);
            }

            FlushParagraph();
            CloseLists();

            if (inCodeBlock)
                html.Append("</code></pre>");

            return html.ToString();

            void FlushParagraph()
            {
                if (paragraph.Count == 0)
                    return;

                html.Append("<p>");
                html.Append(RenderInline(string.Join(" ", paragraph)));
                html.Append("</p>");
                paragraph.Clear();
            }

            void CloseLists()
            {
                if (inUnorderedList)
                {
                    html.Append("</ul>");
                    inUnorderedList = false;
                }

                if (inOrderedList)
                {
                    html.Append("</ol>");
                    inOrderedList = false;
                }
            }
        }

        private static string RenderInline(string value)
        {
            string encoded = WebUtility.HtmlEncode(value);

            encoded = Regex.Replace(encoded, @"`([^`]+)`", "<code>$1</code>");
            encoded = Regex.Replace(encoded, @"\*\*(.+?)\*\*", "<strong>$1</strong>");
            encoded = Regex.Replace(encoded, @"__(.+?)__", "<strong>$1</strong>");
            encoded = Regex.Replace(encoded, @"(?<!\*)\*(?!\*)(.+?)(?<!\*)\*(?!\*)", "<em>$1</em>");
            encoded = Regex.Replace(encoded, @"(?<!_)_(?!_)(.+?)(?<!_)_(?!_)", "<em>$1</em>");
            encoded = Regex.Replace(encoded, @"\[(.+?)\]\((https?:\/\/[^\s)]+)\)", "<a href=\"$2\">$1</a>");
            encoded = Regex.Replace(encoded, @"(?<![""=])(https?:\/\/[^\s<]+)", "<a href=\"$1\">$1</a>");

            return encoded;
        }

        private static string ToHex(Color color)
            => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

        private static Color Mix(Color from, Color to, double amount)
        {
            amount = Math.Clamp(amount, 0, 1);
            return Color.FromArgb(
                (int)Math.Round(from.R + ((to.R - from.R) * amount)),
                (int)Math.Round(from.G + ((to.G - from.G) * amount)),
                (int)Math.Round(from.B + ((to.B - from.B) * amount)));
        }

        private async void ButtonDownload_Click(object? sender, EventArgs e)
        {
            await PerformUpdateAsync();
        }
        public async Task PerformUpdateAsync()
        {
            buttonDownload.Enabled = false;
            buttonDownload.Text = SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.Downloading_260BE98D31);
            try
            {
                string? downloadUrl = await UpdateChecker.FetchDownloadUrlAsync();
                if (!string.IsNullOrWhiteSpace(downloadUrl))
                {
                    string downloadedFilePath = await StartDownloadProcessAsync(downloadUrl);
                    if (!string.IsNullOrEmpty(downloadedFilePath))
                        InstallUpdate(downloadedFilePath);
                }
                else
                {
                    SysBot.Pokemon.WinForms.Controls.ThemedMessageBox.Show(SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.FailedToFetchTheDownload_60284F8DC5),
                        SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.DownloadError_48A1AF912C), MessageBoxButtons.OK, SysBot.Pokemon.WinForms.Controls.ThemedMessageIcon.Error);
                }
            }
            catch (Exception ex)
            {
                SysBot.Pokemon.WinForms.Controls.ThemedMessageBox.Show(SysBot.Pokemon.Localization.AppLocalization.Format(SysBot.Pokemon.Localization.UserMessageKeys.UpdateFailed_A1196605DE, new object?[] { ex.Message }), SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.UpdateError_0A2F5408EE), MessageBoxButtons.OK, SysBot.Pokemon.WinForms.Controls.ThemedMessageIcon.Error);
            }
            finally
            {
                buttonDownload.Enabled = true;
                buttonDownload.Text = isUpdateAvailable ? SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.DownloadUpdate_18AF6E5923) : SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.ReDownloadLatestVersion_9CE8933786);
            }
        }


        private static async Task<string> StartDownloadProcessAsync(string downloadUrl)
        {
            Main.IsUpdating = true;
            string tempPath = Path.Combine(Path.GetTempPath(), $"SysBot.Pokemon.WinForms_{Guid.NewGuid()}.exe");
            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Add("User-Agent", "TradeDex");
                var response = await client.GetAsync(downloadUrl);
                response.EnsureSuccessStatusCode();
                var fileBytes = await response.Content.ReadAsByteArrayAsync();
                await File.WriteAllBytesAsync(tempPath, fileBytes);
            }
            return tempPath;
        }
        private void InstallUpdate(string downloadedFilePath)
        {
            try
            {
                string currentExePath = Application.ExecutablePath;
                string applicationDirectory = Path.GetDirectoryName(currentExePath) ?? "";
                string executableName = Path.GetFileName(currentExePath);
                string backupPath = Path.Combine(applicationDirectory, $"{executableName}.backup");
                // Create batch file for update process
                string batchPath = Path.Combine(Path.GetTempPath(), "UpdateSysBot.bat");
                string batchContent = @$"
                                            @echo off
                                            timeout /t 2 /nobreak >nul
                                            echo Updating SysBot...
                                            rem Backup current version
                                            if exist ""{currentExePath}"" (
                                                if exist ""{backupPath}"" (
                                                    del ""{backupPath}""
                                                )
                                                move ""{currentExePath}"" ""{backupPath}""
                                            )
                                            rem Install new version
                                            move ""{downloadedFilePath}"" ""{currentExePath}""
                                            rem Start new version
                                            start """" ""{currentExePath}""
                                            rem Clean up
                                            del ""%~f0""
                                            ";
                File.WriteAllText(batchPath, batchContent);
                // Start the update batch file
                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = batchPath,
                    CreateNoWindow = true,
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(startInfo);
                // Exit the current instance
                Application.Exit();
            }
            catch (Exception ex)
            {
                SysBot.Pokemon.WinForms.Controls.ThemedMessageBox.Show(SysBot.Pokemon.Localization.AppLocalization.Format(SysBot.Pokemon.Localization.UserMessageKeys.FailedToInstallUpdate_6E17651CEB, new object?[] { ex.Message }), SysBot.Pokemon.Localization.AppLocalization.Get(SysBot.Pokemon.Localization.UserMessageKeys.UpdateError_0A2F5408EE), MessageBoxButtons.OK, SysBot.Pokemon.WinForms.Controls.ThemedMessageIcon.Error);
            }
        }

        private static string L(string message) => AppLocalization.LocalizeRuntimeMessage(message);
    }
}
