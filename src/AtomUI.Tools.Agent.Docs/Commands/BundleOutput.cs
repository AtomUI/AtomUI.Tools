using System.Text;

namespace AtomUI.Tools.Agent.Docs.Commands;

internal static class BundleOutput
{
    public static void Commit(string output, (string Path, string Content)[] artifacts)
    {
        // Serialize writers and stage every artifact beside its destination before replacing valid results.
        RequireDirectory(output, output);
        using var gate = new FileStream(Path.Combine(output, ".bundle.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
        var pending = new List<(string Destination, string Stage, string Backup)>();
        var committed = new List<(string Destination, string Backup)>();
        var keepBackups = false;
        try
        {
            foreach (var (relative, content) in artifacts)
            {
                var destination = Path.Combine(output, relative);
                RequireDirectory(Path.GetDirectoryName(destination)!, output);
                if (new FileInfo(destination).LinkTarget is not null || Directory.Exists(destination))
                    throw new IOException($"Unsafe bundle destination '{destination}'.");
                var suffix = Guid.NewGuid().ToString("N");
                var stage = destination + ".stage-" + suffix;
                var backup = destination + ".backup-" + suffix;
                pending.Add((destination, stage, backup));
                File.WriteAllText(stage, content, new UTF8Encoding(false));
            }

            foreach (var (destination, stage, backup) in pending)
            {
                if (File.Exists(destination))
                    File.Replace(stage, destination, backup);
                else
                    File.Move(stage, destination);
                committed.Add((destination, backup));
            }
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            try
            {
                foreach (var (destination, backup) in committed.AsEnumerable().Reverse())
                {
                    if (File.Exists(backup))
                        File.Move(backup, destination, overwrite: true);
                    else
                        File.Delete(destination);
                }
            }
            catch (Exception rollback) when (rollback is IOException or UnauthorizedAccessException)
            {
                keepBackups = true;
                throw new IOException($"Bundle write and rollback failed at '{output}'. Backups remain beside the affected files.",
                    new AggregateException(failure, rollback));
            }

            throw new IOException($"Unable to write bundles in '{output}': {failure.Message}", failure);
        }
        finally
        {
            foreach (var (_, stage, backup) in pending)
            {
                File.Delete(stage);
                if (!keepBackups)
                    File.Delete(backup);
            }
        }
    }

    private static void RequireDirectory(string path, string root)
    {
        for (var directory = new DirectoryInfo(path); directory is not null; directory = directory.Parent)
        {
            if (directory.LinkTarget is not null)
                throw new IOException($"Bundle output traverses linked path '{directory.FullName}'.");
            if (directory.FullName == root)
                break;
        }
        Directory.CreateDirectory(path);
    }
}
