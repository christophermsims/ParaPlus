

namespace ParaPlus.Console.Jobs
{
    public class DownloadImageJob : IJob
    {
        public void ExecuteJob()
        {
            string imageUrl = "https://ipfolio-4320.file.force.com/sfc/dist/version/download/?oid=00D5f0000020O26&ids=068Pd00001GEqI3&d=%2Fa%2FPd000006KCHh%2FmQFz5I_.UU02cx25IPYfZr8NpIiIj0BF7hTHOBWEmyQ&asPdf=false";
            string savePath = @"C:\Source\InventorAwards\Test Outputs\tempimage1.jpg";// Implementation for downloading an image

            HttpClient client = new HttpClient();
                // Get the image stream from the URL
            using Stream webStream = client.GetStreamAsync(imageUrl).Result;
            
            // Create a local file stream and copy the downloaded data into it
            using FileStream fileStream = new FileStream(savePath, FileMode.Create, FileAccess.Write, FileShare.None);
            webStream.CopyTo(fileStream);
        }
    }
}