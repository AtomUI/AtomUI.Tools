using System.Text;

namespace AtomUI.Tools.LLMsGenerator.Writers;

public static class LLMsRepositoryIndexWriter
{
    public const string RepositoryIndexFileName = "llms.txt";

    public static string BuildContent(string targetRoot)
    {
        var projectIds = Directory.Exists(targetRoot)
            ? Directory.GetDirectories(targetRoot)
                       .Where(directory => File.Exists(Path.Combine(directory, RepositoryIndexFileName)))
                       .Select(Path.GetFileName)
                       .Where(name => !string.IsNullOrWhiteSpace(name))
                       .Select(name => name!)
                       .Order(StringComparer.Ordinal)
                       .ToArray()
            : [];

        var builder = new StringBuilder();
        builder.AppendLine("# AtomUI Ecosystem LLMS");
        builder.AppendLine();
        builder.AppendLine(LLMsWriterConstants.GeneratedMarker);
        builder.AppendLine();
        builder.AppendLine("## Projects");
        builder.AppendLine();
        foreach (var projectId in projectIds)
        {
            builder.AppendLine($"- [{projectId}](./{projectId}/{RepositoryIndexFileName})");
        }

        return builder.ToString().ReplaceLineEndings("\n").TrimEnd() + "\n";
    }

    public static void Write(string targetRoot)
    {
        Directory.CreateDirectory(targetRoot);
        File.WriteAllText(Path.Combine(targetRoot, RepositoryIndexFileName), BuildContent(targetRoot));
    }
}
