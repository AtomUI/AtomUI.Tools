namespace AtomUI.Tools.Agent.Knowledge;

public class TokenValuesDocument
{
    public int ContractVersion { get; set; } = 1;
    public List<TokenVariantKnowledge> Variants { get; set; } = [];
    public List<TokenValueSetKnowledge> GlobalTokens { get; set; } = [];
    public List<ControlTokenValuesKnowledge> ControlTokens { get; set; } = [];
}
