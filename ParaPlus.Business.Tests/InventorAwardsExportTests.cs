using ParaPlus.Business.FileProcessing;
using ParaPlus.Business.Helper;
using ParaPlus.Business.Jobs;
using ParaPlus.Business.Model;
using Xunit;

namespace ParaPlus.Business.Tests;

public sealed class InventorAwardsExportTests : IDisposable
{
    private static readonly string[] QuarterlyOutputs =
    [
        OutputFiles.QuarterlyIssuedAwardsOutputFile,
        OutputFiles.QuarterlyChineseAwardIssuedAwardsOutputFile,
        OutputFiles.MasterInventorWardsOutputFile,
        OutputFiles.VendorDomesticOutputFile,
        OutputFiles.VendorInternationalOutputFile
    ];

    private readonly string _folder = Directory.CreateTempSubdirectory("paraplus-awards-").FullName;

    [Fact]
    public void NoChinaBasedInventors_ReplacesPreviousChinaReportWithHeaderOnly()
    {
        var job = CreateQuarterlyJob("Domestic,E1,101,Office (USA)\nChina,E2,102,Office (CHN)\n");
        job.ExecuteJob();
        Assert.Contains("China,Office (CHN)", File.ReadAllText(PathInExport(OutputFiles.QuarterlyChineseAwardIssuedAwardsOutputFile)));

        WriteQuarterlyInput("Domestic,E1,103,Office (USA)\n");
        job.ExecuteJob();

        Assert.Equal(
            ["Inventor Name,Office Location,Office Address,Phone Number,Email Address,Base Needed"],
            File.ReadAllLines(PathInExport(OutputFiles.QuarterlyChineseAwardIssuedAwardsOutputFile)));
        Assert.All(QuarterlyOutputs, fileName => Assert.True(File.Exists(PathInExport(fileName))));
        Assert.Contains("\"103\"", File.ReadAllText(PathInExport(OutputFiles.QuarterlyIssuedAwardsOutputFile)));
    }

    [Fact]
    public void EmptyQuarterlyAndMasterInputs_ProduceAnEmptyExportSet()
    {
        CreateQuarterlyJob("").ExecuteJob();

        Assert.All(QuarterlyOutputs, fileName => Assert.Single(File.ReadAllLines(PathInExport(fileName))));
        Assert.Equal("0 Bases and 0 Cubes needed", File.ReadAllLines(PathInExport(OutputFiles.QuarterlyIssuedAwardsOutputFile))[0]);
        Assert.Equal("Inventors,Employee ID,Plaques", File.ReadAllLines(PathInExport(OutputFiles.MasterInventorWardsOutputFile))[0]);
    }

    [Theory]
    [InlineData("USA")]
    [InlineData("GBR")]
    public void BlankIds_DoNotJoinMasterRecordsQuarterlyRowsOrVendorAddresses(string addressCountry)
    {
        var job = CreateQuarterlyJob(
            """
            Shared Name,E1,101,Office (USA)
            Shared Name,   ,102,Office (USA)
            Other Name,,103,Office (USA)
            """,
            "Unrelated Master,,1,99\nShared Name,E1,1,100\n",
            $"  ,Unrelated,Address,Wrong Street,Office ({addressCountry})\nE1,Known,Address,Correct Street,Office (USA)\n");
        job.ExecuteJob();

        var master = File.ReadAllLines(PathInExport(OutputFiles.MasterInventorWardsOutputFile));
        Assert.Contains("Unrelated Master,,1,\"99\"", master);
        Assert.Contains("Shared Name,E1,1,\"100\",\"101\"", master);
        Assert.Contains("Shared Name,,1,\"102\"", master);
        Assert.Contains("Other Name,,1,\"103\"", master);

        var domestic = File.ReadAllLines(PathInExport(OutputFiles.VendorDomesticOutputFile));
        Assert.Equal(2, domestic.Length);
        Assert.Contains("\"Correct Street\"", domestic[1]);
        Assert.Contains("\"101\"", domestic[1]);
        Assert.Single(File.ReadAllLines(PathInExport(OutputFiles.VendorInternationalOutputFile)));
    }

    [Fact]
    public void RepeatedNameWithoutIds_RequiresIdentificationAndPreservesPreviousOutput()
    {
        var job = CreateQuarterlyJob("First,E1,101,Office (USA)\n");
        job.ExecuteJob();
        var previous = ReadPreviousExports();
        WriteQuarterlyInput("Shared Name,,102,Office (USA)\nSHARED NAME, ,103,Office (USA)\n");

        var failure = Assert.Throws<InvalidDataException>(job.ExecuteJob);

        Assert.Contains("Supply employee IDs", failure.Message);
        AssertExportsUnchanged(previous);
    }

