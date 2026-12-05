using System.Xml;
using System.Xml.Linq;
using AtomUI.Tools.Agent.Extraction.Symbols;
using Microsoft.CodeAnalysis;

namespace AtomUI.Tools.Agent.Extraction.Themes;

internal sealed class AxamlThemeReader
{
    private const string XamlLanguage = "http://schemas.microsoft.com/winfx/2006/xaml";
    public static readonly XNamespace Xaml = XamlLanguage;
    private readonly Compilation _compilation;
    private readonly Dictionary<string, List<(IAssemblySymbol Assembly, string Namespace)>> _namespaces = new(StringComparer.Ordinal);
    private readonly IAssemblySymbol[] _assemblies;
    private readonly INamedTypeSymbol? _controlTheme;
    private readonly INamedTypeSymbol? _setter;
    private readonly INamedTypeSymbol? _style;
    private readonly INamedTypeSymbol? _template;
    private readonly INamedTypeSymbol? _styledElement;

    public AxamlThemeReader(KnowledgeContext context)
    {
        _compilation = context.Compilation;
        _assemblies = ThemeContract.Assemblies(_compilation).ToArray();
        _controlTheme = Find("Avalonia.Styling.ControlTheme");
        _setter = Find("Avalonia.Styling.Setter");
        _style = Find("Avalonia.Styling.Style");
        _template = Find("Avalonia.Markup.Xaml.Templates.ControlTemplate");
        _styledElement = Find("Avalonia.StyledElement");
        foreach (var assembly in _assemblies)
        {
            foreach (var attribute in assembly.GetAttributes())
            {
                if (!WellKnownTypes.Is(attribute, context.Types.XmlnsDefinitionAttribute) ||
                    attribute.ConstructorArguments.Length != 2 ||
                    attribute.ConstructorArguments[0].Value is not string uri ||
                    attribute.ConstructorArguments[1].Value is not string ns)
                {
                    continue;
                }

                var mappedName = attribute.NamedArguments.FirstOrDefault(a => a.Key == "AssemblyName").Value.Value as string;
                var mappedAssembly = mappedName is null ? assembly : _assemblies.SingleOrDefault(a => a.Name == mappedName);
                if (mappedAssembly is null)
                {
                    continue;
                }

                if (!_namespaces.TryGetValue(uri, out var entries))
                {
                    entries = [];
                    _namespaces.Add(uri, entries);
                }

                entries.Add((mappedAssembly, ns));
            }
        }
    }

    private INamedTypeSymbol? Find(string name) => _compilation.GetTypeByMetadataName(name);

