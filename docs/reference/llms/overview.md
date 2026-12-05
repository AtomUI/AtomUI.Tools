# Agent 文档库协议

Agent 文档库协议定义 AtomUI 生态中三方之间的稳定契约：

```text
生态产品源仓库 ──(atomui-agent-docs)──> AtomUI.AgentDocs 库（GitHub）
                                        ├─> AtomUI.Cli（doc 命令、MCP）
                                        └─> AtomUI 官网（静态部署）
```

- **生态产品**通过 [AtomUI Agent 文档标准](../agent-docs/overview.md) 的导出声明与 `agent.config.json` 接入。
- **Agent 文档库**是发布物：所有产品共用一个库（AtomUI 生态实例为 AtomUI.AgentDocs），按「产品 / 精确版本」组织，
  对 LLM 提供符合 [llms.txt 标准](https://llmstxt.org/) 的索引与 Markdown 正文，对程序提供 `manifest.json` 与产品知识包 `bundle.json`。
- **消费方**只依赖本协议，不解析源仓库，不依赖具体镜像地址。

生成器实现与命令见 [Agent 文档工具](../../tools/agent-docs/overview.md)；本文只定义格式与协议，不定义工具行为。

| 文档 | 所有权 |
| --- | --- |
| [Agent 文档库布局](repository-layout.md) | 库目录结构、版本目录与版本比对、重新渲染、llms.txt 各层格式、聚合文件、清理与不可变边界 |
| [manifest schema](manifest-schema.md) | 库级 / 产品级 / 版本级 `manifest.json` 字段、章节 ID、哈希与确定性规则 |
| [消费契约](consumer-contract.md) | Cli、MCP、官网读取库的规则：两类输入、来源（含包内文档）、版本解析、格式版本、结构化查询、语言回退、缓存、页面检索 |

## 设计原则

1. **面向 LLM 与面向程序分离**：llms.txt 与 Markdown 正文服务 LLM 阅读，措辞可演进；`manifest.json`（发现）与
   `bundle.json`（结构化知识）是程序契约，结构变化必须递增各自的 `schemaVersion`。程序不得解析页面获取结构信息。
2. **镜像无关**：库内文件链接与 manifest 路径使用相对路径。显式外链使用可移植 URL。
3. **版本不可变**：每个产品的每个发布版本占用一个独立目录，发布后知识不变；页面只允许按规则重新渲染。
4. **确定性**：同一源输入与同一参数产出逐字节相同的结果；产物不包含生成时间等易变信息。

## 版本化

| 契约 | 版本标记 | 当前版本 |
| --- | --- | --- |
| `manifest.json`（三级共用） | `schemaVersion` | 1，见 [manifest schema](manifest-schema.md) |
| `bundle.json` | `schemaVersion` | 1，见[产品知识包 schema](../agent-docs/bundle-schema.md) |
| 产品文档 | 目录名即产品版本（SemVer） | 见 [Agent 文档库布局](repository-layout.md) |

- P1 配置与源文档格式保留为 [历史资料](../../developments/specs/2026-12-05-p1-generator-archive.md)。
