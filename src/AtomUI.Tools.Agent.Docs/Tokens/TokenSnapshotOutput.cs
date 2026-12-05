using AtomUI.Tools.Agent.Docs.Publish;

namespace AtomUI.Tools.Agent.Docs.Tokens;

internal sealed record SnapshotResult(string Product, string? Content, SnapshotReceipt Receipt);

internal static class TokenSnapshotOutput
{
    public static void Commit(string work, IReadOnlyList<SnapshotResult> products, Action<string>? beforeChange = null)
    {
        work = PublicationPath.PhysicalDirectory(work);
        Directory.CreateDirectory(work);
        using var gate = new FileStream(Path.Combine(work, ".tokens.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        if (Directory.EnumerateDirectories(work, ".token-stage-*").Any())
            throw new IOException($"Unresolved Token output transaction in '{work}'.");
        var stage = Directory.CreateDirectory(Path.Combine(work, ".token-stage-" + Guid.NewGuid().ToString("N"))).FullName;
        var positions = new List<(string Target, string Backup, string? Incoming)>();
        var changed = new List<(string Target, string Backup, bool Previous, bool Installed)>();
        var created = new List<string>();
        var keep = false;
        var committed = false;
        try
        {
            foreach (var product in products.OrderBy(p => p.Product, StringComparer.Ordinal))
            {
                Add(product.Product, TokenEvidence.SnapshotFile, product.Content);
                Add(product.Product, TokenEvidence.SnapshotReceiptFile, TokenEvidence.Json(product.Receipt));
            }
            File.WriteAllText(Path.Combine(stage, "recovery.json"), TokenEvidence.Json(positions.Select(p =>
                new { p.Target, p.Backup, p.Incoming })), TokenEvidence.Utf8);
            foreach (var (target, backup, incoming) in positions)
            {
                beforeChange?.Invoke(target);
                var hadPrevious = File.Exists(target);
                changed.Add((target, backup, false, false));
                if (hadPrevious)
                {
                    File.Move(target, backup);
                    changed[^1] = (target, backup, true, false);
                }
                if (incoming is not null)
                {
                    EnsureDirectory(Path.GetDirectoryName(target)!);
                    File.Move(incoming, target);
                    changed[^1] = (target, backup, hadPrevious, true);
                }
            }
            committed = true;
        }
        catch (Exception failure)
        {
            try
            {
                foreach (var (target, backup, previous, installed) in changed.AsEnumerable().Reverse())
                {
                    if (installed)
                        File.Delete(target);
                    if (previous)
                        File.Move(backup, target);
                }
            }
            catch (Exception rollback)
            {
                keep = true;
                throw new IOException($"Token output rollback failed. Backup files are in '{stage}'.",
                    new AggregateException(failure, rollback));
            }
            throw;
        }
        finally
        {
            if (!keep)
                Directory.Delete(stage, recursive: true);
            if (!committed && !keep)
                foreach (var directory in created.AsEnumerable().Reverse())
                    if (!Directory.EnumerateFileSystemEntries(directory).Any())
                        Directory.Delete(directory);
        }

        void EnsureDirectory(string path)
        {
            if (Directory.Exists(path))
                return;
            EnsureDirectory(Path.GetDirectoryName(path)!);
            Directory.CreateDirectory(path);
            created.Add(path);
        }

        void Add(string product, string file, string? content)
        {
            PublicationPath.RequireId(product);
            var target = PublicationPath.CheckedPath(work, $"tokens/{product}/{file}");
            if (Directory.Exists(target))
                throw new IOException($"Token output '{target}' is a directory.");
            var name = positions.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var incoming = content is null ? null : Path.Combine(stage, name + ".incoming");
            if (incoming is not null)
                File.WriteAllText(incoming, content!, TokenEvidence.Utf8);
            positions.Add((target, Path.Combine(stage, name + ".backup"), incoming));
        }
    }
}
