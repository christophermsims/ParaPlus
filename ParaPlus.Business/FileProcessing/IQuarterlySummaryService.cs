using ParaPlus.Business.Model;

namespace ParaPlus.Business.FileProcessing
{
    public interface IQuarterlySummaryService<T>
    {
        IEnumerable<T> ReadPatentData();
        QuarterlySummaryReport GetQuarterlySummary();
        QuarterlySummaryReport GetQuarterlySummary(string? startQuarter, string? endQuarter);

	}
}