    public IReadOnlyList<AxamlTheme> Read(IEnumerable<ThemeSource> sources, CancellationToken cancellationToken)
    {
        var themes = new List<AxamlTheme>();
        foreach (var source in sources.OrderBy(s => s.Path, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            XDocument document;
            try
            {
                using var content = new StringReader(source.Text);
                using var reader = XmlReader.Create(content, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
                document = XDocument.Load(reader, LoadOptions.SetLineInfo);
            }
            catch (XmlException ex)
            {
                throw new InvalidDataException($"{source.Path}({ex.LineNumber},{ex.LinePosition}): invalid AXAML: {ex.Message}", ex);
            }

            foreach (var element in document.Descendants().Where(e => Is(e, _controlTheme)))
            {
                if (ResolveTypeValue(element, (string?)element.Attribute("TargetType")) is not { } target)
                {
                    continue;
                }

                var key = (string?)element.Attribute(Xaml + "Key");
                var isDefault = key is null || SymbolEqualityComparer.Default.Equals(ResolveTypeKey(element, key), target);
                var line = (IXmlLineInfo)element;
                themes.Add(new AxamlTheme(target, key ?? target.ToDisplayString(), isDefault, element, $"{source.Path}({line.LineNumber},{line.LinePosition})"));
            }
        }

        return themes;
    }

    public bool IsSetter(XElement node) => Is(node, _setter);
    public bool IsStyle(XElement node) => Is(node, _style);
    public bool IsTemplate(XElement node) => Is(node, _template);

    public INamedTypeSymbol? TemplateNode(XElement node)
    {
        var type = Resolve(node.Name.NamespaceName, node.Name.LocalName);
        return WellKnownTypes.FindBase(type, _styledElement) is not null ? type : null;
    }

    public INamedTypeSymbol? ResolveName(XElement context, string qualified)
    {
        var separator = qualified.IndexOf(':', StringComparison.Ordinal);
        return separator < 0
            ? Resolve(context.GetDefaultNamespace().NamespaceName, qualified)
            : context.GetNamespaceOfPrefix(qualified[..separator]) is { } ns ? Resolve(ns.NamespaceName, qualified[(separator + 1)..]) : null;
    }

    public IEnumerable<INamedTypeSymbol> MarkupTypes(XElement context, string name)
    {
        if (ResolveName(context, name + "Extension") is { } shorthand)
        {
            yield return shorthand;
        }

        if (ResolveName(context, name) is { } exact)
        {
            yield return exact;
        }
    }

    public static bool TryMarkup(string raw, out string name, out string value)
    {
        name = value = "";
        var text = raw.Trim();
        if (text.Length < 3 || text[0] != '{' || text[^1] != '}')
        {
            return false;
        }

        var content = text[1..^1].Trim();
        var separator = content.IndexOfAny([' ', '\t', '\r', '\n']);
        if (separator <= 0)
        {
            return false;
        }

        name = content[..separator];
        value = content[separator..].Trim();
        return value.Length > 0;
    }

    private INamedTypeSymbol? ResolveTypeValue(XElement element, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim();
        return text[0] == '{' ? ResolveTypeKey(element, text) : ResolveName(element, text);
    }

    private INamedTypeSymbol? ResolveTypeKey(XElement element, string key)
    {
        if (!TryMarkup(key, out var name, out var value))
        {
            return null;
        }

        var index = name.IndexOf(':', StringComparison.Ordinal);
        return index > 0 && name[(index + 1)..] == "Type" && element.GetNamespaceOfPrefix(name[..index]) == Xaml
            ? ResolveName(element, value)
            : null;
    }

    private bool Is(XElement node, INamedTypeSymbol? platformType)
        => platformType is not null && node.Name.LocalName == platformType.Name &&
           SymbolEqualityComparer.Default.Equals(Resolve(node.Name.NamespaceName, node.Name.LocalName), platformType);

    private INamedTypeSymbol? Resolve(string uri, string name)
    {
        IEnumerable<(IAssemblySymbol Assembly, string Namespace)> bindings;
        if (uri.StartsWith("using:", StringComparison.Ordinal))
        {
            bindings = _assemblies.Select(assembly => (assembly, uri["using:".Length..]));
        }
        else if (uri.StartsWith("clr-namespace:", StringComparison.Ordinal))
        {
            var spec = uri["clr-namespace:".Length..].Split(';', 2);
            var assemblyName = spec.Length == 2 && spec[1].StartsWith("assembly=", StringComparison.Ordinal)
                ? spec[1]["assembly=".Length..] : _compilation.AssemblyName;
            bindings = _assemblies.Where(assembly => assembly.Name == assemblyName).Select(assembly => (assembly, spec[0]));
        }
        else
        {
            bindings = _namespaces.TryGetValue(uri, out var entries) ? entries : [];
        }

        INamedTypeSymbol? match = null;
        foreach (var binding in bindings)
        {
            var metadataName = binding.Namespace.Length == 0 ? name : $"{binding.Namespace}.{name}";
            if (binding.Assembly.GetTypeByMetadataName(metadataName) is not { } type)
            {
                continue;
            }

            if (match is not null && !SymbolEqualityComparer.Default.Equals(match, type))
            {
                return null;
            }

            match = type;
        }

        return match;
    }
}

internal sealed record AxamlTheme(INamedTypeSymbol Target, string Key, bool IsDefault, XElement Element, string Location);
