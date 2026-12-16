using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Dfe.Briefing.Tool.Application.Documents;

/// <summary>
/// The bullets and numbers of the document's lists, nested as deep as Word allows. Every bulleted list shares one
/// definition; each numbered list gets its own, so it counts from 1.
/// </summary>
internal static class WordNumbering
{
    public const int BulletListId = 1;

    /// <summary>The deepest level Word's lists have: lists nested deeper are shown at this level.</summary>
    public const int DeepestLevel = 8;

    private const int BulletDefinitionId = 1;
    private const int NumberDefinitionId = 2;

    // Set in as the page sets its lists in, each level further than the last.
    private const int IndentPerLevel = 360;

    public static NumberingDefinitionsPart Add(MainDocumentPart main)
    {
        var part = main.AddNewPart<NumberingDefinitionsPart>();
        part.Numbering = new Numbering(
            Definition(BulletDefinitionId, NumberFormatValues.Bullet, level => level % 2 == 0 ? "•" : "o"),
            Definition(NumberDefinitionId, NumberFormatValues.Decimal, level => $"%{level + 1}."),
            new NumberingInstance { AbstractNumId = new AbstractNumId { Val = BulletDefinitionId }, NumberID = BulletListId });

        return part;
    }

    /// <returns>The id of a new numbered list, counting from 1 at <paramref name="level"/>.</returns>
    public static int AddNumberedList(NumberingDefinitionsPart part, int level)
    {
        var numbering = part.Numbering!;
        var id = numbering.Elements<NumberingInstance>().Count() + 1;
        numbering.AppendChild(new NumberingInstance(
            new AbstractNumId { Val = NumberDefinitionId },
            new LevelOverride { StartOverrideNumberingValue = new StartOverrideNumberingValue { Val = 1 }, LevelIndex = level })
        {
            NumberID = id,
        });

        return id;
    }

    /// <summary>How far a list item's text is set in at <paramref name="level"/>, in twentieths of a point.</summary>
    public static int Indent(int level) => IndentPerLevel * (level + 1);

    private static AbstractNum Definition(int id, NumberFormatValues format, Func<int, string> text)
    {
        var definition = new AbstractNum { MultiLevelType = new MultiLevelType { Val = MultiLevelValues.HybridMultilevel }, AbstractNumberId = id };
        for (var level = 0; level <= DeepestLevel; level++)
        {
            definition.AppendChild(new Level(
                new StartNumberingValue { Val = 1 },
                new NumberingFormat { Val = format },
                new LevelText { Val = text(level) },
                new LevelJustification { Val = LevelJustificationValues.Left },
                new PreviousParagraphProperties { Indentation = new Indentation { Left = Indent(level).ToString(), Hanging = IndentPerLevel.ToString() } })
            {
                LevelIndex = level,
            });
        }

        return definition;
    }
}
