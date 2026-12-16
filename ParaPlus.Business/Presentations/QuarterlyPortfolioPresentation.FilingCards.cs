using DocumentFormat.OpenXml.Packaging;
using ParaPlus.Business.Model;
using SkiaSharp;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace ParaPlus.Business.Presentations;

internal static partial class QuarterlyPortfolioPresentation
{
    private const double CompactNarrativeLineHeight = 1.14;

    private static void PopulateFilingCards(SlidePart slide, OnePagerDetails detail, string product)
    {
        string title = detail.Title.Any(char.IsUpper) && !detail.Title.Any(char.IsLower)
            ? ReportCulture.TextInfo.ToTitleCase(detail.Title.ToLower(ReportCulture))
            : detail.Title;
        string inventors = string.Join(", ", QuarterlyPortfolioData.InventorNames(detail.AllInventors));
        string[] references = [$"Zoom ref.  {DisplayValue(detail.ZOOM_REF)}",
            $"Law firm ref.  {DisplayValue(detail.LAWFIRM_REF)}", $"Filing date  {DisplayValue(detail.FilingDate)}"];
        string[] classification = [$"Product - {DisplayValue(product)}", $"Technology - {DisplayValue(detail.Technology)}"];
        SetText(slide, "FilingTitle", title);
        SetText(slide, "FilingInventors", DisplayValue(inventors));
        SetText(slide, "FilingReferences", references);
        SetText(slide, "FilingClassification", classification);

        using var regularTypeface = SKTypeface.FromFamilyName("Inter", SKFontStyle.Normal);
        using var boldTypeface = SKTypeface.FromFamilyName("Inter", SKFontStyle.Bold);
        using var regular = new SKFont(regularTypeface);
        using var bold = new SKFont(boldTypeface);
        FitFilingText(slide, "FilingTitle", [title], bold, 2200, 1400);
        FitFilingText(slide, "FilingInventors", [inventors], regular, 1000, 750);
        FitFilingText(slide, "FilingReferences", references, regular, 850, 700);
        FitFilingText(slide, "FilingClassification", classification, regular, 900, 650);

        var useCase = Lines(DisplayValue(detail.IllustrativeUseCase));
        var subjectMatter = Lines(DisplayValue(detail.GeneralSubjectMatter));
        SetText(slide, "UseCase_Text", useCase);
        SetText(slide, "SubjectMatter_Text", subjectMatter);
        FitFilingNarratives(slide, useCase, subjectMatter, regular, detail.LAWFIRM_REF);

        if (string.IsNullOrWhiteSpace(detail.ContentDownloadUrl))
        {
            NamedShape(slide, "Image")!.Remove();
        }
    }

    private static void FitFilingNarratives(SlidePart slide, string[] useCase, string[] subjectMatter, SKFont font,
        string reference)
    {
        var topCard = Transform(slide, "UseCaseCard");
        var bottomCard = Transform(slide, "SubjectMatterCard");
        var topText = Transform(slide, "UseCase_Text");
        var bottomText = Transform(slide, "SubjectMatter_Text");
        long combinedHeight = topCard.Extents!.Cy!.Value + bottomCard.Extents!.Cy!.Value;
        long topPadding = topCard.Extents.Cy.Value - topText.Extents!.Cy!.Value;
        long bottomPadding = bottomCard.Extents.Cy.Value - bottomText.Extents!.Cy!.Value;
        long textSpace = combinedHeight - topPadding - bottomPadding;

        const long minimumTextHeight = 43 * EmuPerPixel;
        bool compact = false;
        long topNeeded = 0;
        long bottomNeeded = 0;

        int FindSize(int largest, int smallest)
        {
            for (int size = largest; size >= smallest; size -= 50)
            {
                font.Size = size / 75f;
                topNeeded = Math.Max(minimumTextHeight, TextHeight(useCase, font, topText.Extents.Cx!.Value, compact));
                bottomNeeded = Math.Max(minimumTextHeight, TextHeight(subjectMatter, font, bottomText.Extents.Cx!.Value, compact));
                if (topNeeded + bottomNeeded <= textSpace)
                {
                    return size;
                }
            }

            return 0;
        }

        int fontSize = FindSize(1050, 650);
        if (fontSize == 0)
        {
            WidenNarrativeColumn(slide);
            long extraHeight = Emu(5);
            topPadding -= extraHeight;
            bottomPadding -= extraHeight;
            textSpace += extraHeight * 2;
            compact = true;
            fontSize = FindSize(650, 100);
            if (fontSize == 0)
            {
                throw new InvalidDataException($"The full narrative for {reference} exceeds the space available on one slide.");
            }
        }

        long topHeight = topNeeded + (textSpace - topNeeded - bottomNeeded) / 2;
        long shift = topHeight + topPadding - topCard.Extents.Cy!.Value;
        topCard.Extents.Cy = topHeight + topPadding;
        topText.Extents.Cy = topHeight;
        bottomCard.Offset!.Y = bottomCard.Offset.Y!.Value + shift;
        bottomCard.Extents.Cy = textSpace - topHeight + bottomPadding;
        var heading = Transform(slide, "SubjectMatterHeading").Offset!;
        heading.Y = heading.Y!.Value + shift;
        bottomText.Offset!.Y = bottomText.Offset.Y!.Value + shift;
        bottomText.Extents.Cy = textSpace - topHeight;
        ResizeFilingText(slide, "UseCase_Text", fontSize, compact);
        ResizeFilingText(slide, "SubjectMatter_Text", fontSize, compact);
    }

