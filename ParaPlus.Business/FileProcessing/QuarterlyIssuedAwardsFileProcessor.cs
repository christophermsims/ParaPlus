using Microsoft.VisualBasic.FileIO;
using ParaPlus.Business.FileProcessing;

namespace ParaPlus.Business.Model
{
    public class QuarterlyIssuedAwardsFileProcessor(IFileVerifier verifier) : IFileProcessor<QuarterlyInventor>
    {
        IFileVerifier _fileVerifier = verifier;

        public IEnumerable<QuarterlyInventor> ProcessFile(string fileToProcess)
        {
            List<QuarterlyInventor> quarterlyInventors = [];
            var namesWithoutEmployeeId = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using TextFieldParser parser = new(fileToProcess)
            {
                TextFieldType = FieldType.Delimited,
                Delimiters = [","]
            };

            string[]? headers = parser.ReadFields();

            if (!_fileVerifier.VerifyHeaders(headers!))
            {
                throw new Exception($"Invalid Headers in File: {fileToProcess}");
            }

            while (!parser.EndOfData)
            {
                string[]? fields = parser.ReadFields();

                if (fields != null)
                {
                    Dictionary<string, string> fieldData = [];

                    for(int i = 0; i < fields.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(headers![i]))
                        {
                            fieldData.Add(headers[i], fields[i]);
                        }
                    }

                    string inventorEmpId = fieldData.GetValueOrDefault("Party: Contact Unique Employee ID Lookup", string.Empty);
                    string inventorName = fieldData.GetValueOrDefault("Party: Party Name", string.Empty);

                    if (string.IsNullOrWhiteSpace(inventorEmpId))
                    {
                        if (!namesWithoutEmployeeId.Add(inventorName.Trim()))
                        {
                            throw new InvalidDataException(
                                $"Multiple quarterly awards rows have the name '{inventorName}' and no employee ID. Supply employee IDs to determine which rows belong to the same inventor.");
                        }

                        quarterlyInventors.Add(new QuarterlyInventor(fieldData));
                        continue;
                    }

                    var inventor = quarterlyInventors.FirstOrDefault(i => i.EmployeeId == inventorEmpId);
                    if (inventor is null)
                    {
                        quarterlyInventors.Add(new QuarterlyInventor(fieldData));
                    }
                    else
                    {
                        inventor.AddCube(fieldData);
                    }
                }
            }
            
            return quarterlyInventors;
        }
    }
}
