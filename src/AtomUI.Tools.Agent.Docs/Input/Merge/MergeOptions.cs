using AtomUI.Tools.Agent.Docs.Tokens;
using System.Text.RegularExpressions;

namespace AtomUI.Tools.Agent.Docs.Input.Merge;

internal sealed record MergeOptions(string RepositoryRoot, string WorkDirectory, string? LibraryRoot,
    string[] Products, string? ProductVersion, string? SourceCommit, string? PlanFile)
{
    public VerifiedSnapshot? VerifiedTokens { get; init; }

    public static MergeOptions Parse(IReadOnlyList<string> args, bool plan)
    {
        if (args.Count == 0 || args[0].StartsWith('-'))
        {
            throw new ArgumentException("A repository root is required.");
        }

        var root = Path.GetFullPath(args[0]);
        var index = 1;
        var library = index < args.Count && !args[index].StartsWith('-') ? Path.GetFullPath(args[index++]) : null;
        if (plan && library is null)
        {
            throw new ArgumentException("plan requires a local library root.");
        }

        string? work = null, version = null, source = null, planFile = null;
        var products = new List<string>();
        while (index < args.Count)
        {
            var option = args[index++];
            if (index == args.Count || string.IsNullOrWhiteSpace(args[index]) || args[index].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Missing value for '{option}'.");
            }

            var value = args[index++];
            switch (option)
            {
                case "--work-dir" when work is null: work = Path.GetFullPath(value, root); break;
                case "--product": products.Add(value); break;
                case "--product-version" when version is null: version = value; break;
                case "--source-commit" when !plan && source is null:
                    if (!Regex.IsMatch(value, @"\A(?:[0-9a-fA-F]{40}|[0-9a-fA-F]{64})\z", RegexOptions.CultureInvariant))
                    {
                        throw new ArgumentException("--source-commit requires a full commit hash.");
                    }

                    source = value.ToLowerInvariant();
                    break;
                case "--plan" when !plan && planFile is null: planFile = Path.GetFullPath(value); break;
                default: throw new ArgumentException($"Unknown or repeated option '{option}'.");
            }
        }

        return new MergeOptions(root, work ?? Path.Combine(root, ".agent-docs"), library, products.ToArray(), version, source, planFile);
    }
}
