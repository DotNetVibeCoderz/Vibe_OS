using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace BuitenzorgAppBrowser.Controls;

/// <summary>
/// Clean, zero-dependency Avalonia Markdown renderer supporting headings,
/// blockquotes/callouts, fenced code blocks (JetBrains Mono), GFM tables,
/// horizontal rules, bullet/numbered lists, inline formatting, and local images.
/// </summary>
public static class MarkdownRenderer
{
    public static Control Render(string markdown, string baseDir, bool dark)
    {
        var panel = new StackPanel { Spacing = 10 };
        if (string.IsNullOrWhiteSpace(markdown)) return panel;

        var ink = Solid(dark ? "#EEF4EF" : "#11241E");
        var muted = Solid(dark ? "#95B0A6" : "#4A665D");
        var gold = Solid(dark ? "#DFBA5E" : "#966E1B");
        var accent = Solid(dark ? "#5ED3A4" : "#147254");
        var codeBg = Solid(dark ? "#0A1512" : "#E8EFEA");
        var cardBg = Solid(dark ? "#101E1A" : "#F1F6F2");
        var border = Solid(dark ? "#223A32" : "#C9D8CE");
        var monoFont = new FontFamily("avares://BuitenzorgAppBrowser/Assets/Fonts#JetBrains Mono");
        var uiFont = new FontFamily("avares://BuitenzorgAppBrowser/Assets/Fonts#Plus Jakarta Sans");

        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        int i = 0;
        while (i < lines.Length)
        {
            string line = lines[i];
            string trim = line.Trim();

            if (string.IsNullOrWhiteSpace(trim)) { i++; continue; }

            // Fenced code block
            if (trim.StartsWith("```"))
            {
                string lang = trim[3..].Trim();
                var sb = new StringBuilder();
                i++;
                while (i < lines.Length && !lines[i].TrimStart().StartsWith("```"))
                {
                    sb.AppendLine(lines[i]);
                    i++;
                }
                i++;
                var box = new Border
                {
                    Background = codeBg,
                    BorderBrush = border,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(14, 12),
                    Child = new StackPanel
                    {
                        Spacing = 6,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = string.IsNullOrEmpty(lang) ? "CODE" : lang.ToUpperInvariant(),
                                FontSize = 10,
                                FontWeight = FontWeight.Bold,
                                LetterSpacing = 1.5,
                                Foreground = gold,
                                FontFamily = uiFont
                            },
                            new SelectableTextBlock
                            {
                                Text = sb.ToString().TrimEnd(),
                                FontFamily = monoFont,
                                FontSize = 12.5,
                                Foreground = ink,
                                TextWrapping = TextWrapping.Wrap
                            }
                        }
                    }
                };
                panel.Children.Add(box);
                continue;
            }

            // Horizontal rule
            if (trim is "---" or "***" or "___")
            {
                panel.Children.Add(new Border { Height = 1, Background = border, Margin = new Thickness(0, 6) });
                i++;
                continue;
            }

