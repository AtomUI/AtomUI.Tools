using AtomUI.Tools.Agent.Knowledge;

namespace AtomUI.Tools.Agent.Extraction;

public static class KnowledgeExtractor
{
    public static KnowledgeDocument Extract(KnowledgeContext context, IEnumerable<IKnowledgeContributor>? plugins = null)
    {
        var document = new KnowledgeDocument { Standard = context.Options.Standard };
        var builder = new KnowledgeBuilder(document);
        foreach (var contributor in BuiltInContributors.Create())
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            contributor.Contribute(context, builder);
        }

        if (plugins is not null)
        {
            foreach (var plugin in plugins)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                try
                {
                    plugin.Contribute(context, builder);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    throw new InvalidOperationException($"Extraction plugin '{plugin.Id}' failed: {ex.Message}", ex);
                }
            }
        }

        builder.ValidateExtensions();
        return document;
    }
}
