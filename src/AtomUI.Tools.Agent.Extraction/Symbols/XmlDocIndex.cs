using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Extraction.Symbols;

/// <summary>Indexes resolved reference XML by documentation comment ID.</summary>
internal sealed class XmlDocIndex
{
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
    /// <summary>The <c>&lt;member&gt;</c> element documenting <paramref name="docCommentId"/> (unversioned); first file wins.</summary>
    public XElement? Find(string docCommentId)
    {
        if (_files.Count == 0)
        {
            return null;
        }

        // The extraction and rules share the same lazy index.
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
