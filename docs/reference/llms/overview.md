# LLMS 文档协议

LLMS 文档协议定义 AtomUI 生态中三方之间的稳定契约：

```text
生态产品源仓库 ──(atomui-llms-gen)──> AtomUI.LLMs 库（GitHub 主仓 + Gitee 镜像）
                                        ├─> AtomUI.Cli（doc 命令、MCP）
                                        └─> AtomUI 官网（静态部署）
```

- **生态产品**用 `llms.config.json` 和源文档树接入，不通过硬编码路径接入。
- **AtomUI.LLMs** 是唯一发布物：所有产品共用一个库，按「产品 / 精确版本 / 控件」组织，
  对 LLM 提供符合 [llms.txt 标准](https://llmstxt.org/) 的索引与 Markdown 正文，对程序提供 `manifest.json`。
- **消费方**只依赖本协议，不解析源仓库，不依赖具体镜像地址。

生成器实现与命令见 [LLMS 文档生成器](../../tools/llms-generator/overview.md)；本文只定义格式与协议，不定义工具行为。

| 文档 | 所有权 |
| --- | --- |
| [配置 schema](config-schema.md) | `llms.config.json` 字段语义、schemaVersion 演进、可见性模型 |
| [源文档树契约](source-contract.md) | 现行（P1）控件目录文件契约、多语言译本、摘要字段、章节要求、Gallery 示例约定；将由 [AtomUI Agent 文档标准](../agent-docs/overview.md) 取代 |
| [LLMS 库布局](repository-layout.md) | 库目录结构、版本目录、llms.txt 各层格式、控件文档章节契约、聚合文件、清理与不可变边界 |
| [manifest schema](manifest-schema.md) | 库级 / 产品级 / 版本级 `manifest.json` 字段、章节 ID、哈希与确定性规则 |
| [消费契约](consumer-contract.md) | Cli、MCP、官网读取库的规则：镜像、版本解析、语言回退、缓存、章节检索 |

## 设计原则

1. **面向 LLM 与面向程序分离**：llms.txt 与 Markdown 正文服务 LLM 阅读，措辞可演进；`manifest.json` 是程序契约，
   结构变化必须递增 `schemaVersion`。程序不得解析 llms.txt 获取结构信息。
2. **镜像无关**：库内所有链接与 manifest 路径都是相对路径；绝对地址由消费方按镜像 base 拼接。
3. **版本不可变**：每个产品的每个发布版本占用一个独立目录，发布后内容不变。
4. **确定性**：同一源输入与同一参数产出逐字节相同的结果；产物不包含生成时间等易变信息。

## 版本化

| 契约 | 版本标记 | 当前版本 |
| --- | --- | --- |
| `llms.config.json` | `schemaVersion` | 1，见 [配置 schema](config-schema.md) |
| `manifest.json`（三级共用） | `schemaVersion` | 1，见 [manifest schema](manifest-schema.md) |
| 产品文档 | 目录名即产品版本（SemVer） | 见 [LLMS 库布局](repository-layout.md) |

- 控件目录文件名（`overview.md`、`implementation.md` 等）与生成文件名（`index-<lang>.md` 等）是工具读取契约，不可改动。
- 本协议为 LLMS 库 v1 目标契约，生成器按分期逐步实现。
