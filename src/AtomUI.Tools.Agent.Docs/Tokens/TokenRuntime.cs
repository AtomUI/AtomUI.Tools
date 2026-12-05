using System.Reflection;
using System.Runtime.InteropServices;

namespace AtomUI.Tools.Agent.Docs.Tokens;

internal sealed record RuntimeAssembly(BuildFile File, ManagedMetadata Metadata, bool ProductOutput);
internal sealed record TokenRuntime(RuntimeAssembly[] Assemblies, BuildFile[] SupportFiles)
{
    public static TokenRuntime Resolve(BuiltAssembly[] products)
    {
        var candidates = new Dictionary<string, List<(BuildFile File, ManagedMetadata Metadata)>>(StringComparer.OrdinalIgnoreCase);
        var roots = products.Select(p => p.Target.Path).ToHashSet(StringComparer.Ordinal);
        var captured = products.SelectMany(p => p.RuntimeFiles.Concat(p.ProjectOutputs).Prepend(p.Target))
            .Distinct().OrderBy(f => f.Path, StringComparer.Ordinal).ToArray();
        var support = new List<BuildFile>();
        foreach (var file in captured)
        {
            if (Path.GetExtension(file.Path) is not (".dll" or ".exe"))
            {
                support.Add(file);
                continue;
            }
            ManagedMetadata? info;
            try { info = TokenMetadata.TryRead(file.Path); }
            catch (BadImageFormatException) { info = null; }
            if (info is null)
            {
                support.Add(file);
                continue;
            }
            if (info.ReferenceOnly)
                continue;
            var identity = info.Name.FullName;
            if (!candidates.TryGetValue(identity, out var choices))
                candidates.Add(identity, choices = []);
            choices.Add((file, info));
        }

        var result = new Dictionary<string, RuntimeAssembly>(StringComparer.OrdinalIgnoreCase);
        var pending = new Queue<(BuildFile File, ManagedMetadata Metadata)>();
        foreach (var root in products.OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            RequireRuntime(root);
            var info = TokenMetadata.Read(root.Target.Path);
            if (info.ReferenceOnly)
                throw new InvalidDataException($"'{root.Target.Path}' is a reference assembly.");
            pending.Enqueue((root.Target, info));
        }
        while (pending.TryDequeue(out var item))
        {
            var identity = item.Metadata.Name.FullName;
            if (result.TryGetValue(identity, out var earlier))
            {
                if (earlier.File.Sha256 != item.File.Sha256)
                    throw new InvalidDataException($"Different runtime bytes match '{identity}'.");
                continue;
            }
            result.Add(identity, new RuntimeAssembly(item.File, item.Metadata, roots.Contains(item.File.Path)));
            foreach (var reference in item.Metadata.References)
            {
                if (IsFramework(reference.Name))
                    continue;
                if (!candidates.TryGetValue(reference.FullName, out var choices))
                    throw new InvalidDataException($"Missing runtime assembly '{reference.FullName}' required by '{item.File.Path}'.");
                // The product output is the already-resolved copy. Fallback package candidates must agree.
                var directory = Path.GetDirectoryName(item.File.Path);
                var matching = choices.Where(c => Path.GetDirectoryName(c.File.Path) == directory).ToArray();
                if (matching.Length == 0)
                    matching = choices.ToArray();
                if (matching.Select(c => c.File.Sha256).Distinct(StringComparer.Ordinal).Count() != 1)
                    throw new InvalidDataException($"Ambiguous runtime assembly '{reference.FullName}' required by '{item.File.Path}'.");
                pending.Enqueue(matching.OrderByDescending(c => roots.Contains(c.File.Path)).First());
            }
        }

        var duplicate = result.Values.GroupBy(a => a.Metadata.Name.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
            throw new InvalidDataException($"Multiple runtime identities for '{duplicate.Key}' in one product.");
        return new TokenRuntime(result.Values.OrderBy(a => a.Metadata.Name.FullName, StringComparer.Ordinal).ToArray(), support.ToArray());
    }

    private static readonly HashSet<string> FrameworkNames = Directory.EnumerateFiles(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "*.dll")
        .Select(Path.GetFileNameWithoutExtension).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static bool IsFramework(string? name) => name is not null && FrameworkNames.Contains(name);

    private static void RequireRuntime(BuiltAssembly input)
    {
        if (input.RuntimeIdentifier.Length > 0 && input.RuntimeIdentifier != RuntimeInformation.RuntimeIdentifier)
            throw new InvalidDataException($"Token worker runtime '{RuntimeInformation.RuntimeIdentifier}' cannot run '{input.RuntimeIdentifier}' for '{input.Name}'.");
        var framework = input.Framework.Split('-', 2)[0];
        if (framework.StartsWith("net", StringComparison.Ordinal) && !framework.StartsWith("netstandard", StringComparison.Ordinal) &&
            (!Version.TryParse(framework[3..], out var version) || version.Major > Environment.Version.Major))
            throw new InvalidDataException($"Token worker .NET {Environment.Version} cannot run TFM '{input.Framework}' for '{input.Name}'.");
        if (input.Framework.StartsWith(framework + "-windows", StringComparison.OrdinalIgnoreCase) && !OperatingSystem.IsWindows())
            throw new InvalidDataException($"Token worker cannot run Windows TFM '{input.Framework}' for '{input.Name}' on this OS.");
    }
}
