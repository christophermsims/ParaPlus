using System.Diagnostics.Contracts;
using System.Linq;

namespace ParaPlus.Business.Model
{
    public class OnePagerDetails
    {
        public string ZOOM_REF {get;set;}
        public string LAWFIRM_REF {get;set;}
        public string Title {get;set;}
        public string GeneralSubjectMatter {get; set;}
        public string IllustrativeUseCase {get;set;}
        public string ContentDownloadUrl {get;set;}
        public string FilingDate {get;set;}
        public string Product {get;set;}
        public string Technology {get;set;}
        public string AllInventors {get;set;}
        public string DesignatedProduct {get;set;}
        public string FilingDateFiscalQuarter {get;set;}

        public OnePagerDetails(Dictionary<string, string> row)
        {
            ZOOM_REF = row["Patent: Patent ID"];
            LAWFIRM_REF = row["Law Firm Reference"];
            Title = row["Title"];
            GeneralSubjectMatter = row["General Subject Matter"];
            IllustrativeUseCase = row["Illustrative Use Case"];
            FilingDate = row["Filing Date"];

            // Parse All Categories for Product and Technology
            if (row.TryGetValue("All Categories", out string allCategories) && !string.IsNullOrWhiteSpace(allCategories))
            {
                // Split the string into individual lines
                var lines = allCategories.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

                // Find the first line starting with "Product > ", extract the value after it
                Product = lines.FirstOrDefault(l => l.StartsWith("Product > "))?.Substring(10).Trim() ?? string.Empty;

                // Find all lines starting with "Technology > ", extract values, and join with commas
                var technologies = lines.Where(l => l.StartsWith("Technology > "))
                                        .Select(l => l.Substring(13).Trim());
                Technology = string.Join(", ", technologies);
            }
            else
            {
                Product = string.Empty;
                Technology = string.Empty;
            }

            AllInventors = row["All Inventors"];
            DesignatedProduct = row.TryGetValue("Designated Product", out string designatedProduct) ? designatedProduct : string.Empty;
            
            if (string.IsNullOrEmpty(Product) && !string.IsNullOrEmpty(DesignatedProduct))
            {
                Product = DesignatedProduct;
            }
            
            FilingDateFiscalQuarter = row["Filing Date Fiscal Quarter"];
            ContentDownloadUrl = row["Content Download URL"];
        }
    }
}
