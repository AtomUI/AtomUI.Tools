using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace AtomUI.Tools.Agent.Export.I18n;

/// <summary>
/// One translation unit: the documentation comment ID, the English source the translation was made from, and the
/// translated target text.
/// </summary>
public sealed record XliffUnit(string Id, string Source, string Target);

/// <summary>
/// A member translation file in XLIFF 2.1. Units are kept in a dictionary sorted by ordinal ID, so saving the same
/// units always produces the same bytes: UTF-8 without BOM, LF line endings, two-space indentation and a trailing
/// line feed.
/// </summary>
public sealed class XliffDocument
{
    public const string XliffNamespace = "urn:oasis:names:tc:xliff:document:2.0";

    private const string XliffVersion = "2.1";
    private const string SourceLanguage = "en";
    private const string FileId = "members";

    private readonly SortedDictionary<string, XliffUnit> _units = new SortedDictionary<string, XliffUnit>(StringComparer.Ordinal);

    /// <summary>
    /// The target language written to <c>trgLang</c>, for example <c>zh-CN</c>.
    /// </summary>
    public string Culture { get; set; } = "";

    public IReadOnlyDictionary<string, XliffUnit> Units => _units;

    /// <summary>
    /// Adds the unit, or replaces the unit with the same ID (both source and target).
    /// </summary>
    public void SetUnit(XliffUnit unit)
    {
        _units[unit.Id] = unit;
    }

    /// <summary>
    /// Loads a translation file; a file that does not exist yet yields an empty document.
    /// </summary>
    public static XliffDocument Load(string path)
    {
        var document = new XliffDocument();
        if (!File.Exists(path))
        {
            return document;
        }

        XNamespace ns = XliffNamespace;
        var root = XDocument.Load(path, LoadOptions.PreserveWhitespace).Root;
        if (root is null || root.Name != ns + "xliff")
        {
            throw new InvalidDataException($"{path}: the root element is not an XLIFF 2 <xliff> element.");
        }

        document.Culture = (string?)root.Attribute("trgLang") ?? "";
        foreach (var unit in root.Descendants(ns + "unit"))
        {
            var id = (string?)unit.Attribute("id");
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new InvalidDataException($"{path}: a <unit> element has no id.");
            }

            var segment = unit.Element(ns + "segment");
            document.SetUnit(new XliffUnit(
                id,
                segment?.Element(ns + "source")?.Value ?? "",
                segment?.Element(ns + "target")?.Value ?? ""));
        }

        return document;
    }

    public void Save(string path)
    {
        if (string.IsNullOrWhiteSpace(Culture))
        {
            throw new InvalidOperationException("The XLIFF target language (culture) is not set.");
        }

        using var buffer = new MemoryStream();
        using (var writer = XmlWriter.Create(buffer, CreateWriterSettings()))
        {
            writer.WriteStartDocument();
            writer.WriteStartElement("xliff", XliffNamespace);
            writer.WriteAttributeString("version", XliffVersion);
            // Declared explicitly so the default namespace keeps its place between version and srcLang.
            writer.WriteAttributeString("xmlns", XliffNamespace);
            writer.WriteAttributeString("srcLang", SourceLanguage);
            writer.WriteAttributeString("trgLang", Culture);
            writer.WriteStartElement("file", XliffNamespace);
            writer.WriteAttributeString("id", FileId);
            foreach (var unit in _units.Values)
            {
                writer.WriteStartElement("unit", XliffNamespace);
                writer.WriteAttributeString("id", unit.Id);
                writer.WriteStartElement("segment", XliffNamespace);
                writer.WriteElementString("source", XliffNamespace, unit.Source);
                writer.WriteElementString("target", XliffNamespace, unit.Target);
                writer.WriteEndElement();
                writer.WriteEndElement();
            }

            writer.WriteEndElement();
            writer.WriteEndElement();
            writer.WriteEndDocument();
        }

        // XmlWriter does not terminate the last line; the file format requires a trailing line feed.
        File.WriteAllBytes(path, [.. buffer.ToArray(), (byte)'\n']);
    }

    private static XmlWriterSettings CreateWriterSettings() => new XmlWriterSettings
    {
        Indent = true,
        IndentChars = "  ",
        NewLineChars = "\n",
        Encoding = new UTF8Encoding(false),
    };
}
