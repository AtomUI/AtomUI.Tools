using AtomUI.Tools.Agent.Docs.Commands;
using AtomUI.Tools.Agent.Docs.Tokens;
using AtomUI.Tools.Agent.Docs.Input;
using AtomUI.Tools.Agent.Extraction;
using AtomUI.Tools.Agent.Extraction.Rules;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Docs.Extract;

internal static class ExtractCommand
{
    public const string Usage = "  atomui-agent-docs extract <repository> [--work-dir <path>] [--project <path>]... [--target-framework <tfm>] [--configuration <name>]";

    public static async Task<int> RunAsync(IReadOnlyList<string> args, TextWriter output, TextWriter error,
        CancellationToken cancellationToken = default)
    {
        var options = Parse(args);
        var config = AgentConfigReader.Read(options.Root);
        var source = await SourceIdentity.ReadAsync(options.Root, allowDirty: true, requireCleanCommit: false);
        var projects = options.Projects.Length > 0 ? options.Projects : config.Projects;
        using var loader = await ProjectLoader.CreateAsync(options.Root, options.Framework ?? config.TargetFramework, cancellationToken, options.Configuration);
        using var plugins = new PluginLoader();
        var contributors = await plugins.LoadAsync(config.ExtractionPlugins, loader, cancellationToken);
        var loaded = await loader.LoadAsync(projects, cancellationToken);
        var owners = config.Products.SelectMany(p => p.Assemblies.Select(assembly => (Assembly: assembly, Product: p)))
            .ToDictionary(entry => entry.Assembly, entry => entry.Product, StringComparer.OrdinalIgnoreCase);
        var themeFiles = new Dictionary<string, IReadOnlyList<ThemeSource>>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var manifests = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var stamps = new List<ExtractedAssembly>();
        var errors = 0;
        var warnings = 0;

        foreach (var project in loaded)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var assembly = project.Compilation.AssemblyName ?? "";
            if (config.IgnoredAssemblies.Contains(assembly))
            {
                continue;
            }

            owners.TryGetValue(assembly, out var owner);
            if (owner is not null && !themeFiles.ContainsKey(owner.Id))
            {
                themeFiles.Add(owner.Id, ThemeFileSelection.Read(options.Root, owner, loaded));
            }

            var knowledge = new KnowledgeContext(project.Compilation, new KnowledgeOptions
            {
                PackageId = project.Facts.PackageId,
                Version = project.Facts.Version,
                Dependencies = project.Dependencies,
                Standard = config.Standard,
            }, project.ReferenceDocs, cancellationToken, owner is null ? null : themeFiles[owner.Id]);
            if (owner is null)
            {
                if (knowledge.HasExportDeclarations)
                {
                    throw new InvalidDataException($"Assembly '{assembly}' from '{project.Path}' declares exports but belongs to no product.");
                }

                continue;
            }

            if (!seen.Add(assembly))
            {
                throw new InvalidDataException($"More than one loaded project produces assembly '{assembly}'.");
            }

            if (!File.Exists(project.Facts.Assets))
            {
                throw new FileNotFoundException($"Restore assets for '{project.Path}' are missing.", project.Facts.Assets);
            }

            foreach (var diagnostic in project.Compilation.GetDiagnostics(cancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error))
            {
                await error.WriteLineAsync($"{project.Path}: {diagnostic}");
                errors++;
            }

            foreach (var diagnostic in RuleRunner.Check(knowledge, config.RuleSeverity))
            {
                await error.WriteLineAsync(diagnostic.ToString());
                if (diagnostic.Severity == DiagnosticSeverity.Error)
                {
                    errors++;
                }
                else
                {
                    warnings++;
                }
            }

            if (errors == 0)
            {
                var name = ManifestName(assembly);
                var json = KnowledgeJsonWriter.Write(KnowledgeExtractor.Extract(knowledge, contributors));
                manifests.Add(name, json);
                var facts = project.Facts;
                stamps.Add(new ExtractedAssembly(assembly, Path.GetFullPath(project.Path), facts.Framework,
                    facts.Configuration, facts.RuntimeIdentifier, Path.GetFullPath(facts.TargetPath), Path.GetFullPath(facts.Assets),
                    name, TokenEvidence.Hash(TokenEvidence.Utf8.GetBytes(json)), knowledge.Theme.HasSnapshotDeclaration));
            }
        }

        if (options.Projects.Length == 0 && owners.Keys.Any(assembly => !seen.Contains(assembly)))
        {
            throw new InvalidDataException($"Configured assemblies did not load: {string.Join(", ", owners.Keys.Except(seen, StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal))}.");
        }

        if (errors > 0)
        {
            await error.WriteLineAsync($"Extraction failed with {errors} error(s) and {warnings} warning(s).");
            return 1;
        }

        if (source != await SourceIdentity.ReadAsync(options.Root, allowDirty: true, requireCleanCommit: false))
            throw new InvalidDataException("Source identity changed during extraction.");
        manifests.Add(TokenEvidence.ExtractionFile, TokenEvidence.Json(new ExtractionReceipt(1, config.Repository,
            source.Dirty ? null : source.Head, loader.Sdk.Version, stamps.OrderBy(s => s.Name, StringComparer.Ordinal).ToArray())));
        KnowledgeOutput.Write(options.WorkDirectory, manifests, replaceAll: options.Projects.Length == 0);
        await output.WriteLineAsync($"Extracted {manifests.Count} knowledge manifest(s) with SDK {loader.Sdk.Version} ({warnings} warning(s)).");
        return 0;
    }

    private static string ManifestName(string assembly)
    {
        if (assembly is "" or "." or ".." || assembly.Contains('/') || assembly.Contains('\\')
            || assembly.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new InvalidDataException($"Invalid output assembly name '{assembly}'.");
        }

        return $"{assembly}.knowledge.json";
    }

    internal static ExtractOptions Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0 || args[0].StartsWith('-'))
        {
            throw new ArgumentException("extract requires a repository root.");
        }

        var root = Path.GetFullPath(args[0]);
        string? work = null, framework = null, configuration = null;
        var projects = new List<string>();
        for (var i = 1; i < args.Count; i++)
        {
            var option = args[i];
            if (++i == args.Count || args[i].StartsWith("--"))
            {
                throw new ArgumentException($"Missing value for '{option}'.");
            }

            var value = args[i];
            switch (option)
            {
                case "--work-dir" when work is null:
                    work = Path.GetFullPath(value, root);
                    break;
                case "--project":
                    projects.Add(Path.GetFullPath(value, root));
                    break;
                case "--target-framework" when framework is null:
                    framework = value;
                    break;
                case "--configuration" when configuration is null:
                    configuration = TokenEvidence.BuildDimension(value);
                    break;
                default:
                    throw new ArgumentException($"Unknown or repeated option '{option}'.");
            }
        }

        return new ExtractOptions(root, work ?? Path.Combine(root, ".agent-docs"), projects.ToArray(), framework, configuration ?? "Release");
    }
}

internal sealed record ExtractOptions(string Root, string WorkDirectory, string[] Projects, string? Framework, string Configuration);
