using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace TelegramSlidesBot.Services;

public class QuestPdfService : IPdfService
{
    public async Task<string> CreateSlidesPdfAsync(string slidesMarkdown, string topic, CancellationToken cancellationToken)
    {
        var slides = ParseSlides(slidesMarkdown);
        QuestPDF.Settings.License = LicenseType.Community;

        string fileName = $"slides_{Sanitize(topic)}_{DateTimeOffset.Now:yyyyMMdd_HHmmss}.pdf";
        string filePath = Path.Combine(Path.GetTempPath(), fileName);

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(36);
                page.Size(PageSizes.A3.Landscape());
                page.DefaultTextStyle(x => x.FontSize(22).LineHeight(1.45f));

                page.Content().Column(col =>
                {
                    foreach (var slide in slides)
                    {
                        col.Item().Element(_ => BuildMarkdownSlide(_, slide));
                        col.Item().PageBreak();
                    }
                });
                page.Footer().AlignRight().Text(text =>
                {
                    text.Span($"{DateTime.Now:yyyy-MM-dd}").FontSize(10).Light();
                });
            });
        });

        await Task.Run(() => doc.GeneratePdf(filePath), cancellationToken);
        return filePath;
    }

    private static void BuildMarkdownSlide(IContainer container, Slide slide)
    {
        container.PaddingVertical(24).PaddingHorizontal(40).Background(Colors.White).Column(col =>
        {
            col.Spacing(14);
            // Title (H1)
            col.Item().Text(slide.Title).FontSize(48).SemiBold().FontColor(Colors.Blue.Medium);

            // Body (render markdown-ish)
            foreach (var line in slide.Lines)
            {
                col.Item().Element(c => RenderMarkdownLine(c, line));
            }
        });
    }

    private static void RenderMarkdownLine(IContainer container, string raw)
    {
        var line = raw.TrimEnd();
        if (string.IsNullOrWhiteSpace(line))
        {
            container.Height(6);
            return;
        }

        // Horizontal rule
        if (line == "---" || line == "***" || line == "___")
        {
            container.Row(r =>
            {
                r.ConstantItem(0);
                r.RelativeItem().LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
            });
            return;
        }

        // Headings
        if (line.StartsWith("## "))
        {
            container.Text(line.Substring(3)).FontSize(30).SemiBold().FontColor(Colors.Grey.Darken2);
            return;
        }

        // Blockquote
        if (line.StartsWith("> "))
        {
            container.BorderLeft(4).BorderColor(Colors.Grey.Lighten1).PaddingLeft(12)
                .Text(t => { RenderInlineMarkdown(t, line.Substring(2)); });
            return;
        }

        // List items
        if (line.StartsWith("- ") || line.StartsWith("* "))
        {
            var text = line.Substring(2).TrimStart();
            container.Row(row =>
            {
                row.ConstantItem(12).Text("•").FontSize(24).FontColor(Colors.Grey.Darken2);
                row.RelativeItem().Text(t => { RenderInlineMarkdown(t, text); });
            });
            return;
        }

        // Code block start/end
        if (line.StartsWith("```"))
        {
            // We handle code blocks at ParseSlides stage? For simplicity, treat as horizontal rule here.
            container.Row(r => { r.RelativeItem().LineHorizontal(1).LineColor(Colors.Grey.Lighten1); });
            return;
        }

        // Normal paragraph
        container.Text(t => { RenderInlineMarkdown(t, line); });
    }

    private static TextDescriptor RenderInlineMarkdown(TextDescriptor text, string content)
    {
        // Very simple inline markdown: **bold**, _italic_
        int i = 0;
        while (i < content.Length)
        {
            if (i + 1 < content.Length && content[i] == '*' && content[i + 1] == '*')
            {
                int end = content.IndexOf("**", i + 2, StringComparison.Ordinal);
                if (end > i)
                {
                    var span = content.Substring(i + 2, end - (i + 2));
                    text.Span(span).SemiBold();
                    i = end + 2;
                    continue;
                }
            }
            if (content[i] == '_' )
            {
                int end = content.IndexOf('_', i + 1);
                if (end > i)
                {
                    var span = content.Substring(i + 1, end - (i + 1));
                    text.Span(span).Italic();
                    i = end + 1;
                    continue;
                }
            }
            // plain char chunk until next marker
            int next = NextMarkerIndex(content, i);
            var plain = content.Substring(i, next - i);
            text.Span(plain);
            i = next;
        }
        return text;
    }

    private static int NextMarkerIndex(string s, int start)
    {
        int i1 = s.IndexOf("**", start, StringComparison.Ordinal);
        int i2 = s.IndexOf('_', start);
        int n = s.Length;
        if (i1 >= 0) n = Math.Min(n, i1);
        if (i2 >= 0) n = Math.Min(n, i2);
        return n;
    }

    private static List<Slide> ParseSlides(string text)
    {
        var lines = text.Replace("\r", string.Empty).Split('\n');
        var result = new List<Slide>();
        Slide? current = null;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (line.StartsWith("#"))
            {
                if (current != null) result.Add(current);
                current = new Slide { Title = line.TrimStart('#').Trim() };
            }
            else
            {
                current ??= new Slide { Title = "Slayd" };
                current.Lines.Add(line);
            }
        }
        if (current != null) result.Add(current);
        if (result.Count == 0)
        {
            result.Add(new Slide { Title = "Xulosa", Lines = { "Ma'lumot topilmadi." } });
        }
        return result;
    }

    private static string Sanitize(string s)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            s = s.Replace(c, '_');
        return new string(s.Take(60).ToArray());
    }

    private class Slide
    {
        public string Title { get; set; } = string.Empty;
        public List<string> Lines { get; set; } = new();
    }
}


