using DocumentFormat.OpenXml.Packaging;
using ParaPlus.Business.FileProcessing;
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
        Assert.Empty(slides[5].Slide!.Descendants<P.Picture>());
        var narrative = slides[5].Slide!.Descendants<P.Shape>().Single(shape =>
            shape.NonVisualShapeProperties!.NonVisualDrawingProperties!.Name?.Value == "UseCase_Text");
        Assert.Equal(852 * 9525L, narrative.ShapeProperties!.Transform2D!.Extents!.Cx!.Value);
    }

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
