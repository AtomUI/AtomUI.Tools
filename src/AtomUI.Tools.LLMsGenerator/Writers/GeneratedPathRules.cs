namespace AtomUI.Tools.LLMsGenerator.Writers;

internal static class GeneratedPathRules
{
    public static bool IsGeneratedPath(string path, string projectId)
    {
        var relativeToProject = path.StartsWith($"{projectId}/", StringComparison.Ordinal)
            ? path[(projectId.Length + 1)..]
            : path;
        return relativeToProject is "llms.txt" ||
               (relativeToProject.StartsWith("llms-full-", StringComparison.Ordinal) &&
                relativeToProject.EndsWith(".txt", StringComparison.Ordinal)) ||
               (relativeToProject.StartsWith("llms-semantic-", StringComparison.Ordinal) &&
                relativeToProject.EndsWith(".md", StringComparison.Ordinal)) ||
               relativeToProject.StartsWith("controls/", StringComparison.Ordinal);
    }
}
