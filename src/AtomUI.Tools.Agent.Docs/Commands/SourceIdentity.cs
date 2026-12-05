using System.Diagnostics;
using AtomUI.Tools.Agent.Docs.Input.Merge;
using AtomUI.Tools.Agent.Docs.Publish;

namespace AtomUI.Tools.Agent.Docs.Commands;

internal sealed record SourceIdentity(string? Head, bool Dirty)
{
    public static Task<SourceIdentity> ReadAsync(MergeOptions options, bool allowDirty, bool requireCleanCommit) =>
        ReadAsync(options.RepositoryRoot, allowDirty, requireCleanCommit, options.SourceCommit);

    public static async Task<SourceIdentity> ReadAsync(string root, bool allowDirty, bool requireCleanCommit, string? expectedCommit = null)
    {
        var top = await GitAsync(root, "rev-parse", "--show-toplevel");
        var exact = top is not null && PublicationPath.PhysicalDirectory(top.Trim()) ==
            PublicationPath.PhysicalDirectory(root);
        var head = exact ? await GitAsync(root, "rev-parse", "--verify", "HEAD") : null;
        if (head is null)
        {
            if (!allowDirty || requireCleanCommit || expectedCommit is not null)
                throw new InvalidDataException($"Cannot verify Git HEAD for '{root}'. Use --allow-dirty only for local rehearsal.");
            return new SourceIdentity(null, true);
        }

        var status = await GitAsync(root, "status", "--porcelain", "-z", "--untracked-files=normal");
        if (status is null)
            throw new InvalidDataException($"Cannot read Git status for '{root}'.");
        var dirty = status.Length != 0;
        if (dirty && !allowDirty)
            throw new InvalidDataException($"Dirty source repository '{root}'. Use --allow-dirty only for local rehearsal.");
        if (expectedCommit is not null && (dirty || !string.Equals(expectedCommit, head.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException($"--source-commit does not match a clean HEAD for '{root}'.");
        return new SourceIdentity(head.Trim(), dirty);
    }

    private static async Task<string?> GitAsync(string root, params string[] arguments)
    {
        var info = new ProcessStartInfo("git")
        {
            WorkingDirectory = PublicationPath.PhysicalDirectory(root),
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
        };
        info.ArgumentList.Add("--no-optional-locks");
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);
        using var process = Process.Start(info) ?? throw new IOException("Unable to start git.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        await stderr;
        return process.ExitCode == 0 ? await stdout : null;
    }
}
