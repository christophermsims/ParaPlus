using DocumentFormat.OpenXml.Packaging;
using ParaPlus.Business.Model;
using SkiaSharp;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace ParaPlus.Business.Presentations;

internal static partial class QuarterlyPortfolioPresentation
{
    private static void PopulateFilingCards(SlidePart slide, OnePagerDetails detail, string product)
    {
        string title = detail.Title.Any(char.IsUpper) && !detail.Title.Any(char.IsLower)
            ? ReportCulture.TextInfo.ToTitleCase(detail.Title.ToLower(ReportCulture))
            : detail.Title;
        string inventors = string.Join(", ", QuarterlyPortfolioData.InventorNames(detail.AllInventors));
        string[] references = [$"Zoom ref.  {DisplayValue(detail.ZOOM_REF)}",
            $"Law firm ref.  {DisplayValue(detail.LAWFIRM_REF)}", $"Filing date  {DisplayValue(detail.FilingDate)}"];
        string[] classification = [$"Product  {DisplayValue(product)}", $"Technology  {DisplayValue(detail.Technology)}"];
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

        if (string.IsNullOrWhiteSpace(detail.ContentDownloadUrl))
        {
            var figure = Transform(slide, "FigureCard");
            long right = figure.Offset!.X!.Value + figure.Extents!.Cx!.Value;
            long left = Transform(slide, "UseCaseCard").Offset!.X!.Value;
            foreach (string name in new[] { "UseCaseCard", "UseCaseHeading", "UseCase_Text", "SubjectMatterCard", "SubjectMatterHeading", "SubjectMatter_Text" })
            {
                var frame = Transform(slide, name);
                long inset = frame.Offset!.X!.Value - left;
                frame.Extents!.Cx = right - frame.Offset.X!.Value - inset;
            }

            NamedShape(slide, "FigureCard")!.Remove();
            NamedShape(slide, "FigureHeading")!.Remove();
            NamedShape(slide, "Image")!.Remove();
        }

        var useCase = Lines(DisplayValue(detail.IllustrativeUseCase));
        var subjectMatter = Lines(DisplayValue(detail.GeneralSubjectMatter));
        SetText(slide, "UseCase_Text", useCase);
        SetText(slide, "SubjectMatter_Text", subjectMatter);
        FitFilingNarratives(slide, useCase, subjectMatter, regular);
    }

    private static void FitFilingNarratives(SlidePart slide, string[] useCase, string[] subjectMatter, SKFont font)
    {
        var topCard = Transform(slide, "UseCaseCard");
        var bottomCard = Transform(slide, "SubjectMatterCard");
        var topText = Transform(slide, "UseCase_Text");
        var bottomText = Transform(slide, "SubjectMatter_Text");
        long combinedHeight = topCard.Extents!.Cy!.Value + bottomCard.Extents!.Cy!.Value;
        long topPadding = topCard.Extents.Cy.Value - topText.Extents!.Cy!.Value;
        long bottomPadding = bottomCard.Extents.Cy.Value - bottomText.Extents!.Cy!.Value;
        long textSpace = combinedHeight - topPadding - bottomPadding;

        const int minimumFont = 650;
        long topNeeded = 0, bottomNeeded = 0;
        int size = 1050;
        for (; size >= minimumFont; size -= 50)
        {
            font.Size = size / 75f;
            topNeeded = Math.Max(Emu(43), TextHeight(useCase, font, topText.Extents.Cx!.Value));
            bottomNeeded = Math.Max(Emu(43), TextHeight(subjectMatter, font, bottomText.Extents.Cx!.Value));
            if (topNeeded + bottomNeeded <= textSpace) break;
        }

        long topHeight = Math.Clamp(topNeeded + (textSpace - topNeeded - bottomNeeded) / 2, Emu(43), textSpace - Emu(43));
        long shift = topHeight - topText.Extents.Cy!.Value;
        topCard.Extents.Cy = topHeight + topPadding;
        topText.Extents.Cy = topHeight;
        bottomCard.Offset!.Y = bottomCard.Offset.Y!.Value + shift;
        bottomCard.Extents.Cy = textSpace - topHeight + bottomPadding;
        var heading = Transform(slide, "SubjectMatterHeading").Offset!;
        heading.Y = heading.Y!.Value + shift;
        bottomText.Offset!.Y = bottomText.Offset.Y!.Value + shift;
        bottomText.Extents.Cy = textSpace - topHeight;
        ResizeFilingText(slide, "UseCase_Text", Math.Max(size, minimumFont));
        ResizeFilingText(slide, "SubjectMatter_Text", Math.Max(size, minimumFont));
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

    private static long TextHeight(string[] paragraphs, SKFont font, long width)
    {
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

                used += (used > 0 ? space : 0) + wordWidth;
            }
        }

        return Emu(lines * font.Spacing);
    }

    private static void ResizeFilingText(SlidePart slide, string name, int size)
    {
        var body = Shape<P.Shape>(slide, name).TextBody!;
        foreach (var run in body.Descendants<A.RunProperties>())
        {
            run.FontSize = size;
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
