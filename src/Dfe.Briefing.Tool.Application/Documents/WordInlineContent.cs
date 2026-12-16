using AngleSharp.Dom;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using System.Text.RegularExpressions;

namespace Dfe.Briefing.Tool.Application.Documents;

/// <summary>
/// The runs of one paragraph from the HTML within it: its text, with white space collapsed as a browser does, its line
/// breaks, and its links to web pages, which stay links in Word.
/// </summary>
internal sealed partial class WordInlineContent
{
    private readonly MainDocumentPart main;
    private readonly bool isBold;
    private readonly List<OpenXmlElement> content = [];

    // Starts true, so white space at the start of the paragraph is dropped.
    private bool endsWithSpace = true;

    private WordInlineContent(MainDocumentPart main, bool isBold)
    {
        this.main = main;
        this.isBold = isBold;
    }

    /// <returns>The runs and links of <paramref name="nodes"/>; none when they hold no text.</returns>
    public static List<OpenXmlElement> From(MainDocumentPart main, IEnumerable<INode> nodes, bool isBold = false)
    {
        var inline = new WordInlineContent(main, isBold);
        foreach (var node in nodes)
            inline.Add(node, link: null);

        return inline.Finish();
    }

    /// <returns>A run of plain text.</returns>
    public static Run Text(string text, bool isBold = false)
        => CreateRun(text, isBold, isLink: false);

    private void Add(INode node, Hyperlink? link)
    {
        switch (node)
        {
            case IText text:
                AddText(text.Data, link);
                break;
            case IElement { LocalName: "br" }:
                var lineBreak = new Run();
                lineBreak.AppendChild(new Break());
                Append(lineBreak, link);
                endsWithSpace = true;
                break;
            case IElement { LocalName: "a" } anchor when link is null && WebAddress(anchor) is { } address:
                AddLink(anchor, address);
                break;
            case IElement element:
                foreach (var child in element.ChildNodes)
                    Add(child, link);
                break;
        }
    }

    private void AddText(string text, Hyperlink? link)
    {
        var collapsed = WhiteSpace().Replace(text, " ");
        if (endsWithSpace)
            collapsed = collapsed.TrimStart();

        if (collapsed.Length == 0)
            return;

        endsWithSpace = collapsed.EndsWith(' ');
        Append(CreateRun(collapsed, isBold, isLink: link is not null), link);
    }

    // A link to a web page stays a link; its text is the link's own, or else its address.
    private void AddLink(IElement anchor, Uri address)
    {
        var link = new Hyperlink { Id = main.AddHyperlinkRelationship(address, true).Id, History = true };
        content.Add(link);

        foreach (var child in anchor.ChildNodes)
            Add(child, link);

        if (!link.Elements<Run>().Any())
            link.AppendChild(CreateRun(address.ToString(), isBold, isLink: true));
    }

    private void Append(Run run, Hyperlink? link)
    {
        if (link is null)
            content.Add(run);
        else
            link.AppendChild(run);
    }

    private List<OpenXmlElement> Finish()
    {
        if (content.SelectMany(element => element.Descendants<Text>()).LastOrDefault() is { } last)
            last.Text = last.Text.TrimEnd();

        return content.Any(element => element.Descendants<Text>().Any(text => text.Text.Length > 0) || element.Descendants<Break>().Any())
            ? content
            : [];
    }

    private static Run CreateRun(string text, bool isBold, bool isLink)
    {
        var run = new Run();
        if (isBold || isLink)
        {
            var properties = new RunProperties();
            if (isLink)
                properties.AppendChild(new RunStyle { Val = WordStyles.Hyperlink });
            if (isBold)
                properties.AppendChild(new Bold());
            run.RunProperties = properties;
        }

        run.AppendChild(new Text(text) { Space = SpaceProcessingModeValues.Preserve });
        return run;
    }

    // Only links to web pages: the sanitizer keeps no other kind of address.
    private static Uri? WebAddress(IElement anchor)
        => Uri.TryCreate(anchor.GetAttribute("href"), UriKind.Absolute, out var address)
           && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp)
            ? address
            : null;

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
