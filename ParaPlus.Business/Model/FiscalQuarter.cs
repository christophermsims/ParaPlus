namespace ParaPlus.Business.Model
{
    public readonly record struct FiscalQuarter(int Year, int Quarter) : IComparable<FiscalQuarter>
    {
        public int CompareTo(FiscalQuarter other) => Year != other.Year ? Year.CompareTo(other.Year) : Quarter.CompareTo(other.Quarter);

        public override string ToString() => $"{Year} Q{Quarter}";

        public static bool TryParse(string? quarterString, out FiscalQuarter quarter)
        {
            quarter = default;

            if (string.IsNullOrWhiteSpace(quarterString))
            {
                return false;
            }

            var parts = quarterString.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2)
            {
                return false;
            }

            string yearText = parts[0].StartsWith("FY", StringComparison.OrdinalIgnoreCase) ? parts[0][2..] : parts[0];
            if (!int.TryParse(yearText, out var year) || year < 2 || year > 9998)
            {
                return false;
            }

            if (!parts[1].StartsWith("Q", StringComparison.OrdinalIgnoreCase) || !int.TryParse(parts[1][1..], out var quarterNumber))
            {
                return false;
            }

            if (quarterNumber < 1 || quarterNumber > 4)
            {
                return false;
            }

            quarter = new FiscalQuarter(year, quarterNumber);
            return true;
        }
    }
}
