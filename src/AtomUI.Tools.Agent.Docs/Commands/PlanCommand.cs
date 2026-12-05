using System.Text.Json;
using AtomUI.Tools.Agent.Docs.Publish;
using AtomUI.Tools.Agent.Docs.Input.Merge;

namespace AtomUI.Tools.Agent.Docs.Commands;

internal static class PlanCommand
{
    public const string Usage = "  atomui-agent-docs plan <repository> <library> [--work-dir <path>] [--product <id>]... [--product-version <version>] [--publish]";

    public static int Run(string[] args, TextWriter output, TextWriter diagnostics)
    {
        var publish = args.Count(a => a == "--publish");
        if (publish > 1)
            throw new ArgumentException("Repeated --publish.");
        var options = MergeOptions.Parse(args.Where(a => a != "--publish").ToArray(), plan: true);
        var partition = ProductPartition.Read(options);
        var library = LibraryReader.Open(options.LibraryRoot);
        var topology = MergeTopology.Create(partition, library, diagnostics);
        library.VerifyCatalog();
        if (publish == 0)
            output.Write(topology.Plan.ToJson());
        else
        {
            var snapshot = new PublicationSnapshot(options.LibraryRoot!, sparse: true);
            var publishReadPaths = snapshot.RequiredPaths(partition.Selected.Select(p => p.Config.Id));
            snapshot.VerifySnapshot();
            if (snapshot.Library.Fingerprint() != topology.Plan.ManifestFingerprint)
                throw new InvalidDataException("The library catalog changed during planning.");
            output.Write(JsonSerializer.Serialize(new
            {
                readPaths = topology.Plan.ReadPaths, writeDirectories = topology.Plan.WriteDirectories,
                manifestFingerprint = topology.Plan.ManifestFingerprint, publishReadPaths,
            }, new JsonSerializerOptions { WriteIndented = true }) + "\n");
        }
        return 0;
    }
}
