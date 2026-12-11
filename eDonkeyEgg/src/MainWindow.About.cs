using System;
using System.Collections.Generic;
using eDonkeyEgg.Core;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace eDonkeyEgg
{
    /// <summary>“关于”页：软件名、版本号、README 说明与制作署名。</summary>
    public sealed partial class MainWindow
    {
        private void FillAboutPage()
        {
            AboutVersionText.Text = AppInfo.VersionText;
            AuthorText.Text = AppInfo.AuthorLine;
            AboutRuntimeText.Text = AppInfo.RuntimeText;
            if (_aboutFilled) return;
            _aboutFilled = true;
            try
            {
                RenderMarkdown(AboutRichText, AppInfo.ReadmeText);
            }
            catch (Exception ex)
            {
                Log.Error("渲染关于页失败", ex);
                Paragraph paragraph = new Paragraph();
                paragraph.Inlines.Add(new Run { Text = "说明文字加载失败：" + ex.Message });
                AboutRichText.Blocks.Add(paragraph);
            }
        }

        /// <summary>点击“关于”页里的 GitHub 链接，用默认浏览器打开仓库主页。</summary>
        private void OnAboutRepoLinkClick(object sender, RoutedEventArgs e)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(AppInfo.RepositoryUrl)
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Log.Error("打开 GitHub 仓库失败", ex);
            }
        }

        /// <summary>把 README.md 粗渲染成 RichTextBlock 段落（标题、列表、表格、粗体、行内代码）。</summary>
        internal static void RenderMarkdown(RichTextBlock block, string markdown)
        {
            if (block == null) return;
            block.Blocks.Clear();
            if (string.IsNullOrEmpty(markdown)) return;

            string[] lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            foreach (string raw in lines)
            {
                string line = raw.TrimEnd();
                string trimmed = line.Trim();
                if (trimmed.Length == 0) continue;

                // 图片、引用块、分隔线不展示。
                if (trimmed.StartsWith("![", StringComparison.Ordinal)) continue;
                if (trimmed.StartsWith(">", StringComparison.Ordinal)) continue;
                if (trimmed == "---" || trimmed == "***") continue;

                // 表格：表头分隔行丢掉，其余按“列  列”排成一行。
                if (trimmed.StartsWith("|", StringComparison.Ordinal))
                {
                    string[] cells = trimmed.Trim('|').Split('|');
                    bool separator = true;
                    List<string> values = new List<string>();
                    foreach (string cell in cells)
                    {
                        string value = cell.Trim();
                        values.Add(value);
                        if (value.Length == 0) continue;
                        foreach (char ch in value)
                        {
                            if (ch != '-' && ch != ':' && ch != ' ') separator = false;
                        }
                    }
                    if (separator) continue;
                    AddParagraph(block, string.Join("    ", values.ToArray()), 0, 10, false);
                    continue;
                }

                if (trimmed.StartsWith("### ", StringComparison.Ordinal))
                {
                    AddParagraph(block, trimmed.Substring(4), 10, 10.5, true);
                }
                else if (trimmed.StartsWith("## ", StringComparison.Ordinal))
                {
                    AddParagraph(block, trimmed.Substring(3), 12, 11.5, true);
                }
                else if (trimmed.StartsWith("# ", StringComparison.Ordinal))
                {
                    AddParagraph(block, trimmed.Substring(2), 14, 13, true);
                }
                else if (trimmed.StartsWith("- ", StringComparison.Ordinal) ||
                         trimmed.StartsWith("* ", StringComparison.Ordinal))
                {
                    AddParagraph(block, "• " + trimmed.Substring(2), 10, 10.5, false);
                }
                else
                {
                    AddParagraph(block, trimmed, 0, 10.5, false);
                }
            }
        }

        private static void AddParagraph(RichTextBlock block, string text, double indent, double fontSize, bool bold)
        {
            if (string.IsNullOrEmpty(text)) return;
            Paragraph paragraph = new Paragraph();
            paragraph.Margin = new Thickness(indent, 0, 0, 4);
            paragraph.FontSize = fontSize;
            if (bold) paragraph.FontWeight = FontWeights.SemiBold;
            AddInline(paragraph, text);
            block.Blocks.Add(paragraph);
        }

        private static void AddInline(Paragraph paragraph, string text)
        {
            // 先按 ** 分段处理粗体，再按 ` 分段处理行内代码。
            string[] parts = text.Split(new string[] { "**" }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length == 0) continue;
                AddCodeInline(paragraph, parts[i], (i % 2) == 1);
            }
        }

        private static void AddCodeInline(Paragraph paragraph, string text, bool bold)
        {
            string[] pieces = text.Split('`');
            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i].Length == 0) continue;
                Run run = new Run();
                run.Text = pieces[i];
                if (bold) run.FontWeight = FontWeights.SemiBold;
                if ((i % 2) == 1)
                {
                    run.FontFamily = new FontFamily("Consolas");
                    SolidColorBrush accent = Res.Brush("AccentDarkBrush");
                    if (accent != null) run.Foreground = accent;
                }
                paragraph.Inlines.Add(run);
            }
        }
    }
}