    private static void WidenNarrativeColumn(SlidePart slide)
    {
        long extraWidth = Emu(53);
        foreach (string name in new[] { "UseCaseCard", "UseCaseHeading", "UseCase_Text",
            "SubjectMatterCard", "SubjectMatterHeading", "SubjectMatter_Text" })
        {
            var frame = Transform(slide, name);
            frame.Extents!.Cx = frame.Extents.Cx!.Value + extraWidth;
        }

        foreach (string name in new[] { "FigureCard", "FigureHeading", "Image" })
        {
            var frame = Transform(slide, name);
            frame.Offset!.X = frame.Offset.X!.Value + extraWidth;
            frame.Extents!.Cx = frame.Extents.Cx!.Value - extraWidth;
        }
    }

    private static void FitFilingText(SlidePart slide, string name, string[] lines, SKFont font, int size, int minimum)
    {
        var frame = Transform(slide, name).Extents!;
        for (; size > minimum; size -= 50)
        {
            font.Size = size / 75f;
            if (TextHeight(lines, font, frame.Cx!.Value) <= frame.Cy!.Value) break;
        }

        ResizeFilingText(slide, name, size);
    }

    private static long TextHeight(string[] paragraphs, SKFont font, long width, bool compact = false)
    {
        // Leave room for differences in wrapping and line metrics between Skia and PowerPoint.
        float limit = (float)width / EmuPerPixel * .97f;
        float space = font.MeasureText(" ");
        int lines = 0;
        foreach (string paragraph in paragraphs)
        {
            lines++;
            float used = 0;
            foreach (string word in paragraph.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                float wordWidth = font.MeasureText(word);
                if (used > 0 && used + space + wordWidth > limit)
                {
                    lines++;
                    used = 0;
                }

                if (wordWidth > limit)
                {
                    ReadOnlySpan<char> rest = word;
                    while (font.MeasureText(rest) > limit)
                    {
                        int count = Math.Max(1, font.BreakText(rest, limit));
                        rest = rest[count..];
                        lines++;
                    }

                    wordWidth = font.MeasureText(rest);
                }

                used += (used > 0 ? space : 0) + wordWidth;
            }
        }

        double lineHeight = Math.Max(font.Spacing * 1.04, font.Size * 1.22);
        double lineAdvance = compact ? font.Size * CompactNarrativeLineHeight : lineHeight;
        return Emu(lineHeight + (lines - 1) * lineAdvance);
    }

    private static void ResizeFilingText(SlidePart slide, string name, int size, bool compact = false)
    {
        var body = Shape<P.Shape>(slide, name).TextBody!;
        foreach (var run in body.Descendants<A.RunProperties>())
        {
            run.FontSize = size;
        }

        foreach (var paragraph in body.Elements<A.Paragraph>())
        {
            if (paragraph.GetFirstChild<A.EndParagraphRunProperties>() is { } end)
            {
                end.FontSize = size;
            }

            if (compact)
            {
                var paragraphProperties = paragraph.ParagraphProperties ??= new A.ParagraphProperties();
                int lineSpacing = (int)Math.Round(size * CompactNarrativeLineHeight);
                paragraphProperties.LineSpacing = new A.LineSpacing(new A.SpacingPoints { Val = lineSpacing });
            }
        }

        // PowerPoint can still fit the text if the machine substitutes a different font.
        var properties = body.BodyProperties!;
        properties.RemoveAllChildren<A.NoAutoFit>();
        properties.RemoveAllChildren<A.ShapeAutoFit>();
        if (properties.GetFirstChild<A.NormalAutoFit>() is null)
        {
            properties.AddChild(new A.NormalAutoFit());
        }
    }

    private static string DisplayValue(string text) => string.IsNullOrWhiteSpace(text) ? "—" : text;
}
