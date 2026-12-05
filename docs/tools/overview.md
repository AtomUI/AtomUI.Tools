# 工具设计

本目录按工具存放实现设计：定位、命令、内部模块、生成流程与维护不变量。工具消费或产出的
版本化格式与协议（配置 schema、源文档树契约、目标库布局）由 [Reference](../reference/overview.md) 拥有，
本文只链接不复述。工程级通用规则见 [工程规范](../engineering/overview.md)；过程记录见 `docs/developments/`。

工具链的整体结构（阶段、产物、分层、扩展点、跨工具不变量）见 [Agent 文档工具链架构](architecture.md)；
下表各工具文档只拥有单个工具的实现设计。

| 组成 | 对应源码项目 | 分发形态 | 设计文档 |
|---|---|---|---|
| Agent 知识包 | `src/AtomUI.Tools.Agent.Annotations`（生态项目唯一引用的包，仅编译期特性）、`.Knowledge`（模型与读取器）、`.Extraction`（抽取逻辑，规划中，由现有 `.SourceGeneration` 改造，不进入产品编译） | NuGet 包 | [agent-knowledge/overview.md](agent-knowledge/overview.md) |
| Agent 文档工具 | `src/AtomUI.Tools.Agent.Docs`（规划中，由现有 `AtomUI.Tools.Agent.Export` 与 `AtomUI.Tools.LLMsGenerator` 合并） | dotnet tool `atomui-agent-docs`（包 `AtomUI.Tools.Agent.Docs`） | `extract`、`tokens`、`i18n` 见 [agent-knowledge/overview.md](agent-knowledge/overview.md)；`generate`、`verify` 与发布见 [llms-generator/overview.md](llms-generator/overview.md)、[llms-generator/publishing.md](llms-generator/publishing.md) |

两个设计目录在工具合并（[架构文档 · 现状与迁移](architecture.md)第 3 步）时收敛为一个工具目录。
