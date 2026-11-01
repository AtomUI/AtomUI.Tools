namespace AtomUI.Tools.Agent.Export.I18n;

/// <summary>
/// Merges pending translation entries into a member translation file.
/// </summary>
public static class XliffSync
{
    /// <summary>
    /// Applies the entries in order. An entry whose ID already has a unit, in the document or earlier in the same
    /// batch, replaces both its source and its target; the later entry wins. Returns the number of entries applied,
    /// that is units added plus units updated.
    /// </summary>
    public static int Apply(XliffDocument document, IEnumerable<PendingEntry> entries)
    {
        var applied = 0;
        foreach (var entry in entries)
        {
            document.SetUnit(new XliffUnit(entry.Id, entry.Source, entry.Target));
            applied++;
        }

        return applied;
    }
}
