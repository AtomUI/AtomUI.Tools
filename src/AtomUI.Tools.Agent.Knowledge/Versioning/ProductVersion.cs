using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace AtomUI.Tools.Agent.Knowledge.Versioning;

/// <summary>
/// SemVer 2.0 product version. Rejects a "v" prefix and build metadata; the original text is preserved.
/// </summary>
public sealed partial class ProductVersion : IComparable<ProductVersion>, IEquatable<ProductVersion>
{
    private const string NumericIdentifier = "(?:0|[1-9][0-9]*)";
    private const string PrereleaseIdentifier = "(?:0|[1-9][0-9]*|[0-9]*[a-zA-Z-][0-9a-zA-Z-]*)";

    private readonly string _text;

    private ProductVersion(string text, int major, int minor, int patch, IReadOnlyList<string> prerelease)
    {
        _text = text;
        Major = major;
        Minor = minor;
        Patch = patch;
        Prerelease = prerelease;
    }

    public int Major { get; }

    public int Minor { get; }

    public int Patch { get; }

    public IReadOnlyList<string> Prerelease { get; }

    public bool IsPrerelease => Prerelease.Count > 0;

    public string MajorMinor => $"{Major}.{Minor}";

    public static ProductVersion Parse(string text)
    {
        if (!TryParse(text, out var version))
        {
            throw new FormatException($"'{text}' is not a valid product version.");
        }

        return version;
    }

    public static bool TryParse(string? text, [NotNullWhen(true)] out ProductVersion? version)
    {
        version = null;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var match = VersionRegex().Match(text);
        if (!match.Success ||
            !int.TryParse(match.Groups["major"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var major) ||
            !int.TryParse(match.Groups["minor"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var minor) ||
            !int.TryParse(match.Groups["patch"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var patch))
        {
            return false;
        }

        var prerelease = match.Groups["pre"].Success
            ? match.Groups["pre"].Value.Split('.')
            : [];
        version = new ProductVersion(text, major, minor, patch, prerelease);
        return true;
    }

    public int CompareTo(ProductVersion? other)
    {
        if (other is null)
        {
            return 1;
        }

        var result = Major.CompareTo(other.Major);
        if (result != 0)
        {
            return result;
        }

        result = Minor.CompareTo(other.Minor);
        if (result != 0)
        {
            return result;
        }

        result = Patch.CompareTo(other.Patch);
        if (result != 0)
        {
            return result;
        }

        // A release outranks any prerelease of the same major.minor.patch.
        if (IsPrerelease != other.IsPrerelease)
        {
            return IsPrerelease ? -1 : 1;
        }

        var count = Math.Min(Prerelease.Count, other.Prerelease.Count);
        for (var i = 0; i < count; i++)
        {
            result = ComparePrereleaseIdentifier(Prerelease[i], other.Prerelease[i]);
            if (result != 0)
            {
                return result;
            }
        }

        return Prerelease.Count.CompareTo(other.Prerelease.Count);
    }

    public bool Equals(ProductVersion? other)
    {
        return other is not null && CompareTo(other) == 0;
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as ProductVersion);
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Major);
        hash.Add(Minor);
        hash.Add(Patch);
        foreach (var identifier in Prerelease)
        {
            hash.Add(identifier, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }

    public override string ToString()
    {
        return _text;
    }

    private static int ComparePrereleaseIdentifier(string left, string right)
    {
        var leftNumeric = IsNumeric(left);
        var rightNumeric = IsNumeric(right);
        if (leftNumeric && rightNumeric)
        {
            // Identifiers have no leading zeros, so a longer digit string is a larger number.
            var byLength = left.Length.CompareTo(right.Length);
            return byLength != 0 ? byLength : string.CompareOrdinal(left, right);
        }

        if (leftNumeric != rightNumeric)
        {
            // Numeric identifiers always have lower precedence than alphanumeric ones.
            return leftNumeric ? -1 : 1;
        }

        return string.CompareOrdinal(left, right);
    }

    private static bool IsNumeric(string identifier)
    {
        foreach (var ch in identifier)
        {
            if (ch is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    [GeneratedRegex(
        $@"\A(?<major>{NumericIdentifier})\.(?<minor>{NumericIdentifier})\.(?<patch>{NumericIdentifier})(?:-(?<pre>{PrereleaseIdentifier}(?:\.{PrereleaseIdentifier})*))?\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex VersionRegex();
}
