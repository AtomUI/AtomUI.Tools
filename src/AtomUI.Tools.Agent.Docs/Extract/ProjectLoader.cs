using System.Text.Json;
using AtomUI.Tools.Agent.Extraction;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.MSBuild;
using Microsoft.CodeAnalysis.Text;

namespace AtomUI.Tools.Agent.Docs.Extract;

internal sealed class ProjectLoader : IDisposable
{
    private readonly MSBuildWorkspace _workspace;
    private readonly Dictionary<string, ProjectFacts> _projectFacts = new(StringComparer.Ordinal);
    private readonly string? _framework;
    private readonly string _configuration;

    private ProjectLoader(DotnetSdk sdk, string? framework, string configuration)
    {
        Sdk = sdk;
        _framework = framework;
        _configuration = configuration;
        var properties = new Dictionary<string, string> { ["Configuration"] = configuration };
        if (framework is not null)
        {
            properties.Add("TargetFramework", framework);
        }

        _workspace = MSBuildWorkspace.Create(properties);
    }

    public DotnetSdk Sdk { get; }

    public static async Task<ProjectLoader> CreateAsync(string root, string? framework, CancellationToken cancellationToken, string configuration = "Release")
    {
        var sdk = await DotnetSdk.DiscoverAsync(root, cancellationToken);
        sdk.Register();
        return new ProjectLoader(sdk, framework, configuration);
    }

    public async Task<IReadOnlyList<LoadedProject>> LoadAsync(IReadOnlyList<string> paths, CancellationToken cancellationToken)
    {
        var projects = new Dictionary<string, Project>(StringComparer.Ordinal);
        foreach (var path in paths.Distinct(StringComparer.Ordinal))
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("The configured project or solution does not exist.", path);
            }

            if (System.IO.Path.GetExtension(path) is ".slnx" or ".sln")
            {
                // Opening a solution replaces the workspace's current solution. Keep the project snapshots from each input.
                var solution = await _workspace.OpenSolutionAsync(path, cancellationToken: cancellationToken);
                AddProjects(projects, solution);
            }
            else
            {
                await EvaluateAsync(path, cancellationToken);
                var project = _workspace.CurrentSolution.Projects.FirstOrDefault(p => p.FilePath == path);
                if (project is null)
                {
                    project = await _workspace.OpenProjectAsync(path, cancellationToken: cancellationToken);
                }

                AddProjects(projects, project.Solution);
            }

