using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AtomUI.Tools.Agent.Knowledge;

internal sealed class JsonOut
{
    private readonly StringBuilder _sb = new StringBuilder();
    private readonly List<int> _counts = new List<int>();
    private const string NumberPattern = @"\A-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[Ee][+-]?[0-9]+)?\z";
    private readonly bool _indented;
    private bool _afterName;

    public JsonOut(bool indented) => _indented = indented;

    public override string ToString() => _sb.ToString();

    public void Raw(string text) => _sb.Append(text);

    public void BeginObject() => Begin('{');

    public void EndObject() => End('}');

    public void BeginArray() => Begin('[');

    public void EndArray() => End(']');

    public void Name(string name)
    {
        Separate();
        AppendString(name);
        _sb.Append(_indented ? ": " : ":");
        _afterName = true;
    }

    public void Str(string name, string value)
    {
        Name(name);
        Value(value);
    }

    public void OptStr(string name, string? value)
    {
        if (value is not null)
        {
            Str(name, value);
        }
    }

    public void OptBool(string name, bool value)
    {
        if (value)
        {
            Bool(name, value);
        }
    }

    public void Bool(string name, bool value)
    {
        Name(name);
        Scalar(value ? "true" : "false");
    }

    public void Int(string name, int value)
    {
        Name(name);
        Scalar(value.ToString(CultureInfo.InvariantCulture));
    }

    public void Long(string name, long value)
    {
        Name(name);
        Scalar(value.ToString(CultureInfo.InvariantCulture));
    }

    public void Number(string name, string invariantNumber)
    {
        Name(name);
        NumberValue(invariantNumber);
    }

    public void NumberValue(string invariantNumber)
    {
        if (!Regex.IsMatch(invariantNumber, NumberPattern, RegexOptions.CultureInvariant))
        {
            throw new FormatException($"Invalid JSON number '{invariantNumber}'.");
        }

        Separate();
        Scalar(invariantNumber);
    }

    public void Text(string name, LocalizedText? text, string? english = null)
    {
        if ((text is null || text.Count == 0) && english is null)
        {
            return;
        }

        Name(name);
        BeginObject();
        if (text is not null)
        {
            foreach (var entry in text)
            {
                Str(entry.Key, entry.Value);
            }
        }

        if (english is not null && (text is null || !text.TryGet("en", out _)))
        {
            Str("en", english);
        }

        EndObject();
    }

    public void OptStrings(string name, List<string> values)
    {
        if (values.Count > 0)
        {
            Strings(name, values);
        }
    }

    public void OptObjects<T>(string name, List<T> items, Action<JsonOut, T> write)
    {
        if (items.Count > 0)
        {
            Objects(name, items, write);
        }
    }

    public void Strings(string name, List<string> values)
    {
        Name(name);
        BeginArray();
        foreach (var value in values)
        {
            Separate();
            Value(value);
        }

        EndArray();
    }

    public void Objects<T>(string name, List<T> items, Action<JsonOut, T> write)
    {
        Name(name);
        BeginArray();
        foreach (var item in items)
        {
            Separate();
            BeginObject();
            write(this, item);
            EndObject();
        }

        EndArray();
    }

    private void Value(string value)
    {
        _afterName = false;
        AppendString(value);
    }

    private void Scalar(string text)
    {
        _afterName = false;
        _sb.Append(text);
    }

    private void Begin(char open)
    {
        _afterName = false;
        _sb.Append(open);
        _counts.Add(0);
    }

    private void End(char close)
    {
        var count = _counts[_counts.Count - 1];
        _counts.RemoveAt(_counts.Count - 1);
        if (_indented && count > 0)
        {
            _sb.Append('\n');
            _sb.Append(' ', _counts.Count * 2);
        }

        _sb.Append(close);
    }

    // Writes the separator and indentation before a new member or array element.
    private void Separate()
    {
        if (_afterName || _counts.Count == 0)
        {
            return;
        }

        var depth = _counts.Count;
        if (_counts[depth - 1] > 0)
        {
            _sb.Append(',');
        }

        _counts[depth - 1]++;
        if (_indented)
        {
            _sb.Append('\n');
            _sb.Append(' ', depth * 2);
        }
    }

    private void AppendString(string value)
    {
        _sb.Append('"');
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '"': _sb.Append("\\\""); break;
                case '\\': _sb.Append("\\\\"); break;
                case '\n': _sb.Append("\\n"); break;
                case '\r': _sb.Append("\\r"); break;
                case '\t': _sb.Append("\\t"); break;
                case '\b': _sb.Append("\\b"); break;
                case '\f': _sb.Append("\\f"); break;
                default:
                    if (ch < 0x20)
                    {
                        _sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        _sb.Append(ch);
                    }

                    break;
            }
        }

        _sb.Append('"');
    }
}
