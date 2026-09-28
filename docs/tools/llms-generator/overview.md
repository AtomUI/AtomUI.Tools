# LLMS 文档生成器

LLMS 文档生成器（`src/AtomUI.Docs.LLMsGenerator`）是确定性文档工具，服务整个 AtomUI 生态：把任意生态项目
已维护好的源文档、Gallery 示例和源码索引转换为面向 AI 编程工具消费的 LLMS 文档，写入专门的 LLMS 库。
它不是运行时库、不是 Roslyn source generator，也不是 AI 内容总结器。

工具消费的协议契约（不属于本文所有权）：

- [配置 schema](../../reference/llms/config-schema.md)：`llms.config.json` 字段（schemaVersion 2）、可见性。
- [源文档树契约](../../reference/llms/source-contract.md)：控件文档、Gallery 示例、源码索引的组织约定。
- [LLMS 库布局](../../reference/llms/repository-layout.md)：目标库结构、生成物章节契约、库级索引、清理边界。

## 命令

```text
AtomUI.Docs.LLMsGenerator <command> <sourceRoot> <targetRoot> [--config <relative-config-path>]
```

| 参数 | 说明 |
| --- | --- |
| `command` | `generate` 写入生成物并重建库级索引；`verify` 在内存重新生成并与目标库比对，不修改文件 |
| `sourceRoot` | 源项目根目录（含控件文档树、Gallery、源码） |
| `targetRoot` | 目标 LLMS 库目录；不存在时自动创建 |
| `--config` | 配置文件相对 `sourceRoot` 的路径，默认 `docs/AI/generated/llms.config.json` |

退出码：0 成功；1 参数错误、配置错误或校验失败（诊断输出到 stderr）。

```bash
dotnet run --project src/AtomUI.Docs.LLMsGenerator/AtomUI.Docs.LLMsGenerator.csproj -- generate <sourceRoot> <targetRoot>
```

## 内部模块

| 模块 | 职责 |
| --- | --- |
| `Config` | 读取和校验 `llms.config.json`（schemaVersion 2，其他版本拒绝） |
| `Catalog` | 按配置发现控件、分类，生成 `<projectId>/controls/<control>/index-<lang>.md` 目标路径 |
| `Markdown` | 解析 Markdown 标题、表格、代码块和稳定章节 |
| `Reader` | 从控件文档、Gallery 示例和源码索引构建控件模型；包名/命名空间兜底读配置默认值 |
| `Writers` | 单控件文档、语义文档、项目索引、项目聚合与库级索引；stale 清理只限本项目子目录 |
| `Verification` | 输入契约、输出路径形态、生成内容与目标库一致性校验 |

## 生成与校验流程

```text
generate: 解析 CLI → 读配置 → 发现控件 → 构建 ControlDocModel → ValidateSource（有诊断即失败）
          → 写 controls/<control>/{index,semantic}-<lang>.md → 写项目索引与两个聚合
          → 清理本项目 stale → 重建库级索引 → VerifyGeneratedFiles
verify:   解析 CLI → 内存重新生成全部产物 → 校验目标库文件存在且逐字节一致（换行归一）
          → 校验生成内容（标记/旧路径/占位/外部项目名）→ 校验库级索引与扫描一致 → 校验无 stale
```

## 诊断

诊断输出到 stderr，含控件 ID、文件路径、失败原因；消息特征登记见
[LLMS 库布局 · 生成内容校验](../../reference/llms/repository-layout.md)。源侧诊断特征：
`Missing source document`、`lacks ... metadata`、`lacks LLMS export source table`、
`lack explicit LLMS semantic parts`、`token.md is absent ...`、`generated output path is not`。

## 测试与验证

测试项目 `tests/AtomUI.Docs.LLMsGenerator.Tests/` 使用合成 fixture（`fixtures/` 下两个假项目：桌面中文项目 +
英文最小项目），不依赖任何真实生态项目文档树。覆盖配置校验（含旧版本拒绝）、控件发现、路径形态、Reader 全链路、
Gallery 抽取、生成物章节契约、聚合与库级索引、校验通过/失败路径、CLI 参数解析、多项目共库隔离与
基准对齐（项目索引与聚合节结构同 AtomUI OSS 现行产物，且无源文档树相对死链）。

```bash
dotnet test tests/AtomUI.Docs.LLMsGenerator.Tests/AtomUI.Docs.LLMsGenerator.Tests.csproj --framework net10.0
```

## 维护不变量

- 源文档是唯一人工维护源；生成产物不手工编辑。
- 生成器不访问网络，不加载控件运行时程序集。
- 项目通过配置接入，不通过硬编码路径接入；`sourceRoot`/`targetRoot` 是唯一的位置来源。
- 目标库 stale 清理只限本项目子目录；库级索引靠扫描重建，支持增量。
- Gallery 元数据与控件文档冲突时生成失败，不静默选择。
- 生成顺序稳定，由配置分类顺序和控件目录名决定。
