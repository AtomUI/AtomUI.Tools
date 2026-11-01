# 工具设计

本目录按工具存放实现设计：定位、命令、内部模块、生成流程与维护不变量。工具消费或产出的
版本化格式与协议（配置 schema、源文档树契约、目标库布局）由 [Reference](../reference/overview.md) 拥有，
本文只链接不复述。工程级通用规则见 [工程规范](../engineering/overview.md)；过程记录见 `docs/superpowers/`。

| 工具 | 对应源码项目 | dotnet tool | 设计文档 |
|---|---|---|---|
| Agent 知识抽取工具 | `src/AtomUI.Agent.*`（规划中） | `atomui-agent-knowledge`（包 `AtomUI.Tools.Agent.Export`） | [agent-knowledge/overview.md](agent-knowledge/overview.md) |
| LLMS 文档生成器 | `src/AtomUI.Tools.LLMsGenerator` | `atomui-llms-gen`（包 `AtomUI.Tools.LLMsGenerator`） | [llms-generator/overview.md](llms-generator/overview.md) |
