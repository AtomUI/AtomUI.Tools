namespace AtomUI.Tools.Agent.Extraction.Rules;

internal sealed class ThemeContractRules : IExtractionRule
{
    public void Evaluate(RuleContext context)
    {
        foreach (var diagnostic in context.Knowledge.Theme.Diagnostics)
        {
            context.ReportDiagnostic(diagnostic);
        }
    }
}
