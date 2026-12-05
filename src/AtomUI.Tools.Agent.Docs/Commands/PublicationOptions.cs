using AtomUI.Tools.Agent.Docs.Input.Merge;
using AtomUI.Tools.Agent.Docs.Publish;
using AtomUI.Tools.Agent.Knowledge.Versioning;

namespace AtomUI.Tools.Agent.Docs.Commands;

internal sealed record PublicationOptions(string Library, MergeOptions[] Sources, bool AllowDirty, bool Sparse, bool Force,
    bool Rerender, bool ReusePrepared, string? Product, ProductVersion? Version, string? PackageOutput)
{
    public static PublicationOptions Parse(string command, string[] args)
    {
        var positional = new List<string>();
        var mergeArguments = new List<string>();
        string? package = null;
        var flags = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith('-'))
            {
                if (mergeArguments.Count > 0)
                    throw new ArgumentException("Unexpected positional argument '" + arg + "'.");
                positional.Add(arg);
                continue;
            }
            if (arg is "--allow-dirty" or "--rerender" or "--force" or "--sparse" or "--reuse-prepared")
            {
                if (!flags.Add(arg))
                    throw new ArgumentException($"Repeated option '{arg}'.");
                continue;
            }
            if (++i == args.Length || args[i].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"Missing value for '{arg}'.");
            if (arg == "--package-output")
            {
                if (package is not null)
                    throw new ArgumentException("Repeated --package-output.");
                package = Path.GetFullPath(args[i]);
            }
            else
            {
                mergeArguments.Add(arg);
                mergeArguments.Add(args[i]);
            }
        }

        var force = flags.Contains("--force");
        var rerender = flags.Contains("--rerender");
        var dirty = flags.Contains("--allow-dirty");
        var reuse = flags.Contains("--reuse-prepared");
        var run = command == "run";
        if (force && (rerender || dirty || run) || rerender && (dirty || run) || command == "verify" && package is not null || reuse && (!force || command != "generate"))
            throw new ArgumentException("Incompatible publication modes or options.");
        if (rerender)
        {
            if (positional.Count != 1 || mergeArguments.Count != 4 ||
                !mergeArguments.Contains("--product") || !mergeArguments.Contains("--product-version"))
                throw new ArgumentException("Re-render requires a library, one --product and --product-version.");
            var product = mergeArguments[mergeArguments.IndexOf("--product") + 1];
            PublicationPath.RequireId(product);
            return new PublicationOptions(Path.GetFullPath(positional[0]), [], false, flags.Contains("--sparse"),
                false, true, false, product, ProductVersion.Parse(mergeArguments[mergeArguments.IndexOf("--product-version") + 1]), package);
        }

        if (positional.Count < 2 || !run && positional.Count != 2)
            throw new ArgumentException(run ? "run requires a library and at least one source repository." :
                "A source repository and an Agent Docs library are required.");
        var library = Path.GetFullPath(positional[run ? 0 : 1]);
        var repositories = run ? positional.Skip(1).ToArray() : [positional[0]];
        if (repositories.Length > 1 && mergeArguments.Any(a => a is "--work-dir" or "--source-commit" or "--plan"))
            throw new ArgumentException("Multiple source repositories require separate source identity and work directories.");
        var sources = repositories.Select(repo => MergeOptions.Parse([repo, library, .. mergeArguments], plan: false)).ToArray();
        if (dirty && sources.Any(s => s.SourceCommit is not null))
            throw new ArgumentException("--allow-dirty cannot be combined with --source-commit.");
        if (sources.Select(s => PublicationPath.PhysicalDirectory(s.RepositoryRoot)).Distinct(StringComparer.OrdinalIgnoreCase).Count() != sources.Length)
            throw new ArgumentException("The same source repository was supplied more than once.");
        return new PublicationOptions(library, sources, dirty, flags.Contains("--sparse") || sources.Any(s => s.PlanFile is not null),
            force, false, reuse, null, null, package);
    }
}