    [Fact]
    public void LateWriteFailure_PreservesAllPreviousExports()
    {
        bool fail = false;
        var job = CreateQuarterlyJob("First,E1,101,Office (USA)\n", report: message =>
        {
            if (fail && message == "Vendor international inventor award file writing complete.")
            {
                throw new IOException("Simulated failure while writing the last export.");
            }
        });
        job.ExecuteJob();
        var previous = ReadPreviousExports();
        WriteQuarterlyInput("Second,E2,102,Office (CHN)\n");
        fail = true;

        Assert.Throws<IOException>(job.ExecuteJob);

        AssertExportsUnchanged(previous);
    }

    [Fact]
    public void LatePublishFailure_RestoresReplacedFilesAndRemovesNewFiles()
    {
        var job = CreateQuarterlyJob("First,E1,101,Office (USA)\n");
        job.ExecuteJob();
        var previous = ReadPreviousExports();
        WriteQuarterlyInput("Second,E2,102,Office (CHN)\n");

        string newFile = OutputFiles.VendorDomesticOutputFile;
        File.Delete(PathInExport(newFile));
        previous.Remove(newFile);
        string blockedFile = OutputFiles.VendorInternationalOutputFile;
        File.Delete(PathInExport(blockedFile));
        previous.Remove(blockedFile);
        Directory.CreateDirectory(PathInExport(blockedFile));

        Assert.ThrowsAny<IOException>(job.ExecuteJob);

        AssertExportsUnchanged(previous);
        Assert.False(File.Exists(PathInExport(newFile)));
        Assert.True(Directory.Exists(PathInExport(blockedFile)));
    }

    [Fact]
    public void ChineseVendorWriteFailure_PreservesPreviousExport()
    {
        string input = Path.Combine(_folder, "chinese.csv");
        const string header = "Inventor Name,Office Location,Office Address,Phone Number,Email Address,Base Needed,Cube 1\n";
        File.WriteAllText(input, header + "First,Office (CHN),First Street,,,Yes,101\n");
        bool fail = false;
        var job = new IssuedChineseInventorAwardsJob(new ChineseInventorFileProcessor(new ChineseInventorFileVerifier()), message =>
        {
            if (fail && message == "Vendor Chinese inventor award file writing complete.")
            {
                throw new IOException("Simulated Chinese vendor export failure.");
            }
        })
        {
            ChineseInventorFile = input,
            OutputFolder = _folder
        };
        job.ExecuteJob();
        byte[] previous = File.ReadAllBytes(PathInExport(OutputFiles.VendorChineseOutputFile));
        File.WriteAllText(input, header + "Second,Office (CHN),Second Street,,,No,102\n");
        fail = true;

        Assert.Throws<IOException>(job.ExecuteJob);

        AssertExportsUnchanged(new Dictionary<string, byte[]> { [OutputFiles.VendorChineseOutputFile] = previous });
    }

    private IssuedInventorAwardsJob CreateQuarterlyJob(string quarterlyRows, string masterRows = "",
        string addressRows = "", Action<string>? report = null)
    {
        string master = Path.Combine(_folder, "master.csv");
        string addresses = Path.Combine(_folder, "addresses.csv");
        File.WriteAllText(master, "Inventors,Employee ID,Plaques,Cube 1\n" + masterRows);
        File.WriteAllText(addresses, "Report title\nEmployee ID,First Name,Last Name,Address,Office Location\n" + addressRows);
        return new IssuedInventorAwardsJob(
            new QuarterlyIssuedAwardsFileProcessor(new QuarterlyIssuedAwardsFileVerifier()),
            new MasterIssuedAwardsFileProcessor(new MasterIssuedAwardsFileVerifier()),
            new InventorAddressFileProcessor(new InventorAddressFileVerifier()),
            report ?? (_ => { }))
        {
            QuarterlyFilePath = WriteQuarterlyInput(quarterlyRows),
            MasterFilePath = master,
            InventorAddressFilePath = addresses,
            OutputFolder = _folder
        };
    }

    private string WriteQuarterlyInput(string rows)
    {
        string path = Path.Combine(_folder, "quarterly.csv");
        File.WriteAllText(path, "Party: Party Name,Party: Contact Unique Employee ID Lookup,Patent Number,Party: Contact Office Location Lookup\n" + rows);
        return path;
    }

    private Dictionary<string, byte[]> ReadPreviousExports() =>
        QuarterlyOutputs.ToDictionary(fileName => fileName, fileName => File.ReadAllBytes(PathInExport(fileName)));

    private void AssertExportsUnchanged(Dictionary<string, byte[]> previous)
    {
        foreach (var (fileName, contents) in previous)
        {
            Assert.Equal(contents, File.ReadAllBytes(PathInExport(fileName)));
        }

        Assert.Empty(Directory.GetDirectories(_folder, ".awards-export-*"));
    }

    private string PathInExport(string fileName) => Path.Combine(_folder, fileName);

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
