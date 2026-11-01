using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace AtomUI.Tools.Agent.SourceGeneration.Symbols;

/// <summary>
/// XML documentation of referenced assemblies (e.g. Avalonia's <c>Avalonia.Controls.xml</c>), indexed by documentation
/// comment ID. Compilers hand generators metadata references without a documentation provider, so these files are passed
/// as <c>AdditionalFiles</c> whose metadata <c>AtomUIAgentKnowledgeKind</c> is <c>ReferenceDocs</c>. Files are read only
/// through <see cref="AdditionalText.GetText"/> and parsed once, on the first lookup.
/// </summary>
internal sealed class XmlDocIndex
{
    public const string KindMetadataKey = "build_metadata.AdditionalFiles.AtomUIAgentKnowledgeKind";
    public const string ReferenceDocsKind = "ReferenceDocs";

    private readonly IReadOnlyList<AdditionalText> _files;
    private readonly CancellationToken _cancellationToken;
    private object? _loadLock;
    private Dictionary<string, XElement>? _members;
    private bool _loaded;

    public XmlDocIndex(Compilation? compilation, IReadOnlyList<AdditionalText> files, CancellationToken cancellationToken)
    {
        Compilation = compilation;
        _files = files ?? throw new ArgumentNullException(nameof(files));
        _cancellationToken = cancellationToken;
    }

    /// <summary>The compilation used to resolve <c>&lt;inheritdoc cref="..."/&gt;</c> targets to symbols.</summary>
    public Compilation? Compilation { get; }

    /// <summary>The additional files marked as reference documentation, in their original order.</summary>
    public static IReadOnlyList<AdditionalText> SelectReferenceDocs(IEnumerable<AdditionalText> files, AnalyzerConfigOptionsProvider options)
    {
        var result = new List<AdditionalText>();
        foreach (var file in files)
        {
            if (options.GetOptions(file).TryGetValue(KindMetadataKey, out var kind)
                && string.Equals(kind.Trim(), ReferenceDocsKind, StringComparison.OrdinalIgnoreCase))
            {
                result.Add(file);
            }
        }

        return result;
    }

    /// <summary>The <c>&lt;member&gt;</c> element documenting <paramref name="docCommentId"/> (unversioned); first file wins.</summary>
    public XElement? Find(string docCommentId)
    {
        if (_files.Count == 0)
        {
            return null;
        }

        // Analyzers share one index across concurrent symbol actions: load exactly once (a cancelled load is retried).
        var members = LazyInitializer.EnsureInitialized(ref _members, ref _loaded, ref _loadLock, Load)!;
        return members.TryGetValue(docCommentId, out var member) ? member : null;
    }

    private Dictionary<string, XElement> Load()
    {
        var members = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (var file in _files)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var text = file.GetText(_cancellationToken);
            if (text is null)
            {
                continue;
            }

            XDocument document;
            try
            {
                document = XDocument.Parse(text.ToString(), LoadOptions.PreserveWhitespace);
            }
            catch (XmlException)
            {
                continue;
            }

            var container = document.Root?.Element("members");
            if (container is null)
            {
                continue;
            }

            foreach (var member in container.Elements("member"))
            {
                var name = (string?)member.Attribute("name");
                if (!string.IsNullOrEmpty(name) && !members.ContainsKey(name!))
                {
                    members.Add(name!, member);
                }
            }
        }

        return members;
    }
}
