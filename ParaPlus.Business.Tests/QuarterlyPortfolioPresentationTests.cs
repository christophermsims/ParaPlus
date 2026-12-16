using DocumentFormat.OpenXml.Packaging;
using ParaPlus.Business.FileProcessing;
using ParaPlus.Business.Model;
using ParaPlus.Business.Presentations;
using Xunit;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace ParaPlus.Business.Tests;

public sealed class QuarterlyPortfolioPresentationTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("paraplus-portfolio-").FullName;

    [Theory]
    [InlineData("EXAMPLE FILING FOR IMAGE PROCESSING", "Example Filing For Image Processing")]
    [InlineData("Example filing for AI-assisted image processing", "Example filing for AI-assisted image processing")]
    public void BuildsThePortfolioTemplateFromTheExistingExports(string sourceTitle, string expectedTitle)
    {
        string onePagers = Write("one-pagers.csv", $"""
            Patent: Patent ID,Law Firm Reference,Title,General Subject Matter,Illustrative Use Case,Filing Date,All Inventors,Filing Date Fiscal Quarter,All Categories,Content Download URL,Designated Product
            APP-001,REF-1,{sourceTitle},Example subject,Example use case,8/3/2026,"Alice Example, Bob Example",FY2027 Q3,,,Meetings
            """);
        string filings = Write("filings.csv", """
            Patent: Patent ID,Law Firm Reference,Application Number,Filing Date Fiscal Quarter,All Inventors,Designated Product
            P1,R1,1,2026 Q3,Alice Example,Meetings
            P2,R2,2,2027 Q3," Bob Example, Alice Example, Alice Example ",Meetings
            P3,R3,3,2027 Q3,Alice Example,Meetings
            P4,R4,4,2027 Q4,Bob Example,Meetings
            """);
        string issuances = Write("issuances.csv", """
            Patent: Patent ID,Law Firm Reference,Application Number,Patent Number,Issue Date Fiscal Quarter,All Inventors,Designated Product
            P1,R1,1,101,2027 Q3,"Alice Example, Bob Example",Meetings
            """);
        var builder = new OnePagerPresentationBuilder(new OnePagerFileProcessor(new OnePagerFileVerifier()),
            new QuarterlyPatentFilingsSummaryService(filings), new QuarterlyPatentIssuancesSummaryService(issuances), _ => { })
        {
            QuarterlyOnePagersFilePath = onePagers,
            TemplateFilePath = Path.Combine(AppContext.BaseDirectory, "QuarterlyPatentApplications_Template.pptx"),
            OutputFolder = _folder
        };

        builder.BuildPresentation("2026 Q1", "2027 Q3");

        using var document = PresentationDocument.Open(Path.Combine(_folder, "FY2027 Q3 Patent Applications.pptx"), false);
        var part = document.PresentationPart!;
        var slides = part.Presentation!.SlideIdList!.Elements<P.SlideId>()
            .Select(id => (SlidePart)part.GetPartById(id.RelationshipId!)).ToArray();

        Assert.Equal(6, slides.Length);
        Assert.Equal("August 1, 2026 – October 31, 2026", Text(slides[0], "ReportDates"));
        Assert.Equal("3", Text(slides[2], "ExecutiveFamilies"));
        Assert.Equal("+100%", Text(slides[2], "ExecutiveGrowth"));
        Assert.Equal("0", Text(slides[3], "Trend2Filings"));
        Assert.Equal("2", Text(slides[3], "DashboardProduct1Filings"));
        Assert.Equal("Alice Example", Text(slides[3], "DashboardTopFilers"));
        Assert.Equal("2 Patent Applications", Text(slides[3], "DashboardTopFilingCount"));
        Assert.Equal("Alice Example\nBob Example", Text(slides[3], "DashboardTopIssuers"));
        Assert.Equal("—", Text(slides[3], "DashboardIssuanceAwards"));
        Assert.Equal("Meetings", Text(slides[4], "SectionTitle"));
        Assert.Equal(expectedTitle, Text(slides[5], "FilingTitle"));
        Assert.Equal("Alice Example, Bob Example", Text(slides[5], "FilingInventors"));
        Assert.Equal("Zoom ref.  APP-001\nLaw firm ref.  REF-1\nFiling date  8/3/2026", Text(slides[5], "FilingReferences"));
        Assert.Equal("Product - Meetings\nTechnology - —", Text(slides[5], "FilingClassification"));
        Assert.Equal("88C2FF", slides[5].Slide!.CommonSlideData!.Background!
            .Descendants<A.RgbColorModelHex>().Single().Val!.Value);
        Assert.Equal("FFFFFF", Shape(slides[5], "UseCaseCard").ShapeProperties!
            .GetFirstChild<A.SolidFill>()!.GetFirstChild<A.RgbColorModelHex>()!.Val!.Value);
        Assert.NotNull(Shape(slides[5], "ZoomFooterLogo"));
        Assert.StartsWith("Attorney Work Product", Text(slides[5], "WorkProduct"));
        Assert.Empty(slides[5].Slide!.Descendants<P.Picture>());
        Assert.NotNull(Shape(slides[5], "FigureCard"));
        Assert.Equal("Patent figure", Text(slides[5], "FigureHeading"));
        var narrative = Shape(slides[5], "UseCase_Text");
        Assert.Equal(494 * 9525L, narrative.ShapeProperties!.Transform2D!.Extents!.Cx!.Value);
    }

    [Fact]
    public void OrdersProductSectionsByQuarterlyFilingsWithNonProductSectionsLast()
    {
        string onePagers = Write("one-pagers.csv", """
            Patent: Patent ID,Law Firm Reference,Title,General Subject Matter,Illustrative Use Case,Filing Date,All Inventors,Filing Date Fiscal Quarter,All Categories,Content Download URL,Designated Product
            P1,R1,Whiteboard filing,Subject,Use,8/3/2026,Alice Example,2027 Q3,,,Whiteboard
            P2,R2,First Meetings filing,Subject,Use,8/3/2026,Alice Example,2027 Q3,,,Meetings
            P3,R3,Second Meetings filing,Subject,Use,8/3/2026,Alice Example,2027 Q3,,,meetings
            P4,R4,No product filing,Subject,Use,8/3/2026,Alice Example,2027 Q3,,,Not in a Product
            P5,R5,New product filing,Subject,Use,8/3/2026,Alice Example,2027 Q3,,,New Product
            P6,R6,Agnostic filing,Subject,Use,8/3/2026,Alice Example,2027 Q3,,,PRODUCT-AGNOSTIC
            P7,R7,Uncategorized filing,Subject,Use,8/3/2026,Alice Example,2027 Q3,,,
            """);
        string filings = Write("filings.csv", """
            Patent: Patent ID,Law Firm Reference,Application Number,Filing Date Fiscal Quarter,All Inventors,Designated Product
            P1,R1,1,2027 Q3,Alice Example,Whiteboard
            P2,R2,2,2027 Q3,Alice Example,Meetings
            P3,R3,3,2027 Q3,Alice Example,meetings
            P4,R4,4,2027 Q3,Alice Example,Not in a Product
            P5,R5,5,2027 Q3,Alice Example,New Product
            P6,R6,6,2027 Q3,Alice Example,PRODUCT-AGNOSTIC
            P7,R7,7,2027 Q3,Alice Example,
            P8,R8,8,2027 Q3,Alice Example,whiteboard
            P9,R9,9,2027 Q3,Alice Example,Whiteboard
            P10,R10,10,2027 Q3,Alice Example,Not in a Product
            P11,R11,11,2027 Q3,Alice Example,Not in a Product
            P12,R12,12,2027 Q3,Alice Example,Not in a Product
            P13,R13,13,2027 Q2,Alice Example,Meetings
            P14,R14,14,2027 Q2,Alice Example,Meetings
            """);
        string issuances = Write("issuances.csv",
            "Patent: Patent ID,Law Firm Reference,Application Number,Patent Number,Issue Date Fiscal Quarter,All Inventors,Designated Product");
        var builder = new OnePagerPresentationBuilder(new OnePagerFileProcessor(new OnePagerFileVerifier()),
            new QuarterlyPatentFilingsSummaryService(filings), new QuarterlyPatentIssuancesSummaryService(issuances), _ => { })
        {
            QuarterlyOnePagersFilePath = onePagers,
            TemplateFilePath = Path.Combine(AppContext.BaseDirectory, "QuarterlyPatentApplications_Template.pptx"),
            OutputFolder = _folder
        };

        builder.BuildPresentation();

        using var document = PresentationDocument.Open(Path.Combine(_folder, "FY2027 Q3 Patent Applications.pptx"), false);
        var part = document.PresentationPart!;
        var slides = part.Presentation!.SlideIdList!.Elements<P.SlideId>()
            .Select(id => (SlidePart)part.GetPartById(id.RelationshipId!)).Skip(4).ToArray();
        Assert.Equal(
            ["Whiteboard", "Meetings", "Not in a Product", "Product Agnostic/New Product", "Uncategorized"],
            slides.Where(slide => slide.Slide!.Descendants<P.NonVisualDrawingProperties>()
                .Any(property => property.Name?.Value == "SectionTitle"))
                .Select(slide => Text(slide, "SectionTitle")), StringComparer.OrdinalIgnoreCase);
        Assert.Equal("Whiteboard filing", Text(slides[1], "FilingTitle"));
        Assert.Equal(["First Meetings filing", "Second Meetings filing"], slides[3..5]
            .Select(slide => Text(slide, "FilingTitle")).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void FitsLongNarrativesInsideTheirCardsWithoutDroppingText()
    {
        string useCase = string.Concat(Enumerable.Repeat("Participants review the shared document from different locations. ", 64)).TrimEnd();
        string subjectMatter = string.Concat(Enumerable.Repeat("The system measures changes in the active document during the session. ", 45)).TrimEnd();
        var detail = new OnePagerDetails(new Dictionary<string, string>
        {
            ["Patent: Patent ID"] = "APP-001",
            ["Law Firm Reference"] = "REF-1",
            ["Title"] = "Example filing",
            ["General Subject Matter"] = subjectMatter,
            ["Illustrative Use Case"] = useCase,
            ["Filing Date"] = "8/3/2026",
            ["All Inventors"] = "Alice Example",
            ["Filing Date Fiscal Quarter"] = "2027 Q3",
            ["Content Download URL"] = "",
            ["Designated Product"] = "Meetings"
        });
        var quarter = new FiscalQuarter(2027, 3);
        string output = Path.Combine(_folder, "long-narratives.pptx");
        QuarterlyPortfolioPresentation.Build(Path.Combine(AppContext.BaseDirectory, "QuarterlyPatentApplications_Template.pptx"),
            output, [detail], new QuarterlyPortfolioData([], [], quarter, null, quarter), quarter, quarter);

        using var document = PresentationDocument.Open(output, false);
        var part = document.PresentationPart!;
        var slide = (SlidePart)part.GetPartById(part.Presentation!.SlideIdList!.Elements<P.SlideId>().Last().RelationshipId!);
        Assert.Equal(useCase, Text(slide, "UseCase_Text"));
        Assert.Equal(subjectMatter, Text(slide, "SubjectMatter_Text"));

        var useCaseCard = Shape(slide, "UseCaseCard").ShapeProperties!.Transform2D!;
        var subjectCard = Shape(slide, "SubjectMatterCard").ShapeProperties!.Transform2D!;
        var figureCard = Shape(slide, "FigureCard").ShapeProperties!.Transform2D!;
        long Bottom(A.Transform2D frame) => frame.Offset!.Y!.Value + frame.Extents!.Cy!.Value;
        Assert.True(useCaseCard.Extents!.Cx!.Value > 522 * 9525L);
        Assert.True(Bottom(useCaseCard) < subjectCard.Offset!.Y!.Value);
        Assert.Equal(Bottom(figureCard), Bottom(subjectCard));
        foreach (string name in new[] { "UseCase_Text", "SubjectMatter_Text" })
        {
            var textShape = Shape(slide, name);
            var textFrame = textShape.ShapeProperties!.Transform2D!;
            var card = name == "UseCase_Text" ? useCaseCard : subjectCard;
            Assert.True(Bottom(textFrame) < Bottom(card));
            Assert.InRange(textShape.TextBody!.Descendants<A.RunProperties>().Single().FontSize!.Value, 100, 600);
        }
    }

    private static P.Shape Shape(SlidePart slide, string name) =>
        slide.Slide!.Descendants<P.Shape>().Single(shape =>
            shape.NonVisualShapeProperties!.NonVisualDrawingProperties!.Name?.Value == name);

    private static string Text(SlidePart slide, string name) => string.Join('\n',
        slide.Slide!.Descendants<P.NonVisualDrawingProperties>().Single(property => property.Name?.Value == name)
            .Parent!.Parent!.Descendants<A.Text>().Select(text => text.Text));

    private string Write(string name, string csv)
    {
        string path = Path.Combine(_folder, name);
        File.WriteAllText(path, csv);
        return path;
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
