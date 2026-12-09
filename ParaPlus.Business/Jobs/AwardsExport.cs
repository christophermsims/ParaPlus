using System.Security.Cryptography;
using System.Text;

namespace ParaPlus.Business.Jobs;

internal static class AwardsExport
{
    public static void Write(string outputFolder, params (string FileName, Action<string> Write)[] files)
    {
        if (string.IsNullOrWhiteSpace(outputFolder) || !Directory.Exists(outputFolder))
        {
            throw new DirectoryNotFoundException("Select an existing output folder for the awards export.");
        }

        outputFolder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(outputFolder));
        string stagingFolder = Path.Combine(outputFolder, $".awards-export-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingFolder);
        bool keepBackups = false;

        try
        {
            foreach (var (fileName, write) in files)
            {
                write(Path.Combine(stagingFolder, fileName));
            }

            // Serialize publication and rollback for concurrent runs using the same output folder.
            string lockPath = OperatingSystem.IsWindows() ? outputFolder.ToUpperInvariant() : outputFolder;
            string lockName = "ParaPlus-Awards-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(lockPath)));
            using var exportLock = new Mutex(false, lockName);
            try
            {
                exportLock.WaitOne();
            }
            catch (AbandonedMutexException)
            {
                // The current thread owns the mutex after an abandoned wait.
            }

            var published = new Stack<(string Destination, string? Backup)>();
            try
            {
                foreach (var (fileName, _) in files)
                {
                    string staged = Path.Combine(stagingFolder, fileName);
                    string destination = Path.Combine(outputFolder, fileName);
                    if (File.Exists(destination))
                    {
                        string backup = staged + ".backup";
                        published.Push((destination, backup));
                        File.Replace(staged, destination, backup);
                    }
                    else
                    {
                        File.Move(staged, destination);
                        published.Push((destination, null));
                    }
                }
            }
            catch (Exception publishError)
            {
                var rollbackErrors = new List<Exception>();
                foreach (var (destination, backup) in published)
                {
                    try
                    {
                        if (backup is null)
                        {
                            File.Delete(destination);
                        }
                        else if (File.Exists(backup))
                        {
                            File.Move(backup, destination, overwrite: true);
                        }
                    }
                    catch (Exception rollbackError)
                    {
                        rollbackErrors.Add(rollbackError);
                    }
                }

                if (rollbackErrors.Count > 0)
                {
                    keepBackups = true;
                    rollbackErrors.Insert(0, publishError);
                    throw new AggregateException($"Could not restore all previous awards exports. Recovery files are in '{stagingFolder}'.", rollbackErrors);
                }

                throw;
            }
            finally
            {
                exportLock.ReleaseMutex();
            }
        }
        finally
        {
            if (!keepBackups)
            {
                try
                {
                    Directory.Delete(stagingFolder, recursive: true);
                }
                catch (IOException)
                {
                    // Cleanup must not obscure the export result.
                }
                catch (UnauthorizedAccessException)
                {
                    // Cleanup must not obscure the export result.
                }
            }
        }
    }
}
