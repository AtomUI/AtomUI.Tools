# LLMS 标准化与 AtomUI.LLMs 共享库设计

日期：2026-10-30
状态：P1 已实施（过程记录）
范围：`src/AtomUI.Tools.LLMsGenerator`、`tests/AtomUI.Tools.LLMsGenerator.Tests`、`docs/reference/llms/`、
`docs/tools/llms-generator/`；跨仓库：AtomUI.LLMs、AtomUICli

> 本文是设计过程记录。正式契约以 [LLMS 文档协议](../../reference/llms/overview.md)与
> [LLMS 文档生成器](../specs/2026-12-05-p1-generator-archive.md)为准；本文保留决策上下文、分期与 P1 改动清单。

## 1. 背景与目标

项目定位：**AtomUI 生态通用的 llms.txt 生成器**。各产品通过 `llms.config.json` 接入，产物统一发布到
AtomUI.LLMs（GitHub 主仓 + Gitee 镜像），供 AtomUI.Cli（`doc` 命令、MCP）与官网消费。

现状与 [llms.txt 标准](https://llmstxt.org/) 的差距：

1. 项目 `llms.txt` 的 blockquote 被生成标记占用，没有摘要；
2. 分类用 `###`，参考解析器按 `^##\s*` 切节，会把 H3 误切为独立节；
3. 链接无 `: 说明`；`## Source Docs` 是源仓库裸路径，在 AtomUI.LLMs 中是死链；
4. 无 `## Optional`、无精简档；
5. 只生成默认语言，`LLMsControlWriter` 章节标题硬编码中文；
6. 无版本概念，多产品共库时无法区分版本；Cli 无机器契约，只能解析 Markdown。

成功标准：

- 把库根 `llms.txt` 交给任意 agent，它能逐层定位到某产品某版本某控件的文档；
- 全部 llms.txt 通过参考解析器的结构解析；
- Cli 只读 manifest 即可定位、拉取、校验并缓存文件，不解析 Markdown。

## 2. 决策记录

| 决策 | 结论 | 理由 |
| --- | --- | --- |
| 总体方案 | 标准 llms.txt 骨架 + 三级 `manifest.json`（方案 A） | LLM 与程序职责分离；JSON 优先方案与 Cli 已有 metadata 快照重叠；纯 llms.txt 方案让 Cli 依赖措辞 |
| 发布物 | AtomUI.LLMs 单库承载所有产品，GitHub 主仓 + Gitee 镜像 | 用户既定；访问速度 |
| 目录 | `<Product>/<精确版本>/controls/<control>/` | 用户提出；git 内容寻址使未变文件零成本，精确版本与 NuGet 一一对应，不依赖 tag |
| 稳定入口 | `<Product>/llms.txt` 由 latest 派生、链接加版本前缀 | agent 固定地址可直接使用；不用 symlink（raw 地址与 Windows clone 不可靠） |
| 历史版本列表 | 入口 `## Optional` 只列每个 `major.minor` 最高版本 | 避免列表无限增长；完整列表在产品级 manifest |
| 不可变 | 已存在版本默认拒绝写入，`--force` 整目录重刷 | 快照语义；内容修正进下一版本 |
| latest | 最高正式版；只有预发布时取最高预发布 | 预发布不应成为默认 |
| 版本来源 | 命令行 `--product-version`，不进配置 | 版本由发版流程决定，配置描述产品自身 |
| 确定性 | manifest 不含生成时间；`sourceCommit` 由参数或 git HEAD | verify 逐字节比对 |
| 链接 | 全部相对路径 | 镜像无关、本地 clone 可用、官网静态部署无需改写 |
| 多语言 | 并行生成；译本 `<文件名>.<lang>.md`；缺语言不生成、不回退 | 回退由消费方决定，产物保持真实 |
| 章节检索 | manifest `sections` 带语言无关 `id` | MCP 按 id 检索，无需结构化 JSON |
| 控件摘要 | `overview` 元数据表显式 `摘要`/`Summary` 字段 | 不从正文截取；同时取代 Cli「控件简介来自旧路径」的规则 |
| 职责边界 | 生成器不做 git；发布由可复用 workflow 负责 | 生成器保持纯文件变换、可测试 |
| 并发发布 | push 被拒即以 origin/main 为基重跑，最多 3 次 | 冲突只在扫描重建的入口文件上 |
| schemaVersion | 配置与 manifest 都为 1 | 工具与库均未发布，无兼容负担 |

## 3. 分期

| 期 | 内容 | 仓库 | 依赖 |
| --- | --- | --- | --- |
| **P1** | 产物标准化：版本目录、三层 llms.txt、full/small/semantic 聚合、三级 manifest、章节 ID、摘要字段、`Localization`（cn/en 章节标题与固定文案）、配置 `description`/`categories`、新 CLI 参数、不可变保护 | AtomUI.Tools | — |
| P2 | 多语言：译本读取、`SourceFacts` 与按语言文档拆分、按语言并行生成、Gallery xlf culture 映射 | AtomUI.Tools | P1 |
| P3 | 发布流水线：`publish-llms.yml` 可复用 workflow、AtomUI.LLMs 初始化（README、LICENSE、`mirror-gitee.yml`） | AtomUI.Tools、AtomUI.LLMs | P1 |
| P4 | Cli 对接：manifest 读取、多镜像回退、版本解析、缓存；metadata 管线改读 manifest `summary` | AtomUICli | P1、P3 |

P2 与 P3 互相独立，可并行。各期开工前各自细化计划；P1 细节见下节，可直接进入 writing-plans。

## 4. P1 改动清单

P1 期间 `languages` 只允许包含 `defaultLanguage`（多于一种语言时报配置错误，提示多语言在后续版本支持）。

### 4.1 Config

- `LLMsGeneratorConfig`：新增 `Description`（`Dictionary<string,string>`，必填）；`CategoryOrder` 替换为
  `Categories`（`[id, {lang: title}]`）。
- `LLMsGeneratorConfigReader`：校验 `description`、分类标题覆盖 `languages`；语言必须在 `Localization` 内置表中。
- fixture 两个配置迁移：`fake-repository`（cn）、`fake-mobile-repository`（en）。

### 4.2 Versioning（新模块）

- `ProductVersion`：解析 SemVer 2.0（拒绝 `v` 前缀与 `+build`），实现优先级比较、`IsPrerelease`、`MajorMinor`。
- `VersionSelector`：latest 计算；每个 `major.minor` 最高版本。

### 4.3 Localization（新模块）

- `LLMsLanguage` 内置表：`cn`、`en` 的 index 章节标题（按章节 ID）、语义文档 H1 后缀、固定文案
  （「其他语言」「当前版本」「全量文档」「精简文档」「语义聚合」等）、生成标记、摘要元数据键。
- `LLMsControlWriter`、`LLMsSemanticWriter`、各索引 Writer 的硬编码文案全部改为查表。
- `LLMsWriterConstants.GeneratedMarker` 改为按语言取值；`LLMsVerifier` 的生成标记检查同步。

### 4.4 Catalog / Reader

- 目标路径前缀改为 `<Product>/<version>/`。
- `ControlDocReader` 读取摘要元数据键（按默认语言）；缺失或超长为源契约诊断。
- 导出来源表检查保持 `controls/<control>/index-<lang>.md` 字样（相对版本目录）。

### 4.5 Writers

| 类 | 变化 |
| --- | --- |
| `LLMsControlWriter` | 章节标题查表；输出章节集合固定 |
| `LLMsIndexWriter` | 改为版本索引：标准结构、分类 H2、带摘要链接、`## Docs`、`## Optional`；删除 `## Source Docs` |
| `LLMsAggregateWriter` | 新增 small 聚合；聚合头部 H1 + blockquote + 标记 |
| `LLMsManifestWriter`（新） | 版本级 manifest：哈希、字节数、章节（解析已生成 Markdown 的 H2 映射为章节 ID） |
| `LLMsProductEntryWriter`（新） | 扫描 `<Product>/*/manifest.json`，生成产品入口（链接加 `./<latest>/`、历史版本）与产品级 manifest |
| `LLMsRepositoryIndexWriter` | 改为扫描各产品 manifest，生成库根 `llms.txt` 与库级 manifest |
| `LLMsDocumentationWriter` | 写入范围收窄到 `<Product>/<version>/`；不可变保护 |
| `GeneratedPathRules` | `IsGeneratedPath` 以版本目录为边界 |

manifest 用 `System.Text.Json` 的 `Utf8JsonWriter` 按 schema 属性顺序显式写出、`JsonDocument` 读取（无反射序列化，AOT 友好，属性顺序与格式确定），输出格式按 manifest schema 通用规则。

### 4.6 Verification

- llms.txt 结构检查：首行 H1、blockquote、H2 下只有链接列表、无 H3+、`## Optional` 位于最后。
- 链接可达检查：相对链接目标存在；版本目录内链接不越界。
- manifest 一致性：哈希、字节数、章节与文件一致；三级 manifest 互相一致。
- `verify` 增加产品入口与库根重建结果比对。

### 4.7 Program

- 解析 `--product-version`（必填）、`--source-commit`、`--force`；
- `sourceCommit` 未传入时读取 `sourceRoot/.git` 的 HEAD（只读文件解析，不调用 git 进程），失败则省略；
- 共享编排沿用架构优化后的结构，新增版本目录已存在检查。

### 4.8 文档

正式文档已按目标契约写好（`reference/llms/` 全部、`tools/llms-generator/overview.md`、`publishing.md`）。
P1 实施时同步：`README.nuget.md` 命令用法；若实现与正式文档有出入，以修改正式文档并在本文记录为准。

## 5. P1 测试策略（TDD）

| 领域 | 用例 |
| --- | --- |
| 配置 | `description` 缺失/缺语言拒绝；分类标题缺语言拒绝；不支持的语言拒绝；P1 多语言拒绝 |
| 版本 | SemVer 解析（含预发布、拒绝 `v` 与 `+build`）；优先级排序；latest（含只有预发布）；每 minor 最高 |
| 摘要 | 缺失、超长、含链接拒绝；写入索引说明与 manifest |
| 标准一致性 | 用参考解析器正则解析所有生成 llms.txt；无 H3；`## Optional` 最后；链接全部可达 |
| 多版本 | 生成 6.1.3、6.1.4、6.2.0-beta.1：三目录并存、latest = 6.1.4、入口链接前缀正确、历史版本列表正确、重生成 6.1.4 不改 6.1.3 字节 |
| 不可变 | 已存在版本无 `--force` 失败且不改任何文件；`--force` 清理目录内 stale 后重写 |
| manifest | 哈希、字节数、章节 ID 顺序与文件一致；库级与产品级随版本与产品增量更新 |
| 确定性 | 同一输入两次生成，库内全部文件逐字节相同 |
| 本地化 | en 产品章节标题与固定文案为英文、生成标记为英文 |
| 共库隔离 | 两产品交替生成互不影响；库根索引包含两者 |
| CLI | 缺 `--product-version`、非法版本、`--force` 仅 generate 可用；`Main` 集成 |

收尾验证：全量测试；fixture 端到端 `generate`（三个版本、两个产品）→ `verify` → 篡改一个文件 verify 报 stale；
用 `pip install llms-txt` 的 `llms_txt2ctx` 对产出的 llms.txt 做一次外部解析抽查。

## 6. 跨仓库影响与后续

- **真实产品迁移**：各产品源文档需补齐 `摘要`/`Summary` 元数据，配置迁移 `description`/`categories`；
  首次发布前完成，否则源校验失败。
- **AtomUI.LLMs 初始化**（P3）：README（说明结构与消费入口）、LICENSE、`mirror-gitee.yml`、Gitee 侧仓库与 token。
- **AtomUICli**（P4）：`docs/modules/metadata/source-extraction-design.md` 与
  `docs/architecture/source-analysis-pipeline-design.md` 中「控件简介来自 `docs/AI/llms/controls/<control>/index-cn.md`」
  改为读 manifest `summary`；知识查询命令接入 [消费契约](../../reference/llms/consumer-contract.md)。

## 7. 风险

| 风险 | 缓解 |
| --- | --- |
| 正式文档先于实现，短期内与代码不一致 | 正式文档注明为 v1 目标契约；P1 完成后删除该说明 |
| 库体积随版本增长 | git 去重未变文件；必要时后续引入旧版本归档策略（不在本期） |
| 镜像同步间隙导致读到不一致 | 消费方同一查询固定镜像；sha256 校验 |
| 同版本重复触发发布 | 不可变保护使第二次失败，人工确认 |
