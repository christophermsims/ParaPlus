using ParaPlus.Business.Model;

namespace ParaPlus.Business.Presentations;

internal sealed class QuarterlyPortfolioData
{
    internal sealed record Activity(string Label, int Filings, int Issued)
    {
        public int Total => Filings + Issued;
    }

    internal sealed record Leaders(string[] Names, int Count);

    private sealed record PatentActivity(FiscalQuarter Quarter, string Product, string Inventors);

    public Activity Current { get; }
    public Activity Cumulative { get; }
    public Activity[] Years { get; }
    public Activity[] RecentQuarters { get; }
    public Activity[] Products { get; }
    public IReadOnlyDictionary<string, int> QuarterlyFilingsByProduct { get; }
    public Leaders TopFilers { get; }
    public Leaders TopIssuers { get; }
    public double? FilingsGrowth { get; }

    public QuarterlyPortfolioData(
        IEnumerable<OriginalPatentFiling> filings,
        IEnumerable<OriginalPatentIssuance> issuances,
        FiscalQuarter reportQuarter,
        FiscalQuarter? annualStart,
        FiscalQuarter annualEnd)
    {
        var allFilings = ReadRows(filings, f => f.FilingDateFiscalQuarter, f => f.DesignatedProduct, f => f.AllCategories, f => f.AllInventors);
        var allIssuances = ReadRows(issuances, i => i.IssueDateFiscalQuarter, i => i.DesignatedProduct, i => i.AllCategories, i => i.AllInventors);
        var filingCounts = allFilings.CountBy(row => row.Quarter).ToDictionary();
        var issuanceCounts = allIssuances.CountBy(row => row.Quarter).ToDictionary();

        Activity CountQuarter(FiscalQuarter quarter) => new(QuarterLabel(quarter),
            filingCounts.GetValueOrDefault(quarter), issuanceCounts.GetValueOrDefault(quarter));

        Current = CountQuarter(reportQuarter);
        int lastYearFilings = CountQuarter(new FiscalQuarter(reportQuarter.Year - 1, reportQuarter.Quarter)).Filings;
        FilingsGrowth = lastYearFilings > 0 ? (double)(Current.Filings - lastYearFilings) / lastYearFilings : null;

        RecentQuarters = Enumerable.Range(0, 5).Select(i => CountQuarter(OffsetQuarter(reportQuarter, i - 4))).ToArray();
        Cumulative = new Activity(QuarterLabel(reportQuarter),
            allFilings.Count(row => row.Quarter.CompareTo(reportQuarter) <= 0),
            allIssuances.Count(row => row.Quarter.CompareTo(reportQuarter) <= 0));

        int firstAvailableYear = allFilings.Select(row => row.Quarter.Year)
            .Concat(allIssuances.Select(row => row.Quarter.Year))
            .DefaultIfEmpty(annualEnd.Year)
            .Min();
        int firstYear = annualStart?.Year ?? Math.Min(firstAvailableYear, annualEnd.Year);
        Years = Enumerable.Range(firstYear, annualEnd.Year - firstYear + 1)
            .Select(year =>
            {
                FiscalQuarter cutoff = year == annualEnd.Year ? annualEnd : new FiscalQuarter(year, 4);
                return new Activity($"FY{year % 100:00}",
                    allFilings.Count(row => row.Quarter.CompareTo(cutoff) <= 0),
                    allIssuances.Count(row => row.Quarter.CompareTo(cutoff) <= 0));
            })
            .ToArray();

        var quarterFilings = allFilings.Where(row => row.Quarter == reportQuarter).ToArray();
        var quarterIssuances = allIssuances.Where(row => row.Quarter == reportQuarter).ToArray();
        var productFilings = quarterFilings.CountBy(row => row.Product, StringComparer.OrdinalIgnoreCase).ToDictionary(StringComparer.OrdinalIgnoreCase);
        QuarterlyFilingsByProduct = productFilings;
        var productIssuances = quarterIssuances.CountBy(row => row.Product, StringComparer.OrdinalIgnoreCase).ToDictionary(StringComparer.OrdinalIgnoreCase);
        Products = productFilings.Keys.Union(productIssuances.Keys, StringComparer.OrdinalIgnoreCase)
            .Where(product => product.Length > 0)
            .Select(product => new Activity(product, productFilings.GetValueOrDefault(product), productIssuances.GetValueOrDefault(product)))
            .OrderByDescending(product => product.Total)
            .ThenByDescending(product => product.Filings)
            .ThenBy(product => product.Label, StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .ToArray();
        TopFilers = RankInventors(quarterFilings);
        TopIssuers = RankInventors(quarterIssuances);
    }

    public static string QuarterLabel(FiscalQuarter quarter) => $"Q{quarter.Quarter}FY{quarter.Year % 100:00}";

    public static string[] InventorNames(string inventors) =>
        inventors.Split([',', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    public static string ProductName(string designatedProduct, string categories)
    {
        if (!string.IsNullOrWhiteSpace(designatedProduct))
        {
            return designatedProduct.Trim();
        }

        const string prefix = "Product > ";
        return categories.Split(['\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(category => category.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))?[prefix.Length..].Trim()
            ?? string.Empty;
    }

    private static PatentActivity[] ReadRows<T>(
        IEnumerable<T> rows, Func<T, string> quarter, Func<T, string> product, Func<T, string> categories, Func<T, string> inventors)
    {
        var activity = new List<PatentActivity>();
        foreach (var row in rows)
        {
            if (FiscalQuarter.TryParse(quarter(row), out var fiscalQuarter))
            {
                activity.Add(new PatentActivity(fiscalQuarter, ProductName(product(row), categories(row)), inventors(row)));
            }
        }

        return activity.ToArray();
    }

    private static FiscalQuarter OffsetQuarter(FiscalQuarter quarter, int offset)
    {
        int index = quarter.Year * 4 + quarter.Quarter - 1 + offset;
        return new FiscalQuarter(index / 4, index % 4 + 1);
    }

    private static Leaders RankInventors(IEnumerable<PatentActivity> rows)
    {
        var counts = rows
            .SelectMany(row => InventorNames(row.Inventors).Distinct(StringComparer.OrdinalIgnoreCase))
            .CountBy(inventor => inventor, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        int highest = counts.Select(pair => pair.Value).DefaultIfEmpty().Max();
        string[] names = counts.Where(pair => pair.Value == highest).Select(pair => pair.Key)
            .Order(StringComparer.OrdinalIgnoreCase).ToArray();
        return new Leaders(names, highest);
    }
}
