# AtomUI.Tools 文档

AtomUI.Tools 文档按知识责任组织，同一稳定契约只由一份正式文档拥有。

## 阅读入口

- [工程规范](engineering/overview.md)：构建系统、项目结构、命名、测试、CI、Git 与文档规则。
- [工具设计](tools/overview.md)：各工具的定位、命令、内部模块与流程。
- [Reference](reference/overview.md)：版本化格式、协议与公共契约（LLMS 文档协议）。
- [Superpowers](superpowers/)：设计过程、实施计划和阶段进度，不作为正式事实来源。

## 文档职责

```text
docs/
|-- overview.md
|-- engineering/            # 工程规范与工作流
|   |-- overview.md
|   `-- engineering-guidelines.md
|-- tools/                  # 工具实现设计
|   |-- overview.md
|   |-- agent-knowledge/
|   |   `-- overview.md
|   `-- llms-generator/
|       |-- overview.md
|       `-- publishing.md
|-- reference/              # 版本化格式、协议、公共契约
|   |-- overview.md
|   |-- agent-docs/
|   |   |-- overview.md
|   |   |-- knowledge-model.md
|   |   |-- llms-exports.md
|   |   |-- code-conventions.md
|   |   |-- knowledge-schema.md
|   |   |-- narrative-contract.md
|   |   |-- page-template.md
|   |   `-- validation.md
|   `-- llms/
|       |-- overview.md
|       |-- config-schema.md
|       |-- source-contract.md
|       |-- repository-layout.md
|       |-- manifest-schema.md
|       `-- consumer-contract.md
`-- superpowers/            # 设计与实施过程记录
```

| 内容 | 所有者 |
|---|---|
| 构建系统、项目结构、命名、测试、CI、Git 规则 | `engineering/engineering-guidelines.md` |
| 单个工具的定位、命令、内部模块、流程 | `tools/<tool>/` |
| 版本化格式、协议、公共契约（跨仓库被依赖） | `reference/` |
| 使用步骤、接入示例、操作流程 | `guides/`（按需创建） |
| 方案比较、实施计划、阶段进度 | `superpowers/` |

`superpowers/` 不参与正式文档导航和事实所有权判断。正式文档不得依赖 `superpowers/` 才能成立。
