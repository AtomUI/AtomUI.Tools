using System.Security.Cryptography;

namespace AtomUI.Tools.Agent.Docs.Publish;

internal static class PublishTransaction
{
    private const string StagePrefix = ".agent-docs-publish-";

    public static void Commit(PublicationSnapshot snapshot, PublicationCandidate candidate, PublishMode mode,
        string? packageOutput = null, Action<string>? beforeChange = null)
    {
        var root = snapshot.Root;
        var lockKey = Convert.ToHexStringLower(SHA256.HashData(LibraryJson.Encode(root)));
        var lockRoot = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "atomui-agent-docs-locks")).FullName;
        using var gate = new FileStream(Path.Combine(lockRoot, lockKey), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        snapshot.VerifySnapshot();
        if (Directory.Exists(root) && Directory.EnumerateDirectories(root, StagePrefix + "*").Any())
            throw new InvalidDataException($"Unresolved publication recovery data in '{root}'.");

        foreach (var version in candidate.Versions)
        {
            var path = PublicationPath.CheckedPath(root, version);
            if (mode == PublishMode.New && (Directory.Exists(path) || File.Exists(path)))
                throw new InvalidDataException($"Version '{version}' already published or target exists.");
        }

        var rootExisted = Directory.Exists(root);
        var created = new List<string>();
        var changes = new List<(string Relative, string Target, string? Stage, string Backup)>();
        var applied = new List<(string Target, string Backup, bool OldMoved, bool Installed)>();
        var stageRoot = Path.Combine(root, StagePrefix + Guid.NewGuid().ToString("N"));
        string? packageStage = null;
        var keepRecovery = false;
        var success = false;
        try
        {
            Directory.CreateDirectory(stageRoot);
            foreach (var (path, bytes) in candidate.Files.OrderBy(x => Order(x.Key)).ThenBy(x => x.Key, StringComparer.Ordinal))
            {
                if (mode == PublishMode.Rerender && path.EndsWith("/bundle.json", StringComparison.Ordinal))
                    continue;
                Stage(path, bytes);
            }
            foreach (var path in candidate.Stale)
                Stage(path, null);
            if (packageOutput is not null)
            {
                if (candidate.Versions.Length != 1)
                    throw new InvalidDataException("--package-output requires one product and one version.");
                packageOutput = PublicationPath.PhysicalDirectory(packageOutput);
                if (PublicationPath.Contains(root, packageOutput) || PublicationPath.Contains(packageOutput, root) ||
                    File.Exists(packageOutput) || Directory.Exists(packageOutput))
                    throw new InvalidDataException($"Package output '{packageOutput}' must be a new directory outside the library.");
                var directory = candidate.Versions[0] + "/";
                EnsureDirectory(Path.GetDirectoryName(packageOutput)!);
                packageStage = packageOutput + ".stage-" + Guid.NewGuid().ToString("N");
                Directory.CreateDirectory(packageStage);
                foreach (var (path, bytes) in candidate.Files.Where(x => x.Key.StartsWith(directory, StringComparison.Ordinal)))
                {
                    var file = PublicationPath.CheckedPath(packageStage, path[directory.Length..]);
                    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                    File.WriteAllBytes(file, bytes);
                }
            }
            var journal = changes.Select(c => new { path = c.Relative, backup = Path.GetFileName(c.Backup), hasNewFile = c.Stage is not null });
            File.WriteAllBytes(Path.Combine(stageRoot, "recovery.json"), LibraryJson.Write(journal));
            snapshot.VerifySnapshot();
            foreach (var change in changes)
            {
                beforeChange?.Invoke(change.Relative);
                EnsureDirectory(Path.GetDirectoryName(change.Target)!);
                var old = File.Exists(change.Target);
                applied.Add((change.Target, change.Backup, false, false));
                if (old)
                {
                    File.Move(change.Target, change.Backup);
                    applied[^1] = (change.Target, change.Backup, true, false);
                }
                if (change.Stage is not null)
                {
                    File.Move(change.Stage, change.Target);
                    applied[^1] = (change.Target, change.Backup, old, true);
                }
            }
            if (packageStage is not null)
                Directory.Move(packageStage, packageOutput!);
            success = true;
        }
        catch (Exception failure)
        {
            try
            {
                foreach (var (target, backup, oldMoved, installed) in applied.AsEnumerable().Reverse())
                {
                    if (installed)
                        File.Delete(target);
                    if (oldMoved)
                        File.Move(backup, target);
                }
            }
            catch (Exception rollback)
            {
                keepRecovery = true;
                throw new IOException($"Publication failed; rollback requires recovery from '{stageRoot}'.",
                    new AggregateException(failure, rollback));
            }
            throw;
        }
        finally
        {
            if (packageStage is not null && Directory.Exists(packageStage))
                Directory.Delete(packageStage, recursive: true);
            if (!keepRecovery && Directory.Exists(stageRoot))
                Directory.Delete(stageRoot, recursive: true);
            if (!success && !keepRecovery)
            {
                foreach (var directory in created.AsEnumerable().Reverse())
                    RemoveIfEmpty(directory);
                if (!rootExisted)
                    RemoveIfEmpty(root);
            }
        }

        void Stage(string relative, byte[]? bytes)
        {
            var target = PublicationPath.CheckedPath(root, relative);
            if (Directory.Exists(target))
                throw new InvalidDataException($"Cannot replace directory at '{relative}'.");
            var tag = changes.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var staged = bytes is null ? null : Path.Combine(stageRoot, $"{tag}.new");
            if (staged is not null)
                File.WriteAllBytes(staged, bytes!);
            changes.Add((relative, target, staged, Path.Combine(stageRoot, $"{tag}.old")));
        }

        void EnsureDirectory(string path)
        {
            if (Directory.Exists(path))
                return;
            if (Path.GetDirectoryName(path) is { } parent)
                EnsureDirectory(parent);
            Directory.CreateDirectory(path);
            created.Add(path);
        }
    }

    private static int Order(string relative) => relative.Count(c => c == '/') switch { 0 => 3, 1 => 2, _ => 1 };

    private static void RemoveIfEmpty(string path)
    {
        if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any())
            Directory.Delete(path);
    }
}
