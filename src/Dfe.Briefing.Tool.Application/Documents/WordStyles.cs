using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Dfe.Briefing.Tool.Application.Documents;

/// <summary>
/// The Word document's styles, matching the briefing's look on the page (briefing-output.scss): Arial in place of GDS
/// Transport, which Word doesn't have, with headings at the same sizes relative to the text. Headings use Word's own
/// heading styles, so the navigation pane and a table of contents find them.
/// </summary>
internal static class WordStyles
{
    public const string Normal = "Normal";
    public const string ListParagraph = "ListParagraph";
    public const string TableText = "BriefingTableText";
    public const string Footer = "Footer";
    public const string Hyperlink = "Hyperlink";
    public const string HeadingPrefix = "Heading";

    public const string TextColour = "0B0C0C";
    public const string BorderColour = "B1B4B6";
    private const string LinkColour = "1D70B8";
    private const string SecondaryTextColour = "505A5F";
    private const string Font = "Arial";

    // Sizes in half-points: the page's 19px text is 11pt here, and its headings keep their sizes relative to it.
    private const string TextSize = "22";
    private const string FooterSize = "18";

    public static string Heading(int level) => $"{HeadingPrefix}{level}";

    public static void Add(MainDocumentPart main)
    {
        var part = main.AddNewPart<StyleDefinitionsPart>();
        part.Styles = new Styles(
            Defaults(),
            ParagraphStyle(Normal, "Normal", null, null),
            HeadingStyle(1, before: "240", after: "300", size: "40"),
            HeadingStyle(2, before: "360", after: "200", size: "28"),
            HeadingStyle(3, before: "240", after: "150", size: "24"),
            HeadingStyle(4, before: "180", after: "100", size: "22"),
            ParagraphStyle(ListParagraph, "List Paragraph", Spacing(before: "0", after: "80"), null),
            ParagraphStyle(TableText, "Briefing table text", Spacing(before: "0", after: "0"), null),
            ParagraphStyle(Footer, "footer", Spacing(before: "0", after: "0"), FooterRun()),
            HyperlinkStyle());
    }

    private static DocDefaults Defaults()
        => new(
            new RunPropertiesDefault
            {
                RunPropertiesBaseStyle = new RunPropertiesBaseStyle(
                    new RunFonts { Ascii = Font, HighAnsi = Font, ComplexScript = Font, EastAsia = Font },
                    new Color { Val = TextColour },
                    new FontSize { Val = TextSize },
                    new FontSizeComplexScript { Val = TextSize },
                    new Languages { Val = "en-GB" }),
            },
            new ParagraphPropertiesDefault
            {
                ParagraphPropertiesBaseStyle = new ParagraphPropertiesBaseStyle
                {
                    SpacingBetweenLines = new SpacingBetweenLines { Before = "0", After = "200", Line = "276", LineRule = LineSpacingRuleValues.Auto },
                },
            });

    private static Style HeadingStyle(int level, string before, string after, string size)
        => ParagraphStyle(Heading(level), $"heading {level}",
            new StyleParagraphProperties(
                new KeepNext(),
                new KeepLines(),
                new SpacingBetweenLines { Before = before, After = after },
                new OutlineLevel { Val = level - 1 }),
            Bold(size));

    private static Style ParagraphStyle(string id, string name, StyleParagraphProperties? paragraph, StyleRunProperties? run)
    {
        var style = new Style { Type = StyleValues.Paragraph, StyleId = id };
        style.AppendChild(new StyleName { Val = name });

        if (id == Normal)
            style.Default = true;
        else
            style.Append(new BasedOn { Val = Normal }, new NextParagraphStyle { Val = Normal });

        style.AppendChild(new PrimaryStyle());
        if (paragraph is not null)
            style.AppendChild(paragraph);
        if (run is not null)
            style.AppendChild(run);

        return style;
    }

    private static StyleParagraphProperties Spacing(string before, string after)
        => new() { SpacingBetweenLines = new SpacingBetweenLines { Before = before, After = after } };

    private static StyleRunProperties Bold(string size)
        => new(new Bold(), new BoldComplexScript(), new FontSize { Val = size }, new FontSizeComplexScript { Val = size });

    private static StyleRunProperties FooterRun()
        => new(new Color { Val = SecondaryTextColour }, new FontSize { Val = FooterSize }, new FontSizeComplexScript { Val = FooterSize });

    private static Style HyperlinkStyle()
        => new(
            new StyleName { Val = Hyperlink },
            new UnhideWhenUsed(),
            new StyleRunProperties(new Color { Val = LinkColour }, new Underline { Val = UnderlineValues.Single }))
        {
            Type = StyleValues.Character,
            StyleId = Hyperlink,
        };
}
