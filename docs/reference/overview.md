# Reference

本目录存放版本化格式、协议和公共契约：其他项目或工具依赖的稳定输入输出形态。
工具实现与设计见 [工具设计](../tools/overview.md)；仓库工程规则见 [工程规范](../engineering/overview.md)。

| 契约 | 读者 | 文档 |
|---|---|---|
| AtomUI Agent 文档标准（知识模型、代码侧约定、知识清单 schema、叙述文档契约、生成页面模板、校验与验收） | 生态产品维护者、知识抽取与生成工具 | [agent-docs/overview.md](agent-docs/overview.md) |
| Agent 文档库协议（配置 schema、源文档树、Agent 文档库布局、manifest、消费契约） | 生态产品维护者、AtomUI.Cli / MCP / 官网等消费方 | [llms/overview.md](llms/overview.md) |

事实所有权：契约只在这里定义一次；工具文档和过程记录通过链接引用，不复述完整规则。
协议发生不兼容变化时递增版本（如 `schemaVersion`），并在对应文档登记变更。
