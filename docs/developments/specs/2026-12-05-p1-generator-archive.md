# P1 LLMS 文档生成器归档

LLMS 文档生成器（`src/AtomUI.Tools.LLMsGenerator`）是确定性文档工具，服务整个 AtomUI 生态：把任意生态产品
已维护好的源文档、Gallery 示例和源码索引，转换为符合 llms.txt 标准的分层文档与机器可读 manifest，
按「产品 / 版本」写入共用的 Agent 文档库（AtomUI.AgentDocs）。它不是运行时库、不是 Roslyn source generator，
也不是 AI 内容总结器。

> **归档说明**：本文保留 P1 退役前的实现（P1 输入形态、命令 `atomui-llms-gen`）。按 [Agent 文档工具链架构](../../tools/architecture.md)，
> 本工具将并入 `atomui-agent-docs`（包 `AtomUI.Tools.Agent.Docs`）：发布层（版本、库路径、清理边界、入口与 manifest
> 重建、`verify` 比对）迁入保留，读取层与控件模型由产品知识包替换，命令改为 `atomui-agent-docs generate` / `verify`。
> 迁移完成前，Reference 中以 `atomui-agent-docs` 表述的契约是目标状态，本文是现状。

工具消费与产出的协议契约（不属于本文所有权）：

- [配置 schema](../../reference/llms/config-schema.md)：`llms.config.json` 字段、语言与分类、可见性。
- [源文档树契约](../../reference/llms/source-contract.md)：控件文档、多语言译本、摘要、Gallery 示例。
- [Agent 文档库布局](../../reference/llms/repository-layout.md)：版本目录、llms.txt 各层格式、章节契约、清理边界。
- [manifest schema](../../reference/llms/manifest-schema.md)：三级 manifest。
- [消费契约](../../reference/llms/consumer-contract.md)：Cli / MCP / 官网的读取规则。

| 文档 | 所有权 |
| --- | --- |
| 本文 | 定位、命令、内部模块、生成与校验流程、诊断、测试、维护不变量 |
| [发布流水线](../../tools/agent-docs/publishing.md) | 产品仓库发版 → AtomUI.AgentDocs → Gitee 镜像的可复用 workflow 与并发处理 |

## 命令

```text
atomui-llms-gen generate <sourceRoot> <libraryRoot> --product-version <semver> [--source-commit <sha>] [--force] [--config <path>]
atomui-llms-gen verify   <sourceRoot> <libraryRoot> --product-version <semver> [--source-commit <sha>] [--config <path>]
```

| 参数 | 说明 |
| --- | --- |
| `command` | `generate` 写入一个产品版本并重建产品级与库级入口；`verify` 在内存重新生成并与库比对，不修改文件 |
| `sourceRoot` | 源产品根目录（含控件文档树、Gallery、源码） |
| `libraryRoot` | Agent 文档库工作区根目录（AtomUI.AgentDocs 的 clone）；不存在时 `generate` 自动创建 |
| `--product-version` | 必填；产品版本，SemVer 2.0，不带 `v` 前缀、不含 build metadata，决定版本目录名 |
| `--source-commit` | 可选；写入版本级 manifest。`generate` 未传入时读取 `sourceRoot` 的 git `HEAD`，读取失败则省略；`verify` 未传入时沿用库中该版本 manifest 已记录的 `sourceCommit`（未记录则视为省略） |
| `--force` | 仅 `generate`；允许整目录重写已存在的版本目录 |
| `--config` | 配置文件相对 `sourceRoot` 的路径，默认 `docs/AI/generated/llms.config.json` |

退出码：0 成功；1 参数错误、配置错误、源契约错误或校验失败（诊断输出到 stderr）。

开发态直接运行：

```bash
dotnet run --project src/AtomUI.Tools.LLMsGenerator/AtomUI.Tools.LLMsGenerator.csproj -- generate <sourceRoot> <libraryRoot> --product-version 6.1.4
```

## dotnet tool 发布

- 包 ID `AtomUI.Tools.LLMsGenerator`，命令名 `atomui-llms-gen`（`PackAsTool` + `ToolCommandName`），
  版本来自 `build/Versions.props` 的 `LLMsGeneratorVersion`（按工具独立发版）。
- 包随附 `LICENSE`（LGPL-3.0）、`resources/logo.png` 图标与 `README.nuget.md`。
- 打包：`dotnet pack src/AtomUI.Tools.LLMsGenerator/AtomUI.Tools.LLMsGenerator.csproj -c Release`，
  产物在 `.artifacts/Nuget/Release/`。
- 本地自测：`dotnet tool install --global --add-source .artifacts/Nuget/Release AtomUI.Tools.LLMsGenerator`，
  用 fixture 源跑 `atomui-llms-gen generate`，测完 `dotnet tool uninstall` 或 `dotnet tool update`。
- 消费仓库用本地工具清单锁定版本：`dotnet new tool-manifest` + `dotnet tool install`，CI `dotnet tool restore`。
- 发布到 nuget.org：`dotnet nuget push`；CI 手动触发工作流沿用 AtomUI 仓库
  release 工作流形态（`workflow_dispatch` + 显式发布开关 + 最小权限）。

## 内部模块

