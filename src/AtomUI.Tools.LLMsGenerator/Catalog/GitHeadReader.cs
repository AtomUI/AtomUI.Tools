using System.Text;

namespace AtomUI.Tools.LLMsGenerator.Catalog;

/// <summary>Reads the HEAD commit of a source repository by parsing .git files; never starts a git process.</summary>
public static class GitHeadReader
{
    private const string RefPrefix = "ref:";

    public static string? TryRead(string sourceRoot)
    {
        try
        {
            var gitDirectory = ResolveGitDirectory(sourceRoot);
            if (gitDirectory is null)
            {
                return null;
            }

            var headPath = Path.Combine(gitDirectory, "HEAD");
            if (!File.Exists(headPath))
            {
                return null;
            }

            var head = File.ReadAllText(headPath).Trim();
            if (!head.StartsWith(RefPrefix, StringComparison.Ordinal))
            {
                return IsSha(head) ? head : null;
            }

            var reference = head[RefPrefix.Length..].Trim();
            if (reference.Length == 0 || reference.Contains("..", StringComparison.Ordinal))
            {
                return null;
            }

            return ReadLooseRef(gitDirectory, reference) ?? ReadPackedRef(gitDirectory, reference);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static string? ResolveGitDirectory(string sourceRoot)
    {
        var dotGit = Path.Combine(sourceRoot, ".git");
        if (Directory.Exists(dotGit))
        {
            return dotGit;
        }

        if (!File.Exists(dotGit))
        {
            return null;
        }

        var line = File.ReadAllLines(dotGit).FirstOrDefault(l => l.StartsWith("gitdir:", StringComparison.Ordinal));
        if (line is null)
        {
            return null;
        }

        var target = line["gitdir:".Length..].Trim();
        if (target.Length == 0)
        {
            return null;
        }

        var resolved = Path.GetFullPath(Path.IsPathRooted(target) ? target : Path.Combine(sourceRoot, target));
        return Directory.Exists(resolved) ? resolved : null;
    }

    private static string? ReadLooseRef(string gitDirectory, string reference)
    {
        var path = Path.Combine(gitDirectory, reference);
        if (!File.Exists(path))
        {
            // Worktree git dirs keep shared refs in the common directory.
            var commonPath = Path.Combine(gitDirectory, "commondir");
            if (!File.Exists(commonPath))
            {
                return null;
            }

            var common = File.ReadAllText(commonPath).Trim();
            path = Path.Combine(Path.GetFullPath(Path.Combine(gitDirectory, common)), reference);
            if (!File.Exists(path))
            {
                return null;
            }
        }

        var sha = File.ReadAllText(path, Encoding.UTF8).Trim();
        return IsSha(sha) ? sha : null;
    }

    private static string? ReadPackedRef(string gitDirectory, string reference)
    {
        var directories = new List<string> { gitDirectory };
        var commonPath = Path.Combine(gitDirectory, "commondir");
        if (File.Exists(commonPath))
        {
            directories.Add(Path.GetFullPath(Path.Combine(gitDirectory, File.ReadAllText(commonPath).Trim())));
        }

        foreach (var directory in directories)
        {
            var packed = Path.Combine(directory, "packed-refs");
            if (!File.Exists(packed))
            {
                continue;
            }

            foreach (var line in File.ReadLines(packed))
            {
                if (line.Length == 0 || line[0] is '#' or '^')
                {
                    continue;
                }

                var parts = line.Split(' ', 2);
                if (parts.Length == 2 && parts[1].Trim() == reference && IsSha(parts[0]))
                {
                    return parts[0];
                }
            }
        }

        return null;
    }

    private static bool IsSha(string value)
    {
        return value.Length == 40 && value.All(char.IsAsciiHexDigit);
    }
}
