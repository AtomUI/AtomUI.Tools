# Reference

本目录存放版本化格式、协议和公共契约：其他项目或工具依赖的稳定输入输出形态。
工具实现与设计见 [工具设计](../tools/overview.md)；仓库工程规则见 [工程规范](../engineering/overview.md)。

| 契约 | 读者 | 文档 |
|---|---|---|
| LLMS 文档协议（配置 schema、源文档树、LLMS 库布局、manifest、消费契约） | 生态产品维护者、AtomUI.Cli / MCP / 官网等消费方 | [llms/overview.md](llms/overview.md) |

事实所有权：契约只在这里定义一次；工具文档和过程记录通过链接引用，不复述完整规则。
协议发生不兼容变化时递增版本（如 `schemaVersion`），并在对应文档登记变更。
