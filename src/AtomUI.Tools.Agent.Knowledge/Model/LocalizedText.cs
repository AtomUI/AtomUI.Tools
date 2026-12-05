using System.Collections;

namespace AtomUI.Tools.Agent.Knowledge;

/// <summary>Text ordered by language insertion, with case-sensitive language lookup.</summary>
public sealed class LocalizedText : IEnumerable<KeyValuePair<string, string>>
{
    private readonly List<KeyValuePair<string, string>> _entries = [];

    public int Count => _entries.Count;

    public static LocalizedText Of(string language, string text)
    {
        var result = new LocalizedText();
        result.Set(language, text);
        return result;
    }

    public void Set(string language, string text)
    {
        var entry = new KeyValuePair<string, string>(language, text);
        for (var index = 0; index < _entries.Count; index++)
        {
            if (string.Equals(_entries[index].Key, language, StringComparison.Ordinal))
            {
                _entries[index] = entry;
                return;
            }
        }

        _entries.Add(entry);
    }

    public bool TryGet(string language, out string text)
    {
        foreach (var entry in _entries)
        {
            if (string.Equals(entry.Key, language, StringComparison.Ordinal))
            {
                text = entry.Value;
                return true;
            }
        }

        text = "";
        return false;
    }

    public IEnumerator<KeyValuePair<string, string>> GetEnumerator() => _entries.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
