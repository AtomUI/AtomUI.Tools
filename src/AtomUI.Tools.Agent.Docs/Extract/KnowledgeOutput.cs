namespace AtomUI.Tools.Agent.Docs.Extract;

internal static class KnowledgeOutput
{
    public static void Write(string workDirectory, IReadOnlyDictionary<string, string> manifests, bool replaceAll)
    {
        Directory.CreateDirectory(workDirectory);
        using var lease = new FileStream(Path.Combine(workDirectory, ".extract.lock"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        var destination = Path.Combine(workDirectory, "knowledge");
        // Keep the transaction on the same filesystem as its destination.
        var transaction = Path.Combine(workDirectory, ".extract-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(transaction);
        var incoming = Directory.CreateDirectory(Path.Combine(transaction, "incoming")).FullName;
        var backup = Directory.CreateDirectory(Path.Combine(transaction, "backup")).FullName;
        var moved = new List<string>();
        var installed = new List<string>();
        var preserveBackups = false;

        try
        {
            foreach (var (name, json) in manifests)
            {
                File.WriteAllText(Path.Combine(incoming, name), json);
            }

            Directory.CreateDirectory(destination);
            var previous = Directory.EnumerateFiles(destination)
                .Select(Path.GetFileName).OfType<string>().Where(name => replaceAll && name.EndsWith(".knowledge.json", StringComparison.Ordinal) || manifests.ContainsKey(name))
                .Order(StringComparer.Ordinal).ToArray();
            foreach (var name in previous)
            {
                File.Move(Path.Combine(destination, name), Path.Combine(backup, name));
                moved.Add(name);
            }

            foreach (var name in manifests.Keys.Order(StringComparer.Ordinal))
            {
                File.Move(Path.Combine(incoming, name), Path.Combine(destination, name));
                installed.Add(name);
            }
        }
        catch (Exception writeFailure)
        {
            try
            {
                foreach (var name in installed)
                {
                    File.Delete(Path.Combine(destination, name));
                }

                foreach (var name in moved)
                {
                    File.Move(Path.Combine(backup, name), Path.Combine(destination, name));
                }
            }
            catch (Exception rollbackFailure)
            {
                preserveBackups = true;
                throw new IOException($"Knowledge write and rollback failed. Backups remain at '{backup}'.",
                    new AggregateException(writeFailure, rollbackFailure));
            }

            throw;
        }
        finally
        {
            if (!preserveBackups)
            {
                Directory.Delete(transaction, recursive: true);
            }
        }
    }
}
