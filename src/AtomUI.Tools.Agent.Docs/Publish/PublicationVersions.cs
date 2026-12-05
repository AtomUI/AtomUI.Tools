using AtomUI.Tools.Agent.Knowledge.Versioning;
namespace AtomUI.Tools.Agent.Docs.Publish;

internal static class PublicationVersions
{
    /// <summary>
    /// Highest release version; when there is no release, the highest prerelease; null for an empty set.
    /// </summary>
    public static ProductVersion? SelectLatest(IEnumerable<ProductVersion> versions)
    {
        ProductVersion? bestRelease = null;
        ProductVersion? bestPrerelease = null;
        foreach (var version in versions)
        {
            if (version.IsPrerelease)
            {
                if (bestPrerelease is null || version.CompareTo(bestPrerelease) > 0)
                {
                    bestPrerelease = version;
                }
            }
            else if (bestRelease is null || version.CompareTo(bestRelease) > 0)
            {
                bestRelease = version;
            }
        }

        return bestRelease ?? bestPrerelease;
    }

    /// <summary>
    /// Highest version (prereleases included) of every major.minor series other than the latest one's,
    /// ordered by descending precedence.
    /// </summary>
    public static IReadOnlyList<ProductVersion> SelectHistory(IEnumerable<ProductVersion> versions, ProductVersion latest)
    {
        return versions.Where(version => !string.Equals(version.MajorMinor, latest.MajorMinor, StringComparison.Ordinal))
                       .GroupBy(version => version.MajorMinor, StringComparer.Ordinal)
                       .Select(group => group.Max()!)
                       .OrderDescending()
                       .ToArray();
    }
}
