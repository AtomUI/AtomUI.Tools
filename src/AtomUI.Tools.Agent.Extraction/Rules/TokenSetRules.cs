namespace AtomUI.Tools.Agent.Extraction.Rules;

internal sealed class TokenSetRules : IExtractionRule
{
    public void Evaluate(RuleContext context)
    {
        foreach (var diagnostic in context.Knowledge.Tokens.Diagnostics)
        {
            context.ReportDiagnostic(diagnostic);
        }
    }
}