            var failures = _workspace.Diagnostics.Where(d => d.Kind == WorkspaceDiagnosticKind.Failure).ToArray();
            if (failures.Length > 0)
            {
                throw new InvalidDataException($"Could not load '{path}':{Environment.NewLine}{string.Join(Environment.NewLine, failures.Select(d => d.Message))}");
            }
        }

        var loaded = new List<LoadedProject>();
        foreach (var project in projects.Values.OrderBy(p => p.FilePath, StringComparer.Ordinal))
        {
            if (project.ParseOptions is not CSharpParseOptions parseOptions || project.FilePath is not { } file)
            {
                continue;
            }

            var facts = await EvaluateAsync(file, cancellationToken);
            var withKnowledge = project.WithParseOptions(parseOptions.WithDocumentationMode(DocumentationMode.Parse)
                .WithPreprocessorSymbols(parseOptions.PreprocessorSymbolNames.Append("ATOMUI_AGENT_KNOWLEDGE").Distinct(StringComparer.Ordinal)));
            var compilation = await withKnowledge.GetCompilationAsync(cancellationToken)
                ?? throw new InvalidDataException($"No compilation was produced for '{file}'.");
            var references = compilation.References.OfType<PortableExecutableReference>().Select(r => r.FilePath)
                .OfType<string>().Select(System.IO.Path.GetFullPath).ToArray();
            var docs = references.Select(path => System.IO.Path.ChangeExtension(path, ".xml"))
                .Where(File.Exists).Distinct(StringComparer.Ordinal).Select(path => (AdditionalText)new ReferenceXml(path)).ToArray();
            var dependencies = await DependenciesAsync(withKnowledge, facts, compilation, references, cancellationToken);
            loaded.Add(new LoadedProject(file, compilation, facts, docs, dependencies));
        }

        var compilationFailures = _workspace.Diagnostics.Where(d => d.Kind == WorkspaceDiagnosticKind.Failure).ToArray();
        if (compilationFailures.Length > 0)
        {
            throw new InvalidDataException($"Could not load a compilation:{Environment.NewLine}{string.Join(Environment.NewLine, compilationFailures.Select(d => d.Message))}");
        }

        return loaded;
    }

    internal async Task<ProjectFacts> EvaluateAsync(string file, CancellationToken cancellationToken)
    {
        if (!_projectFacts.TryGetValue(file, out var facts))
        {
            facts = await Sdk.EvaluateAsync(file, null, cancellationToken, _configuration);
            if (facts.Frameworks.Length > 0)
            {
                if (_framework is null)
                {
                    throw new InvalidDataException($"Multi-target project '{file}' requires a target framework. Available: {facts.Frameworks}.");
                }

                var frameworks = facts.Frameworks.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var target = frameworks.Contains(_framework, StringComparer.OrdinalIgnoreCase)
                    ? _framework
                    : frameworks.Length == 1 ? frameworks[0] : throw new InvalidDataException(
                        $"Project '{file}' cannot use target framework '{_framework}'. Available: {facts.Frameworks}.");
                facts = await Sdk.EvaluateAsync(file, target, cancellationToken, _configuration);
            }

            _projectFacts.Add(file, facts);
        }

        return facts;
    }

    private async Task<IReadOnlyList<DependencyKnowledge>> DependenciesAsync(Project project, ProjectFacts facts,
        Compilation compilation, string[] references, CancellationToken cancellationToken)
    {
        var map = new Dictionary<string, DependencyKnowledge>(StringComparer.OrdinalIgnoreCase);
        if (File.Exists(facts.Assets))
        {
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(facts.Assets, cancellationToken));
            var root = json.RootElement;
            var packageRoots = root.GetProperty("packageFolders").EnumerateObject().Select(folder => folder.Name).ToArray();
            var packages = root.GetProperty("libraries").EnumerateObject().Where(library => library.Value.GetProperty("type").GetString() == "package")
                .ToDictionary(library => library.Value.GetProperty("path").GetString()!, library => library.Name, StringComparer.OrdinalIgnoreCase);
            foreach (var reference in references)
            {
                foreach (var packageRoot in packageRoots)
                {
                    var parts = System.IO.Path.GetRelativePath(packageRoot, reference).Split(System.IO.Path.DirectorySeparatorChar);
                    if (parts.Length < 3 || !packages.TryGetValue($"{parts[0]}/{parts[1]}", out var idAndVersion))
                    {
                        continue;
                    }

                    var slash = idAndVersion.LastIndexOf('/');
                    Add(idAndVersion[..slash], idAndVersion[(slash + 1)..]);
                    break;
                }
            }
        }
        var projectReferences = compilation.References.OfType<CompilationReference>()
            .Select(r => r.Compilation.AssemblyName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var referencedProject in project.Solution.Projects)
        {
            if (referencedProject.FilePath is { } file && projectReferences.Contains(referencedProject.AssemblyName))
            {
                var referencedFacts = await EvaluateAsync(file, cancellationToken);
                Add(referencedFacts.PackageId, referencedFacts.Version);
            }
        }

        return map.Values.OrderBy(d => d.PackageId, StringComparer.Ordinal).ToArray();

        void Add(string package, string version)
        {
            if (package.Length == 0 || version.Length == 0 || package == facts.PackageId
                || string.Equals(package, "AtomUI.Tools.Agent.Annotations", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (map.TryGetValue(package, out var existing) && existing.Version != version)
            {
                throw new InvalidDataException($"'{project.FilePath}' references conflicting versions of '{package}'.");
            }

            map[package] = new DependencyKnowledge { PackageId = package, Version = version };
        }
    }

    private static void AddProjects(Dictionary<string, Project> projects, Solution solution)
    {
        foreach (var project in solution.Projects)
        {
            if (project.FilePath is { } file)
            {
                projects.TryAdd(file, project);
            }
        }
    }

    public void Dispose() => _workspace.Dispose();

    private sealed class ReferenceXml(string path) : AdditionalText
    {
        public override string Path => path;
        public override SourceText GetText(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return SourceText.From(File.ReadAllText(path));
        }
    }
}

internal sealed record LoadedProject(string Path, Compilation Compilation, ProjectFacts Facts,
    IReadOnlyList<AdditionalText> ReferenceDocs, IReadOnlyList<DependencyKnowledge> Dependencies);
