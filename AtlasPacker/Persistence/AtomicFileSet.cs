using System.IO;
using System.Runtime.ExceptionServices;

namespace AtlasPacker.Persistence;

internal static class AtomicFileSet
{
    public static IReadOnlyList<string> WriteAll(IEnumerable<(string DestinationPath, Action<string> Write)> outputs)
    {
        ArgumentNullException.ThrowIfNull(outputs);
        var entries = outputs.Select(output => new StagedFile(Path.GetFullPath(output.DestinationPath), output.Write)).ToArray();
        if (entries.Any(entry => entry.Write is null))
        {
            throw new ArgumentException("Every output must provide a writer.", nameof(outputs));
        }

        if (entries.Select(entry => entry.DestinationPath).Distinct(StringComparer.OrdinalIgnoreCase).Count() != entries.Length)
        {
            throw new ArgumentException("Output destination paths must be unique.", nameof(outputs));
        }

        try
        {
            foreach (var entry in entries)
            {
                entry.TemporaryPath = CreateSiblingPath(entry.DestinationPath, "stage");
                entry.Write(entry.TemporaryPath);
            }

            foreach (var entry in entries)
            {
                if (!File.Exists(entry.DestinationPath))
                {
                    continue;
                }

                entry.BackupPath = CreateSiblingPath(entry.DestinationPath, "backup");
                File.Move(entry.DestinationPath, entry.BackupPath);
            }

            foreach (var entry in entries)
            {
                File.Move(entry.TemporaryPath, entry.DestinationPath);
                entry.IsPublished = true;
            }
        }
        catch (Exception commitException)
        {
            var rollbackExceptions = new List<Exception>();
            foreach (var entry in entries.Reverse())
            {
                try
                {
                    if (entry.IsPublished && File.Exists(entry.DestinationPath))
                    {
                        File.Delete(entry.DestinationPath);
                    }

                    if (entry.BackupPath is not null && File.Exists(entry.BackupPath))
                    {
                        if (File.Exists(entry.DestinationPath))
                        {
                            File.Delete(entry.DestinationPath);
                        }

                        File.Move(entry.BackupPath, entry.DestinationPath);
                    }
                }
                catch (Exception rollbackException)
                {
                    rollbackExceptions.Add(rollbackException);
                }
            }

            if (rollbackExceptions.Count > 0)
            {
                rollbackExceptions.Insert(0, commitException);
                throw new AggregateException("Output staging failed and one or more previous files could not be restored.", rollbackExceptions);
            }

            ExceptionDispatchInfo.Capture(commitException).Throw();
            throw;
        }
        finally
        {
            foreach (var entry in entries)
            {
                if (entry.TemporaryPath is not null && File.Exists(entry.TemporaryPath))
                {
                    File.Delete(entry.TemporaryPath);
                }
            }
        }

        foreach (var entry in entries)
        {
            if (entry.BackupPath is not null && File.Exists(entry.BackupPath))
            {
                File.Delete(entry.BackupPath);
            }
        }

        return entries.Select(entry => entry.DestinationPath).ToArray();
    }

    private static string CreateSiblingPath(string destinationPath, string label)
    {
        var directory = Path.GetDirectoryName(destinationPath)!;
        var fileName = Path.GetFileNameWithoutExtension(destinationPath);
        var extension = Path.GetExtension(destinationPath);
        return Path.Combine(directory, $".{fileName}.{Guid.NewGuid():N}.{label}{extension}");
    }

    private sealed class StagedFile(string destinationPath, Action<string> write)
    {
        public string DestinationPath { get; } = destinationPath;

        public Action<string> Write { get; } = write;

        public string? TemporaryPath { get; set; }

        public string? BackupPath { get; set; }

        public bool IsPublished { get; set; }
    }
}
