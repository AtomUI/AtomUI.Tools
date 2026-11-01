namespace AtomUI.Tools.Agent.Export.I18n;

/// <summary>
/// One pending translation row: the documentation comment ID, the English source text and the translated target text.
/// </summary>
public sealed record PendingEntry(string Id, string Source, string Target);

/// <summary>
/// Reads a pending translation draft. The first line must be exactly <c>id&lt;TAB&gt;en&lt;TAB&gt;zh</c>; every following
/// line must have exactly three tab-separated columns and a non-empty ID. A tab or line break inside the text shifts the
/// columns, so any deviation is rejected with the file name and line number instead of being merged.
/// </summary>
public static class PendingTsvReader
{
    private const string Header = "id\ten\tzh";
    private const int ColumnCount = 3;

    public static IReadOnlyList<PendingEntry> Read(string path)
    {
        var fileName = Path.GetFileName(path);
        var lines = File.ReadAllLines(path);
        if (lines.Length == 0 || !string.Equals(lines[0], Header, StringComparison.Ordinal))
        {
            throw new FormatException($"{fileName} line 1: expected the header 'id<TAB>en<TAB>zh'.");
        }

        var entries = new List<PendingEntry>(lines.Length - 1);
        for (var index = 1; index < lines.Length; index++)
        {
            var lineNumber = index + 1;
            var columns = lines[index].Split('\t');
            if (columns.Length != ColumnCount)
            {
                throw new FormatException(
                    $"{fileName} line {lineNumber}: expected {ColumnCount} tab-separated columns (id, en, zh) but found {columns.Length}.");
            }

            if (string.IsNullOrWhiteSpace(columns[0]))
            {
                throw new FormatException($"{fileName} line {lineNumber}: the id column is empty.");
            }

            entries.Add(new PendingEntry(columns[0], columns[1], columns[2]));
        }

        return entries;
    }
}
