using System.Text.RegularExpressions;

namespace AtomUI.Tools.LLMsGenerator.Config;

public sealed record LLMsForbiddenPattern(string Label, Regex Pattern);
