using System.Reflection;
using System.Runtime.Loader;
using AtomUI.Tools.Agent.Extraction;
using AtomUI.Tools.Agent.Knowledge;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AtomUI.Tools.Agent.Docs.Extract;

internal sealed class PluginLoader : IDisposable
{
    private readonly List<PluginContext> _contexts = [];

    public async Task<IReadOnlyList<IKnowledgeContributor>> LoadAsync(IEnumerable<string> projects, ProjectLoader loader,
        CancellationToken cancellationToken)
    {
        var contributors = new List<IKnowledgeContributor>();
        foreach (var project in projects)
        {
            try
            {
                var facts = await loader.EvaluateAsync(project, cancellationToken);
                if (!File.Exists(facts.TargetPath))
                {
                    throw new FileNotFoundException("Build the extraction plugin before running extract.", facts.TargetPath);
                }

                var context = new PluginContext(facts.TargetPath);
                _contexts.Add(context);
                var assembly = context.LoadFromAssemblyPath(facts.TargetPath);
                var types = assembly.GetExportedTypes().Where(type => type.IsClass && !type.IsAbstract
                    && typeof(IKnowledgeContributor).IsAssignableFrom(type)).OrderBy(type => type.FullName, StringComparer.Ordinal).ToArray();
                if (types.Length == 0)
                {
                    throw new InvalidDataException("No public IKnowledgeContributor implementation was found.");
                }

                foreach (var type in types)
                {
                    contributors.Add(new ConfiguredPlugin(project, (IKnowledgeContributor)Activator.CreateInstance(type)!));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new InvalidDataException($"Could not load extraction plugin '{project}': {ex.Message}", ex);
            }
        }

        return contributors;
    }

    public void Dispose()
    {
        foreach (var context in _contexts)
        {
            context.Unload();
        }
    }

    private sealed class ConfiguredPlugin(string path, IKnowledgeContributor inner) : IKnowledgeContributor
    {
        public string Id => $"{path} ({inner.Id})";

        public void Contribute(KnowledgeContext context, KnowledgeBuilder knowledge) => inner.Contribute(context, knowledge);
    }

    private sealed class PluginContext(string assemblyPath) : AssemblyLoadContext(isCollectible: true)
    {
        private static readonly Dictionary<string, Assembly> Shared = new[]
        {
            typeof(IKnowledgeContributor).Assembly, typeof(KnowledgeDocument).Assembly,
            typeof(Compilation).Assembly, typeof(CSharpCompilation).Assembly,
        }.ToDictionary(assembly => assembly.GetName().Name!, StringComparer.Ordinal);

        private readonly AssemblyDependencyResolver _resolver = new(assemblyPath);

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            if (assemblyName.Name is { } name && Shared.TryGetValue(name, out var assembly))
            {
                return assembly;
            }

            var path = _resolver.ResolveAssemblyToPath(assemblyName);
            return path is null ? null : LoadFromAssemblyPath(path);
        }
    }
}
