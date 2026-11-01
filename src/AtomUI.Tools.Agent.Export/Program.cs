using System.Xml;
using AtomUI.Tools.Agent.Export.I18n;
using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.Export;

internal static class Program
{
    private const int ExitSuccess = 0;
    private const int ExitFailure = 1;
    private const int ExitFormatError = 2;

    public static int Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            PrintUsage();
            return args.Length == 0 ? ExitFailure : ExitSuccess;
        }

        try
        {
            return ParseOptions(args) switch
            {
                I18nSyncOptions sync => RunSync(sync),
                I18nCheckOptions check => RunCheck(check),
                var options => throw new InvalidOperationException($"Unhandled options '{options.GetType().Name}'.")
            };
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"{exception.GetType().Name}: {exception.Message}");
            return ExitFailure;
        }
    }

    internal static I18nOptions ParseOptions(IReadOnlyList<string> args)
    {
        if (args.Count < 2 || args[0] != "i18n")
        {
            throw new ArgumentException("Expected 'i18n sync' or 'i18n check'.");
        }

        var command = args[1];
        if (command is not ("sync" or "check"))
        {
            throw new ArgumentException($"Unknown i18n command '{command}'.");
        }

        string? pending = null;
        string? xlf = null;
        string? culture = null;
        string? manifest = null;
        for (var index = 2; index < args.Count; index++)
        {
            switch (args[index])
            {
                case "--pending":
                    pending = ReadOptionValue(args, ref index);
                    break;
                case "--xlf":
                    xlf = ReadOptionValue(args, ref index);
                    break;
                case "--culture":
                    culture = ReadOptionValue(args, ref index);
                    break;
                case "--manifest":
                    manifest = ReadOptionValue(args, ref index);
                    break;
                default:
                    throw new ArgumentException($"Unknown option '{args[index]}'.");
            }
        }

        if (command == "sync")
        {
            RejectOption(manifest, "--manifest", command);
            return new I18nSyncOptions(
                Path.GetFullPath(RequireOption(pending, "--pending", command)),
                Path.GetFullPath(RequireOption(xlf, "--xlf", command)),
                RequireOption(culture, "--culture", command));
        }

        RejectOption(pending, "--pending", command);
        RejectOption(culture, "--culture", command);
        return new I18nCheckOptions(
            Path.GetFullPath(RequireOption(xlf, "--xlf", command)),
            Path.GetFullPath(RequireOption(manifest, "--manifest", command)));
    }

    private static string ReadOptionValue(IReadOnlyList<string> args, ref int index)
    {
        if (index + 1 >= args.Count)
        {
            throw new ArgumentException($"Missing value for {args[index]}.");
        }

        index++;
        return args[index];
    }

    private static string RequireOption(string? value, string option, string command)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"{option} is required for i18n {command}.");
        }

        return value;
    }

    private static void RejectOption(string? value, string option, string command)
    {
        if (value is not null)
        {
            throw new ArgumentException($"{option} is not valid for i18n {command}.");
        }
    }

    private static int RunSync(I18nSyncOptions options)
    {
        var isDirectory = Directory.Exists(options.PendingPath);
        var pendingFiles = ResolvePendingFiles(options.PendingPath, isDirectory);
        if (pendingFiles.Count == 0)
        {
            Console.WriteLine($"No pending *.tsv files in {options.PendingPath}; {options.XlfPath} is unchanged.");
            return ExitSuccess;
        }

        // Every input is read before anything is written: a malformed draft or xlf leaves the xlf and all drafts untouched.
        var entries = new List<PendingEntry>();
        XliffDocument document;
        try
        {
            foreach (var file in pendingFiles)
            {
                entries.AddRange(PendingTsvReader.Read(file));
            }

            document = XliffDocument.Load(options.XlfPath);
        }
        catch (Exception exception) when (exception is FormatException or XmlException or InvalidDataException)
        {
            Console.Error.WriteLine($"{exception.GetType().Name}: {exception.Message}");
            return ExitFormatError;
        }

        if (document.Culture.Length > 0 && !string.Equals(document.Culture, options.Culture, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"{options.XlfPath} targets '{document.Culture}', not '{options.Culture}'; nothing was written.");
        }

        document.Culture = options.Culture;
        var applied = XliffSync.Apply(document, entries);
        var xlfDirectory = Path.GetDirectoryName(options.XlfPath);
        if (!string.IsNullOrEmpty(xlfDirectory))
        {
            Directory.CreateDirectory(xlfDirectory);
        }

        document.Save(options.XlfPath);

        // A pending directory is consumed: its drafts are deleted only after the xlf has been written.
        if (isDirectory)
        {
            foreach (var file in pendingFiles)
            {
                File.Delete(file);
            }
        }

        Console.WriteLine(
            $"Synced {applied} entries from {pendingFiles.Count} file(s) into {options.XlfPath} ({document.Units.Count} units).");
        return ExitSuccess;
    }

    private static IReadOnlyList<string> ResolvePendingFiles(string pendingPath, bool isDirectory)
    {
        if (isDirectory)
        {
            return Directory.GetFiles(pendingPath, "*.tsv")
                            .Where(path => string.Equals(Path.GetExtension(path), ".tsv", StringComparison.OrdinalIgnoreCase))
                            .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
                            .ToArray();
        }

        if (File.Exists(pendingPath))
        {
            return [pendingPath];
        }

        throw new FileNotFoundException($"Pending translations were not found: {pendingPath}");
    }

    private static int RunCheck(I18nCheckOptions options)
    {
        var manifest = KnowledgeJsonReader.Read(File.ReadAllText(options.ManifestPath));
        var result = XliffCheck.Run(XliffDocument.Load(options.XlfPath), manifest);
        foreach (var id in result.Stale)
        {
            Console.WriteLine($"stale {id}");
        }

        foreach (var id in result.Missing)
        {
            Console.WriteLine($"missing {id}");
        }

        if (result.Stale.Count > 0 || result.Missing.Count > 0)
        {
            Console.Error.WriteLine(
                $"{manifest.Assembly.Name}: {result.Stale.Count} stale and {result.Missing.Count} missing translation units in {options.XlfPath}.");
            return ExitFailure;
        }

        Console.WriteLine($"{manifest.Assembly.Name}: every translation unit in {options.XlfPath} is current.");
        return ExitSuccess;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Usage:");
        Console.WriteLine("  atomui-agent-knowledge i18n sync  --pending <dir|file.tsv> --xlf <path> --culture <culture>");
        Console.WriteLine("  atomui-agent-knowledge i18n check --xlf <path> --manifest <knowledge.json>");
        Console.WriteLine("Commands:");
        Console.WriteLine("  i18n sync   Merge pending translation drafts (header 'id<TAB>en<TAB>zh') into the XLIFF 2.1 file; a later");
        Console.WriteLine("              entry for the same id replaces source and target. A directory merges every *.tsv in file-name");
        Console.WriteLine("              order and deletes them after the xlf is written. Exit 2 on a malformed draft or xlf: nothing");
        Console.WriteLine("              is written or deleted.");
        Console.WriteLine("  i18n check  Print 'stale <id>' and 'missing <id>' for own members of the manifest whose summary differs");
        Console.WriteLine("              from the unit source or has no unit; exit 1 when any is found.");
        Console.WriteLine("Options:");
        Console.WriteLine("  --pending   A *.tsv draft or a directory of drafts.");
        Console.WriteLine("  --xlf       Member translation file, for example docs/agent/i18n/zh-CN.xlf; created when missing.");
        Console.WriteLine("  --culture   Target language written to trgLang; must match an existing xlf.");
        Console.WriteLine("  --manifest  Knowledge manifest (<Assembly>.knowledge.json) the translations are checked against.");
    }

    internal abstract record I18nOptions;

    internal sealed record I18nSyncOptions(string PendingPath, string XlfPath, string Culture) : I18nOptions;

    internal sealed record I18nCheckOptions(string XlfPath, string ManifestPath) : I18nOptions;
}