            // Headings
            if (trim.StartsWith("#"))
            {
                int lvl = 0;
                while (lvl < trim.Length && trim[lvl] == '#') lvl++;
                string text = trim[lvl..].Trim();
                double size = lvl switch { 1 => 26, 2 => 19, 3 => 15.5, _ => 14 };
                panel.Children.Add(new TextBlock
                {
                    Text = CleanInline(text),
                    FontFamily = uiFont,
                    FontSize = size,
                    FontWeight = FontWeight.Bold,
                    Foreground = lvl == 2 ? gold : ink,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, lvl == 1 ? 4 : 10, 0, 2)
                });
                i++;
                continue;
            }

            // Blockquote
            if (trim.StartsWith(">"))
            {
                var qLines = new List<string>();
                while (i < lines.Length && lines[i].TrimStart().StartsWith(">"))
                {
                    qLines.Add(lines[i].TrimStart()[1..].Trim());
                    i++;
                }
                panel.Children.Add(new Border
                {
                    Background = cardBg,
                    BorderBrush = gold,
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    CornerRadius = new CornerRadius(0, 10, 10, 0),
                    Padding = new Thickness(14, 10),
                    Child = BuildRichText(string.Join(" ", qLines), uiFont, monoFont, 13, muted, accent, gold)
                });
                continue;
            }

            // Markdown image ![alt](path)
            var imgMatch = Regex.Match(trim, @"^!\[([^\]]*)\]\(([^)]+)\)$");
            if (imgMatch.Success)
            {
                string alt = imgMatch.Groups[1].Value;
                string rel = imgMatch.Groups[2].Value.Trim();
                string full = Path.IsPathRooted(rel) ? rel : Path.GetFullPath(Path.Combine(baseDir, rel));
                if (File.Exists(full))
                {
                    try
                    {
                        var bmp = new Bitmap(full);
                        panel.Children.Add(new Border
                        {
                            Background = cardBg,
                            BorderBrush = border,
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(14),
                            Padding = new Thickness(6),
                            Child = new StackPanel
                            {
                                Spacing = 6,
                                Children =
                                {
                                    new Image { Source = bmp, Stretch = Stretch.Uniform, MaxHeight = 360 },
                                    new TextBlock { Text = alt, FontSize = 11.5, Foreground = muted, HorizontalAlignment = HorizontalAlignment.Center }
                                }
                            }
                        });
                    }
                    catch { }
                }
                i++;
                continue;
            }

            // GFM Table
            if (trim.StartsWith("|") && i + 1 < lines.Length && lines[i + 1].Trim().StartsWith("|") && lines[i + 1].Contains("---"))
            {
                var rows = new List<string[]>();
                while (i < lines.Length && lines[i].Trim().StartsWith("|"))
                {
                    string r = lines[i].Trim().Trim('|');
                    if (!Regex.IsMatch(r, @"^[\s|:-]+$"))
                        rows.Add(r.Split('|'));
                    i++;
                }
                if (rows.Count > 0)
                {
                    int cols = rows[0].Length;
                    var grid = new Grid { Margin = new Thickness(0, 4) };
                    for (int c = 0; c < cols; c++) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
                    for (int r = 0; r < rows.Count; r++)
                    {
                        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                        bool hdr = r == 0;
                        for (int c = 0; c < Math.Min(cols, rows[r].Length); c++)
                        {
                            var cell = new Border
                            {
                                Background = hdr ? codeBg : (r % 2 == 0 ? cardBg : Brushes.Transparent),
                                BorderBrush = border,
                                BorderThickness = new Thickness(0, 0, 0, 1),
                                Padding = new Thickness(10, 8),
                                Child = new TextBlock
                                {
                                    Text = CleanInline(rows[r][c].Trim()),
                                    FontFamily = uiFont,
                                    FontSize = hdr ? 11.5 : 12.5,
                                    FontWeight = hdr ? FontWeight.Bold : FontWeight.Normal,
                                    Foreground = hdr ? gold : ink,
                                    TextWrapping = TextWrapping.Wrap
                                }
                            };
                            Grid.SetRow(cell, r);
                            Grid.SetColumn(cell, c);
                            grid.Children.Add(cell);
                        }
                    }
                    panel.Children.Add(new Border
                    {
                        BorderBrush = border,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(12),
                        ClipToBounds = true,
                        Child = grid
                    });
                }
                continue;
            }

            // Bullet / ordered list
            if (trim.StartsWith("- ") || trim.StartsWith("* ") || Regex.IsMatch(trim, @"^\d+\.\s"))
            {
                var listPanel = new StackPanel { Spacing = 5, Margin = new Thickness(8, 2, 0, 4) };
                while (i < lines.Length)
                {
                    string lt = lines[i].Trim();
                    string marker;
                    string body;
                    if (lt.StartsWith("- ") || lt.StartsWith("* ")) { marker = "◆"; body = lt[2..].Trim(); }
                    else if (Regex.IsMatch(lt, @"^\d+\.\s"))
                    {
                        int dot = lt.IndexOf('.');
                        marker = lt[..(dot + 1)];
                        body = lt[(dot + 1)..].Trim();
                    }
                    else break;

                    var row = new Grid { ColumnDefinitions = new ColumnDefinitions("24,*") };
                    row.Children.Add(new TextBlock { Text = marker, Foreground = accent, FontSize = 11, Margin = new Thickness(0, 2, 0, 0) });
                    var txt = BuildRichText(body, uiFont, monoFont, 13.5, ink, accent, gold);
                    Grid.SetColumn(txt, 1);
                    row.Children.Add(txt);
                    listPanel.Children.Add(row);
                    i++;
                }
                panel.Children.Add(listPanel);
                continue;
            }

            // Normal paragraph
            var pLines = new List<string>();
            while (i < lines.Length)
            {
                string lt = lines[i].Trim();
                if (string.IsNullOrWhiteSpace(lt) || lt.StartsWith("#") || lt.StartsWith("```") || lt.StartsWith(">") || lt.StartsWith("|") || lt.StartsWith("- ") || lt.StartsWith("* ") || lt.StartsWith("![")) break;
                pLines.Add(lt);
                i++;
            }
            if (pLines.Count > 0)
                panel.Children.Add(BuildRichText(string.Join(" ", pLines), uiFont, monoFont, 13.5, ink, accent, gold));
        }

        return panel;
    }

    static SelectableTextBlock BuildRichText(string text, FontFamily ui, FontFamily mono, double size, IBrush ink, IBrush accent, IBrush gold)
    {
        var tb = new SelectableTextBlock
        {
            FontFamily = ui,
            FontSize = size,
            Foreground = ink,
            LineHeight = size * 1.55,
            TextWrapping = TextWrapping.Wrap,
        };
        // Tokenize **`code`**, **bold**, `code`, and [label](url)
        var pattern = new Regex(@"(\*\*`[^`]+`\*\*|\*\*[^*]+\*\*|`[^`]+`|\[[^\]]+\]\([^)]+\))");
        int last = 0;
        foreach (Match m in pattern.Matches(text))
        {
            if (m.Index > last) tb.Inlines!.Add(new Run(text[last..m.Index]));
            string tok = m.Value;
            if (tok.StartsWith("**`") && tok.EndsWith("`**"))
                tb.Inlines!.Add(new Run(tok[3..^3]) { FontFamily = mono, FontWeight = FontWeight.Bold, FontSize = size - 1, Foreground = accent });
            else if (tok.StartsWith("**") && tok.EndsWith("**"))
                tb.Inlines!.Add(new Run(tok[2..^2]) { FontWeight = FontWeight.Bold, Foreground = ink });
            else if (tok.StartsWith("`") && tok.EndsWith("`"))
                tb.Inlines!.Add(new Run(tok[1..^1]) { FontFamily = mono, FontSize = size - 1, Foreground = accent });
            else if (tok.StartsWith("["))
            {
                int close = tok.IndexOf(']');
                tb.Inlines!.Add(new Run(tok[1..close]) { Foreground = gold, FontWeight = FontWeight.SemiBold });
            }
            last = m.Index + m.Length;
        }
        if (last < text.Length) tb.Inlines!.Add(new Run(text[last..]));
        return tb;
    }

    static string CleanInline(string s) => Regex.Replace(s, @"\*\*|`|\[([^\]]+)\]\([^)]+\)", m => m.Groups[1].Success ? m.Groups[1].Value : "");

    static SolidColorBrush Solid(string hex) => new SolidColorBrush(Color.Parse(hex));
}
