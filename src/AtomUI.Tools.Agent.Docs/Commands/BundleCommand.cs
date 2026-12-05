using AtomUI.Tools.Agent.Docs.Input.Merge;
using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.Docs.Commands;

internal static class BundleCommand
{
    public const string Usage = "  atomui-agent-docs bundle <repository> [<library>] [--work-dir <path>] [--product <id>]... [--product-version <version>] [--source-commit <hash>] [--plan <json>]";

    public static int Run(string[] args, TextWriter output, TextWriter diagnostics)
    {
        var options = MergeOptions.Parse(args, plan: false);
        var partition = ProductPartition.Read(options);
        var physicalWorkDirectory = ResolveDirectory(options.WorkDirectory);
        var outputDirectory = Path.Combine(physicalWorkDirectory, "bundles");
        if (options.LibraryRoot is { } root && ResolveDirectory(root) is { } physicalLibrary &&
            (Inside(physicalLibrary, outputDirectory) || Inside(outputDirectory, physicalLibrary)))
            throw new InvalidDataException("The bundle output and the input library must be separate directories.");

        var library = LibraryReader.Open(options.LibraryRoot);
        var topology = MergeTopology.Create(partition, library, diagnostics);
        if (options.PlanFile is { } path)
        {
            if (options.LibraryRoot is null)
                throw new ArgumentException("--plan requires a local library root.");
            topology.Plan.Verify(path);
        }

        var completed = new Dictionary<string, BundleDocument>(StringComparer.Ordinal);
        foreach (var product in topology.Products)
        {
            try
            {
                completed.Add(product.Input.Config.Id, BundleBuilder.Build(product, partition.Config, options, library, completed, diagnostics));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or FormatException or
                                       System.Text.Json.JsonException or InvalidOperationException or System.Xml.XmlException)
            {
                throw new InvalidDataException($"Product '{product.Input.Config.Id}' {product.Input.Version}: {ex.Message}", ex);
            }
        }

        library.VerifyCatalog();
        var artifacts = completed.Values.Select(bundle =>
            (Path.Combine(bundle.Product.Id, bundle.Provenance.Version, "bundle.json"), BundleJsonWriter.Write(bundle))).ToArray();
        BundleOutput.Commit(outputDirectory, artifacts);
        foreach (var (relative, _) in artifacts)
            output.WriteLine(Path.Combine(outputDirectory, relative));
        return 0;
    }

    private static string ResolveDirectory(string path)
    {
        var directory = new DirectoryInfo(path);
        if (directory.Parent is null)
            return directory.FullName;

        var child = new DirectoryInfo(Path.Combine(ResolveDirectory(directory.Parent.FullName), directory.Name));
        return child.LinkTarget is null ? child.FullName : child.ResolveLinkTarget(returnFinalTarget: true)!.FullName;
    }

    private static bool Inside(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path);
        return relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
               !Path.IsPathRooted(relative);
    }
}
