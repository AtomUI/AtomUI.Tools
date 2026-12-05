using AtomUI.Tools.Agent.Docs.Input.Merge;

namespace AtomUI.Tools.Agent.Docs.Tokens;

internal sealed record TokenSelection(string? Framework, string? Configuration, string? BuildReceipt, string[]? BuildArguments = null)
{
    public static (MergeOptions Merge, TokenSelection Selection) Parse(string[] args, bool capture = false)
    {
        if (args.Length == 0)
            throw new ArgumentException("tokens requires a repository.");
        string[]? build = null;
        var separator = Array.IndexOf(args, "--");
        if (separator >= 0)
        {
            var command = args[(separator + 1)..];
            args = args[..separator];
            if (!capture || command is not ["dotnet", "build", ..] || args.Length == 0 ||
                command.Any(a => a.TrimStart('-', '/').StartsWith("bl:", StringComparison.OrdinalIgnoreCase) ||
                    a.TrimStart('-', '/').StartsWith("binarylogger", StringComparison.OrdinalIgnoreCase) ||
                    a.TrimStart('-', '/').Equals("bl", StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("Only tokens capture accepts -- dotnet build ... without a binary logger option.");
            build = command[1..];
        }
        var passthrough = new List<string> { args[0] };
        string? framework = null, configuration = null, receipt = null;
        for (var i = 1; i < args.Length; i++)
        {
            var option = args[i];
            if (++i >= args.Length || args[i].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"Missing value for '{option}'.");
            var value = args[i];
            switch (option)
            {
                case "--target-framework" when framework is null: framework = TokenEvidence.BuildDimension(value); break;
                case "--configuration" when configuration is null: configuration = TokenEvidence.BuildDimension(value); break;
                case "--build-receipt" when receipt is null: receipt = Path.GetFullPath(value); break;
                case "--product" or "--work-dir" or "--source-commit":
                    passthrough.Add(option);
                    passthrough.Add(value);
                    break;
                default: throw new ArgumentException($"Unknown or repeated Token option '{option}'.");
            }
        }
        return (MergeOptions.Parse(passthrough, plan: false), new TokenSelection(framework, configuration, receipt, build));
    }

    public void Verify(IEnumerable<ExtractedAssembly> inputs)
    {
        foreach (var assembly in inputs)
        {
            if (Framework is not null && assembly.Framework != Framework)
                throw new InvalidDataException($"Requested Token TFM '{Framework}' differs from extracted '{assembly.Framework}' for '{assembly.Name}'.");
            if (Configuration is not null && assembly.Configuration != Configuration)
                throw new InvalidDataException($"Requested Token configuration '{Configuration}' differs from extracted '{assembly.Configuration}' for '{assembly.Name}'.");
        }
    }
}
