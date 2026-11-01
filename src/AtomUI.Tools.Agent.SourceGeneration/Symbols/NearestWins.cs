namespace AtomUI.Tools.Agent.SourceGeneration.Symbols;

/// <summary>
/// The nearest-wins rule of a <see cref="TypeChain"/> member walk, shared by the member contributors and the documentation
/// analyzer. Types are admitted nearest first; a member is admitted unless a nearer type already claimed its key (the
/// per-contributor dedupe key: a name, or an ID for methods). Excluded members (in the contributors, those whose logical name
/// is in <see cref="ExportDeclarations.ExcludedMemberNames"/>, matched via <see cref="ExportMemberNames"/>) are never admitted
/// but still claim their key, so an excluded member hides the same-named member of every farther type.
/// </summary>
internal sealed class NearestWins
{
    private readonly HashSet<string> _claimed = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>
    /// Admits one declaring type's members, which must already be in output order: those whose key no nearer type claimed
    /// (within the type the first of equal keys wins). Afterwards the keys of every admitted and every excluded member are claimed.
    /// </summary>
    public List<T> Admit<T>(IEnumerable<T> declared, Func<T, string> key, IEnumerable<string> ignoredKeys)
    {
        var admitted = new List<T>();
        var own = new HashSet<string>(StringComparer.Ordinal);
        foreach (var member in declared)
        {
            var memberKey = key(member);
            if (!_claimed.Contains(memberKey) && own.Add(memberKey))
            {
                admitted.Add(member);
            }
        }

        _claimed.UnionWith(own);
        _claimed.UnionWith(ignoredKeys);
        return admitted;
    }
}
