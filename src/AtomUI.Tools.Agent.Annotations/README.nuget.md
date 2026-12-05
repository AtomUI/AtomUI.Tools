# AtomUI Agent Knowledge Annotations

Add the package as a private dependency in product projects:

```xml
<PackageReference Include="AtomUI.Tools.Agent.Annotations" Version="1.0.0-preview.1" PrivateAssets="all" />
```

Declare exports with `LLMsExport`, `LLMsExportDataTypes`, and `LLMsExclude`. The attributes are conditional on `ATOMUI_AGENT_KNOWLEDGE`, which the extraction tool sets when it loads the product project. The normal product build requires no runtime dependency on the package.

[Export declarations](https://github.com/AtomUI/AtomUI.Tools/blob/agent-docs/v1.0.0-preview.1/docs/reference/agent-docs/llms-exports.md)
