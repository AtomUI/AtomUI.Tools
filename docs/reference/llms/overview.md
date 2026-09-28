# LLMS 文档协议

LLMS 文档协议定义生态项目与 LLMS 文档生成器、以及 LLMS 库与 AI 消费工具之间的稳定契约。协议由三部分组成：

1. **配置 schema**：生态项目用 `llms.config.json` 声明自己的文档树位置、语言与可见性。
2. **源文档树契约**：生态项目维护的控件文档、Gallery 示例、源码索引的组织与内容约定。
3. **LLMS 库布局**：目标生成库的目录结构、单控件与聚合文件的章节契约。

生成器实现与命令见 [LLMS 文档生成器](../../tools/llms-generator/overview.md)；本文只定义格式与协议，不定义工具行为。

| 文档 | 所有权 |
| --- | --- |
| [配置 schema](config-schema.md) | `llms.config.json` 字段语义、schemaVersion 演进、可见性模型 |
| [源文档树契约](source-contract.md) | 控件目录文件契约、overview/implementation/semantic-part/token 章节要求、Gallery 示例约定 |
| [LLMS 库布局](repository-layout.md) | 目标库目录结构、index/semantic/聚合文件契约、库级索引、清理边界 |

## 版本化

- `llms.config.json` 以 `schemaVersion` 标记格式版本；当前为 2，语义见 [配置 schema](config-schema.md)。
- 生成文件名的语言后缀（如 `index-cn.md`）由配置 `defaultLanguage` 决定，目录名不含语言后缀。
- 控件目录文件名（`overview.md`、`implementation.md` 等）是工具读取契约，不可改动。