| 模块 | 职责 |
| --- | --- |
| `Config` | 读取和校验 `llms.config.json`（schemaVersion 1）；校验语言受支持、`description` 与分类标题覆盖全部语言；编译 `forbiddenPatterns` |
| `Versioning` | 解析与比较 SemVer 产品版本；计算 latest 与每个 `major.minor` 的最高版本 |
| `Catalog` | 按配置发现控件与分类，确定每个控件具备的语言；生成 `<Product>/<version>/` 下的目标路径；`SanitizeProjectId` |
| `Localization` | 内置语言表（当前 `cn`、`en`）：章节标题、固定文案、生成标记、Gallery xlf culture |
| `Markdown` | 解析 Markdown 标题、表格、代码块和稳定章节 |
| `Reader` | 语言无关的 `SourceFacts`（元数据、源码推导结构、Gallery 示例 AXAML）每次只读一次；按语言读取文字章节与摘要 |
| `Writers` | 控件文档、语义文档、版本索引、三类聚合、版本级 manifest；产品入口与产品级 manifest；库根索引与库级 manifest |
| `Verification` | 源契约、llms.txt 标准一致性、链接可达、manifest 一致性、生成内容规则、版本不可变保护 |

依赖方向：`Writers` → `Reader`、`Catalog`、`Localization`、`Versioning`；`Verification` → `Writers` 产出的内存文件集；
`Config` 不依赖其他模块。

## 生成与校验流程

```text
共享编排（generate 与 verify 共用）:
  解析 CLI → 读配置 → 校验产品版本 → 发现控件与语言 → 缺失源文件检查（Missing source document）
  → 读取 SourceFacts → 按语言读取文档 → ValidateSource（有诊断即失败）
  → 内存生成版本目录全部文件（控件文档 → 版本索引 → 聚合 → 版本级 manifest）

generate: 对内存中的版本目录文件执行生成内容规则（生成标记、占位、llms.txt 结构、禁匹）与链接校验
          → 有诊断即失败，不写入任何文件
          → 版本目录已存在且无 --force → 失败（Version <v> already published）
          → 写版本目录并清理目录内 stale → 扫描产品目录重建产品入口与产品级 manifest
          → 扫描各产品 manifest 重建库根索引与库级 manifest → 对写入结果执行生成内容校验
verify:   版本目录文件存在且逐字节一致（换行归一）→ 目录内无 stale
          → 产品级与库级入口与扫描重建结果一致（换行归一）→ 生成内容校验
```

版本级 manifest 最后生成：它的哈希来自已在内存生成的版本目录文件。产品入口与库根索引只依赖各级 manifest，
不重新读取源文档，因此重建其他产品的入口无需访问其他产品源仓库。

## 诊断

诊断输出到 stderr，含产品、版本、控件 ID、语言、文件路径与失败原因。主要特征：

| 阶段 | 特征 |
| --- | --- |
| 参数 | `--product-version is required`、`is not a valid product version` |
| 配置 | `unsupported language`、`lacks description for language`、`lacks category title for language`、`projectId ... must contain only letters, digits`、`relatedDocs url ... must be an absolute http(s) URL` |
| 源契约 | `Missing source document`、`lacks ... metadata`、`lacks summary`、`summary exceeds`、`translation section mismatch`、`translation metadata conflicts`、`lacks LLMS export source table`、`lack explicit LLMS semantic parts`、`token.md is absent ...` |
| 写入保护 | `Version <v> already published` |
| 生成内容 | `generated marker`、`placeholder`、`stale language-in-directory path`、`forbidden pattern matched (<标签>)`、`llms.txt structure`、`broken link`、`manifest mismatch`、`generated file is stale` |

## 测试与验证

测试项目 `tests/AtomUI.Tools.LLMsGenerator.Tests/` 使用合成 fixture（`fixtures/` 下的假产品），不依赖任何真实生态
产品文档树。覆盖面：

- 配置与版本参数校验；控件、分类与语言发现；源契约（含译本、摘要）。
- llms.txt 标准一致性：用 llmstxt.org 参考解析器的链接正则解析全部生成的 llms.txt，断言结构与链接可达。
- 确定性：同一输入两次生成逐字节相同。
- 多版本：多个版本并存、latest 计算（含预发布）、产品入口链接改写、历史版本列表、重生成不触碰其他版本。
- 不可变：已存在版本无 `--force` 失败，有 `--force` 整目录重写。
- 多语言：译本输出、缺语言控件不出现在该语言产物与 manifest 中。
- manifest：哈希、字节数、章节 ID 与顺序和文件一致；三级 manifest 互相一致。
- 多产品共库隔离与库根增量重建；CLI 参数解析与 `Main` 集成。

```bash
dotnet test tests/AtomUI.Tools.LLMsGenerator.Tests/AtomUI.Tools.LLMsGenerator.Tests.csproj --framework net10.0
```

## 维护不变量

- 源文档是唯一人工维护源；生成产物不手工编辑。
- 生成器不访问网络，不调用 git 写操作，不加载控件运行时程序集；只读 `sourceRoot`，只写 `libraryRoot`。
- 产品通过配置接入，不通过硬编码路径接入；`sourceRoot`、`libraryRoot`、`--product-version` 是唯一的位置来源。
- 内容禁匹规则由源产品配置声明（`forbiddenPatterns`），生成器不内置任何生态专属禁词。
- 一次生成只写一个产品的一个版本目录；其他版本与其他产品目录绝不读写；入口与 manifest 靠扫描重建。
- 已发布版本目录默认不可写。
- 同一输入产出逐字节相同的结果；产物不含生成时间。
- 程序契约只在 manifest 中表达；llms.txt 只服务 LLM 阅读。
- Gallery 元数据与控件文档冲突、译本与默认语言元数据冲突时生成失败，不静默选择。
- 生成顺序稳定，由配置分类顺序和控件目录名决定。
