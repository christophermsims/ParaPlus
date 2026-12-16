using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using ParaPlus.Business.Model;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace ParaPlus.Business.Presentations;

internal static partial class QuarterlyPortfolioPresentation
{
    private const long EmuPerPixel = 9525;
    private static readonly CultureInfo ReportCulture = CultureInfo.GetCultureInfo("en-US");

    public static bool IsPortfolioTemplate(string path)
    {
        using var template = PresentationDocument.Open(path, false);
        var part = template.PresentationPart!;
        var firstSlide = part.Presentation!.SlideIdList?.Elements<P.SlideId>().FirstOrDefault();
        return firstSlide is not null
            && ((SlidePart)part.GetPartById(firstSlide.RelationshipId!)).Slide!.Descendants<P.NonVisualDrawingProperties>()
                .Any(shape => shape.Name?.Value == "ReportTitle");
    }

    public static void Build(string templatePath, string outputPath, IReadOnlyList<OnePagerDetails> details,
        QuarterlyPortfolioData data, FiscalQuarter reportQuarter, FiscalQuarter annualEnd)
    {
        string stagingFile = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outputPath))!, $"{Guid.NewGuid():N}.pptx");
        File.Copy(templatePath, stagingFile);
        try
        {
            using (var document = PresentationDocument.Open(stagingFile, true))
            {
                var presentation = document.PresentationPart!;
                var slideIds = presentation.Presentation!.SlideIdList!;
                var templateIds = slideIds.Elements<P.SlideId>().ToArray();
                var templateSlides = templateIds.Select(id => (SlidePart)presentation.GetPartById(id.RelationshipId!)).ToArray();
                if (templateSlides.Length != 6)
                {
                    throw new InvalidDataException("The portfolio template must contain six slides.");
                }

                var (start, end) = QuarterDates(reportQuarter);
                SetText(templateSlides[0], "ReportTitle", $"{data.Current.Label} Patent Application Filings");
                SetText(templateSlides[0], "ReportDates", $"{start.ToString("MMMM d, yyyy", ReportCulture)} – {end.ToString("MMMM d, yyyy", ReportCulture)}");
                PopulatePortfolio(templateSlides[1], data, annualEnd);
                PopulateExecutiveSummary(templateSlides[2], data, start, end);
                PopulateDashboard(templateSlides[3], data);

                uint nextSlideId = templateIds.Max(id => id.Id!.Value) + 1;
                var applications = details.Select(detail =>
                {
                    string product = string.IsNullOrWhiteSpace(detail.DesignatedProduct)
                        ? detail.Product.Trim() : detail.DesignatedProduct.Trim();
                    return (Detail: detail, Product: product, Section: SectionName(product));
                });

                foreach (var group in applications.GroupBy(item => item.Section, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(group => IsNonProductSection(group.Key))
                    .ThenByDescending(group => data.QuarterlyFilingsByProduct.GetValueOrDefault(group.Key))
                    .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase))
                {
                    var divider = AppendSlide(presentation, slideIds, templateSlides[4], nextSlideId++);
                    SetText(divider, "SectionTitle", group.Key);

                    foreach (var application in group)
                    {
                        var detailSlide = AppendSlide(presentation, slideIds, templateSlides[5], nextSlideId++);
                        PopulateApplication(detailSlide, application.Detail, application.Product);
                    }
                }

                foreach (int index in new[] { 4, 5 })
                {
                    templateIds[index].Remove();
                    presentation.DeletePart(templateSlides[index]);
                }
            }

            File.Move(stagingFile, outputPath, overwrite: true);
        }
        finally
        {
            File.Delete(stagingFile);
        }
    }

    private static void PopulatePortfolio(SlidePart slide, QuarterlyPortfolioData data, FiscalQuarter end)
    {
        string period = QuarterlyPortfolioData.QuarterLabel(end);
        var annualTotal = data.Years[^1];
        var baseline = data.Years[0];
        SetText(slide, "PortfolioHighlight", $"{Number(annualTotal.Filings)} cumulative patent families");
        SetText(slide, "PortfolioPeriod", data.Years.Length > 1 && baseline.Filings > 0
            ? $"{((double)annualTotal.Filings / baseline.Filings).ToString("0.0", ReportCulture)}× vs. {baseline.Label} baseline"
            : $"Through {period}");
        SetText(slide, "PortfolioIssued", Number(annualTotal.Issued));
        SetText(slide, "PortfolioIssuedPeriod", $"Through {period}");

        using var chart = new ScottPlot.Plot();
        var filingsColor = ScottPlot.Color.FromHex("#0B5CFF");
        var issuedColor = ScottPlot.Color.FromHex("#0D193B");
        var bars = new List<ScottPlot.Bar>();
        var ticks = new List<ScottPlot.Tick>();
        int labelInterval = Math.Max(1, (int)Math.Ceiling(data.Years.Length / 9d));
        for (int i = 0; i < data.Years.Length; i++)
        {
            var year = data.Years[i];
            bool label = i % labelInterval == 0 || i == data.Years.Length - 1;
            bars.Add(new ScottPlot.Bar { Position = i * 3, Value = year.Filings, FillColor = filingsColor, Label = label ? Number(year.Filings) : "" });
            bars.Add(new ScottPlot.Bar { Position = i * 3 + 1, Value = year.Issued, FillColor = issuedColor, Label = label ? Number(year.Issued) : "" });
            if (label) ticks.Add(new ScottPlot.Tick(i * 3 + 0.5, year.Label));
        }

        var barChart = chart.Add.Bars(bars);
        barChart.ValueLabelStyle.FontSize = 17;
        chart.Legend.ManualItems.Add(new ScottPlot.LegendItem { LabelText = "Cumulative families", FillColor = filingsColor });
        chart.Legend.ManualItems.Add(new ScottPlot.LegendItem { LabelText = "Cumulative patents issued", FillColor = issuedColor });
        chart.ShowLegend(ScottPlot.Alignment.UpperCenter);
        chart.Axes.Bottom.TickGenerator = new ScottPlot.TickGenerators.NumericManual(ticks.ToArray());
        chart.Axes.SetLimitsY(0, Math.Max(1, Math.Max(annualTotal.Filings, annualTotal.Issued) * 1.23));
        using var png = new MemoryStream(chart.GetImageBytes(980, 610, ScottPlot.ImageFormat.Png));
        SetImage(slide, "PortfolioChart", png);
    }

    private static void PopulateExecutiveSummary(SlidePart slide, QuarterlyPortfolioData data, DateTime start, DateTime end)
    {
        var current = data.Current;
        SetText(slide, "ExecutiveTitle", "Executive Patent Portfolio Summary",
            $"{current.Label} Performance & Long-Term Growth Trajectory ({start.ToString("MMM d", ReportCulture)} – {end.ToString("MMM d, yyyy", ReportCulture)})");
        SetText(slide, "ExecutiveFamilies", Number(data.Cumulative.Filings));
        SetText(slide, "ExecutiveIssued", Number(data.Cumulative.Issued));
        SetText(slide, "FamiliesPeriod", $"Through {current.Label}");
        SetText(slide, "IssuedPeriod", $"Through {current.Label}");
        SetText(slide, "ActivityTitle", $"{current.Label} Total Activity");
        SetText(slide, "ExecutiveActivity", Number(current.Total));
        SetText(slide, "ExecutiveActivityDetail", $"{Number(current.Filings)} Filings • {Number(current.Issued)} Issued");
        SetText(slide, "ExecutiveGrowth", Growth(data.FilingsGrowth));
        SetText(slide, "ExecutiveGrowthDetail", $"vs. {current.Label[..4]}{(int.Parse(current.Label[4..], ReportCulture) + 99) % 100:00}");
        SetText(slide, "ExecutiveProductsTitle", $"Top Product Drivers ({current.Label})");

        int biggest = data.Products.FirstOrDefault()?.Total ?? 1;
        for (int i = 1; i <= 3; i++)
        {
            var product = data.Products.ElementAtOrDefault(i - 1);
            string slot = $"Product{i}";
            SetText(slide, slot, product?.Label ?? "");
            SetText(slide, $"{slot}Detail", product is null ? "" :
                $"{Number(product.Filings)} Filings • {Number(product.Issued)} Issued ({Number(product.Total)} Total)");
            double filingsWidth = 250d * (product?.Filings ?? 0) / biggest;
            double issuedWidth = 250d * (product?.Issued ?? 0) / biggest;
            SetBar(slide, $"{slot}FilingsBar", 136, null, filingsWidth, null);
            SetBar(slide, $"{slot}IssuedBar", 136 + filingsWidth, null, issuedWidth, null);
        }

        var leader = data.Products.FirstOrDefault();
        SetText(slide, "ProductHighlight", leader is null ? "Product data unavailable" :
            $"{leader.Label} accounts for {((double)leader.Total / current.Total).ToString("0%", ReportCulture)} of {current.Label} activity");
        SetText(slide, "ExecutiveTopFilers", $"Top Filings: {LeaderSummary(data.TopFilers)}");
        SetText(slide, "ExecutiveTopIssuers", $"Top Issuance: {LeaderSummary(data.TopIssuers)}");
    }

    private static void PopulateDashboard(SlidePart slide, QuarterlyPortfolioData data)
    {
        var current = data.Current;
        int peak = data.RecentQuarters.Max(quarter => Math.Max(quarter.Filings, quarter.Issued));
        int step = Math.Max(1, (int)Math.Ceiling(peak / 15d) * 5);
        double scale = 150d / (step * 3);
        const int baseline = 210;
        for (int i = 0; i <= 3; i++)
        {
            SetText(slide, $"TrendTick{i}", Number(i * step));
            Transform(slide, $"TrendTick{i}").Offset!.Y = Emu(baseline - 50 * i - 7);
            if (i > 0)
            {
                Transform(slide, $"TrendGrid{i}").Offset!.Y = Emu(baseline - 50 * i);
            }
        }

        for (int i = 1; i <= 5; i++)
        {
            var quarter = data.RecentQuarters[i - 1];
            SetTrendBar(slide, $"Trend{i}Filings", quarter.Filings, baseline, scale);
            SetTrendBar(slide, $"Trend{i}Issued", quarter.Issued, baseline, scale);
            SetText(slide, $"Trend{i}Quarter", quarter.Label);
        }

        SetText(slide, "TrendHighlight", $"{current.Label}: {Number(current.Filings)} filings and {Number(current.Issued)} issued patents");
        SetText(slide, "DashboardActivity", $"{Number(current.Total)} Total Filings & Issuances in {current.Label}");
        SetText(slide, "DashboardGrowth", data.FilingsGrowth.HasValue
            ? $"{Growth(data.FilingsGrowth)} year-over-year filings growth"
            : "Prior-year filings comparison unavailable");
        for (int i = 1; i <= 3; i++)
        {
            var product = data.Products.ElementAtOrDefault(i - 1);
            SetText(slide, $"DashboardProduct{i}", product?.Label ?? "");
            SetText(slide, $"DashboardProduct{i}Filings", product is null ? "" : Number(product.Filings));
            SetText(slide, $"DashboardProduct{i}Issued", product is null ? "" : Number(product.Issued));
        }

        SetText(slide, "DashboardTopFilers", data.TopFilers.Names);
        SetText(slide, "DashboardTopFilingCount", data.TopFilers.Count == 0 ? "—" : $"{Number(data.TopFilers.Count)} Patent Applications");
        SetText(slide, "DashboardTopIssuers", data.TopIssuers.Names);
        SetText(slide, "DashboardTopIssuanceCount", data.TopIssuers.Count == 0 ? "—" : $"{Number(data.TopIssuers.Count)} Issued Patents");
    }

    private static void PopulateApplication(SlidePart slide, OnePagerDetails detail, string product)
    {
        if (NamedShape(slide, "FilingTitle") is not null)
        {
            PopulateFilingCards(slide, detail, product);
        }
        else
        {
            PopulateLegacyFiling(slide, detail, product);
        }

        if (!string.IsNullOrWhiteSpace(detail.ContentDownloadUrl))
        {
            var image = OnePagerImage.Download(detail.ContentDownloadUrl, detail.LAWFIRM_REF);
            using var figure = new MemoryStream(image.Png, writable: false);
            SetImage(slide, "Image", figure, (double)image.Width / image.Height);
        }
    }

    private static void PopulateLegacyFiling(SlidePart slide, OnePagerDetails detail, string product)
    {
        string inventors = string.Join("; ", QuarterlyPortfolioData.InventorNames(detail.AllInventors));
        SetText(slide, "Inventors", $"Title: {detail.Title}", $"Inventors: {inventors}");
        SetText(slide, "References", $"Zoom Ref.: {detail.ZOOM_REF}", $"Law Firm Ref.: {detail.LAWFIRM_REF}", $"Filing Date: {detail.FilingDate}");
        SetText(slide, "Products", $"Product: {product}", $"Technology: {detail.Technology}");
        SetText(slide, "UseCase_Text", Lines(detail.IllustrativeUseCase));
        SetText(slide, "SubjectMatter_Text", Lines(detail.GeneralSubjectMatter));
    }

    private static SlidePart AppendSlide(PresentationPart presentation, P.SlideIdList slideIds, SlidePart source, uint id)
    {
        var slide = presentation.AddNewPart<SlidePart>();
        slide.Slide = (P.Slide)source.Slide!.CloneNode(true);
        foreach (var related in source.Parts)
        {
            slide.AddPart(related.OpenXmlPart, related.RelationshipId);
        }

        slideIds.Append(new P.SlideId { Id = id, RelationshipId = presentation.GetIdOfPart(slide) });
        return slide;
    }

    private static void SetText(SlidePart slide, string name, params string[] lines)
    {
        var body = Shape<P.Shape>(slide, name).TextBody!;
        var prototypes = body.Elements<A.Paragraph>().ToArray();
        body.RemoveAllChildren<A.Paragraph>();
        for (int index = 0; index < Math.Max(lines.Length, 1); index++)
        {
            var paragraph = (A.Paragraph)prototypes[Math.Min(index, prototypes.Length - 1)].CloneNode(true);
            var run = paragraph.GetFirstChild<A.Run>();
            var formatted = new A.Run();
            if (run?.RunProperties is { } properties)
            {
                formatted.Append(properties.CloneNode(true));
            }
            string line = lines.ElementAtOrDefault(index) ?? "";
            formatted.Append(new A.Text(line));
            paragraph.RemoveAllChildren<A.Run>();
            paragraph.RemoveAllChildren<A.Break>();
            paragraph.InsertBefore(formatted, paragraph.GetFirstChild<A.EndParagraphRunProperties>());
            body.Append(paragraph);
        }
    }

    private static void SetImage(SlidePart slide, string name, Stream png, double? aspectRatio = null)
    {
        var picture = Shape<P.Picture>(slide, name);
        var image = slide.AddImagePart(ImagePartType.Png);
        image.FeedData(png);
        picture.BlipFill!.Blip!.Embed = slide.GetIdOfPart(image);
        picture.BlipFill.SourceRectangle?.Remove();
        if (aspectRatio is double ratio)
        {
            var transform = picture.ShapeProperties!.Transform2D!;
            long width = transform.Extents!.Cx!.Value;
            long height = transform.Extents.Cy!.Value;
            long fittedWidth = Math.Min(width, (long)(height * ratio));
            long fittedHeight = Math.Min(height, (long)(width / ratio));
            transform.Offset!.X = transform.Offset.X!.Value + (width - fittedWidth) / 2;
            transform.Offset.Y = transform.Offset.Y!.Value + (height - fittedHeight) / 2;
            transform.Extents.Cx = fittedWidth;
            transform.Extents.Cy = fittedHeight;
        }
    }

    private static void SetTrendBar(SlidePart slide, string slot, int count, int baseline, double scale)
    {
        double height = count * scale;
        SetBar(slide, $"{slot}Bar", null, baseline - height, null, height);
        Transform(slide, slot).Offset!.Y = Emu(baseline - height - 16);
        SetText(slide, slot, Number(count));
    }

    private static void SetBar(SlidePart slide, string name, double? x, double? y, double? width, double? height)
    {
        var transform = Transform(slide, name);
        if (x is double left) transform.Offset!.X = Emu(left);
        if (y is double top) transform.Offset!.Y = Emu(top);
        if (width is double w) transform.Extents!.Cx = Math.Max(1, Emu(w));
        if (height is double h) transform.Extents!.Cy = Math.Max(1, Emu(h));
    }

    private static A.Transform2D Transform(SlidePart slide, string name) =>
        Shape<OpenXmlCompositeElement>(slide, name).GetFirstChild<P.ShapeProperties>()!.Transform2D!;

    private static T Shape<T>(SlidePart slide, string name) where T : OpenXmlElement =>
        (T)(NamedShape(slide, name) ?? throw new InvalidDataException($"The portfolio template is missing the '{name}' shape."));

    private static OpenXmlElement? NamedShape(SlidePart slide, string name) =>
        slide.Slide!.Descendants<P.NonVisualDrawingProperties>().SingleOrDefault(property => property.Name?.Value == name)?.Parent?.Parent;

    private static (DateTime Start, DateTime End) QuarterDates(FiscalQuarter quarter)
    {
        DateTime start = new DateTime(quarter.Year - 1, 2, 1).AddMonths((quarter.Quarter - 1) * 3);
        return (start, start.AddMonths(3).AddDays(-1));
    }

    private static string SectionName(string product) => product.ToUpperInvariant() switch
    {
        "PRODUCT AGNOSTIC" or "PRODUCT-AGNOSTIC" or "NEW PRODUCT" or "PRODUCT AGNOSTIC/NEW PRODUCT" => "Product Agnostic/New Product",
        "" => "Uncategorized",
        _ => product
    };

    private static bool IsNonProductSection(string section) => section.ToUpperInvariant() is
        "PRODUCT AGNOSTIC/NEW PRODUCT" or "NOT IN A PRODUCT" or "NO PRODUCT" or "UNCATEGORIZED";

    private static string LeaderSummary(QuarterlyPortfolioData.Leaders leaders) => leaders.Names.Length switch
    {
        0 => "—",
        1 => $"{leaders.Names[0]} ({Number(leaders.Count)})",
        _ => $"{leaders.Names.Length} tied ({Number(leaders.Count)} each)"
    };

    private static string Number(int value) => value.ToString("N0", ReportCulture);
    private static string Growth(double? value) => value?.ToString("+0%;-0%;0%", ReportCulture) ?? "—";
    private static long Emu(double pixels) => (long)Math.Round(pixels * EmuPerPixel);
    private static string[] Lines(string text) => text.ReplaceLineEndings("\n").Split('\n');
}
