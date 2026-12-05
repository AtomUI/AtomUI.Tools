# 工具设计

本目录按工具存放实现设计：定位、命令、内部模块、生成流程与维护不变量。工具消费或产出的
版本化格式与协议（配置 schema、源文档树契约、目标库布局）由 [Reference](../reference/overview.md) 拥有，
本文只链接不复述。工程级通用规则见 [工程规范](../engineering/overview.md)；过程记录见 `docs/developments/`。

工具链的整体结构（阶段、产物、分层、扩展点、跨工具不变量）见 [Agent 文档工具链架构](architecture.md)；
下表各工具文档只拥有单个工具的实现设计。

| 组成 | 对应源码项目 | 分发形态 | 设计文档 |
|---|---|---|---|
| Agent 知识包 | `src/AtomUI.Tools.Agent.Annotations`（生态项目唯一引用的包，仅编译期特性）、`.Knowledge`（模型与读取器）、`.Extraction`（独立于产品编译的通用抽取与规则） | NuGet 包 | [agent-docs/extraction.md](agent-docs/extraction.md) |
| Agent 文档工具 | `src/AtomUI.Tools.Agent.Docs` | dotnet tool `atomui-agent-docs`（包 `AtomUI.Tools.Agent.Docs`） | [Agent 文档工具](agent-docs/overview.md) |
