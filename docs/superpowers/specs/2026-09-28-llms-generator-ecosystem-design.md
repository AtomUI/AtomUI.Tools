# LLMsGenerator 生态泛化改造设计

日期：2026-09-28
状态：已批准（过程记录）
范围：`src/AtomUI.Docs.LLMsGenerator`、`tests/AtomUI.Docs.LLMsGenerator.Tests`

> 本文是设计过程记录。正式契约已迁移到 [LLMS 文档协议](../../reference/llms/overview.md)（配置 schema、
> 源文档树、目标库布局）与 [LLMS 文档生成器](../../tools/llms-generator/overview.md)（命令、模块、流程），
> 契约冲突时以正式文档为准；本文保留决策上下文与改造点清单，不再更新。

## 1. 背景与目标

当前 LLMsGenerator 的输入（源项目）与输出（生成物）都写死为 AtomUI OSS 仓库：

- 源项目根 = 进程当前工作目录（`Directory.GetCurrentDirectory()`）；
- 配置路径写死 `docs/AI/generated/llms.config.json`；
- 输出根写死 `docs/AI/generated/llms`（Verifier、Writer、AggregateWriter 多处硬编码该前缀）；
- 聚合文档标题写死 "AtomUI Desktop LLMS"，导航链接写死指向 AtomUI 文档目录；
- 包名/命名空间推断写死 `AtomUI.Desktop.Controls` 分支。

目标：LLMsGenerator 成为服务**整个 AtomUI 生态**的通用 LLM 文档生成器。调用时显式传两个参数：

1. **源项目根**（生态中某个项目的源码/文档树，如 AtomUI、AtomUI.Tools、未来的 AtomUI.Mobile……）；
2. **目标生成路径**（专门的 LLMs 库，多生态项目的生成物汇聚于此）。

## 2. CLI 契约

```text
AtomUI.Docs.LLMsGenerator <command> <sourceRoot> <targetRoot> [--config <relative-config-path>]

command: generate | verify

sourceRoot   源项目根目录（含 docs/controls 等文档树与源码）
targetRoot   目标 LLMs 库目录（不存在则自动创建）
--config     配置文件相对 sourceRoot 的路径，默认 docs/AI/generated/llms.config.json
```

示例：

```bash
dotnet run --project src/AtomUI.Docs.LLMsGenerator -- generate ~/Projects/AtomUI ~/Projects/AtomUI.LLMs
dotnet run --project src/AtomUI.Docs.LLMsGenerator -- verify  ~/Projects/AtomUI ~/Projects/AtomUI.LLMs
```

退出码约定（不变）：0 成功；1 参数错误/配置错误/校验失败（诊断输出到 stderr）。

## 3. 目标库布局（决策：按项目分子目录）

**布局基准**：每个项目的生成物目录与 AtomUIV6 现行产物 `docs/AI/generated/llms/` **完全同构**（已对照真实产物核实），泛化点只有语言后缀与标题参数化。目标库内每个生态项目占一个由 `projectId` 唯一确定的子目录，多项目互不冲突：

```text
<targetRoot>/
├── llms.txt                      # 库级聚合索引（列出各项目入口，见 §3.1）
└── <projectId>/                  # 如 AtomUI.Desktop、AtomUI.Tools.Fake……
    │                             # ↓ 以下结构 = AtomUIV6 docs/AI/generated/llms 基准
    ├── llms.txt                  # 项目索引
    ├── llms-full-cn.txt          # 全量聚合（Source: ./controls/<name>/index-cn.md 标记）
    ├── llms-semantic-cn.md       # 语义聚合（Source: ./controls/<name>/semantic-cn.md 标记）
    └── controls/<controlName>/
        ├── index-cn.md
        └── semantic-cn.md
```

项目索引 `llms.txt` 的内部结构保持基准形态不变：

```text
# <标题，config 驱动>
> 生成产物：……（生成标记，不变）
## Navigation links        → [Full CN](./llms-full-cn.txt)、[Semantic CN](./llms-semantic-cn.md)、relatedDocs 外链
## Control Docs (<LANG>)   → ### <category> 分组列出 ./controls/<name>/index-<lang>.md
## Semantic (<LANG>)       → ### <category> 分组列出 ./controls/<name>/semantic-<lang>.md
## Source Docs             → - <DisplayName>: `<sourceOverviewRelativePath>`
```

**基准产物暴露的一个问题及修正**：AtomUIV6 现行 `llms.txt` 的 Navigation links 含相对源文档树的链接 `../engineering/control-documentation-guidelines.md`——该链接在目标库布局下是死链。生成器不再写死此链接，改为输出配置 `relatedDocs` 声明的外链（绝对 URL 或调用方约定的相对路径）；缺省则 Navigation links 只保留 Full/Semantic 两个自链。

**决策与假设**：子目录名 = `config.projectId`（sanitize 为文件系统安全名）。若两个项目配了相同 projectId，后者覆盖前者的生成物，verify 时报 stale——接受此限制，不做冲突检测（YAGNI；生态内 projectId 本就应当唯一）。

**替代方案（被否）**：config 自由约定相对路径——灵活但库内布局不可预测、库级聚合难做；全平铺——控件名跨项目撞车。

### 3.1 库级聚合索引

`generate` 末尾在 `<targetRoot>/llms.txt` 生成库级导航：列出目标库下**实际存在的**各项目 `<projectId>/llms.txt` 入口（扫描而非跨次记忆，天然支持增量：项目 A 重跑不会丢项目 B 的条目）。`verify` 校验它与扫描结果一致。

### 3.2 项目内路径规则（变化点）

| 旧（写死） | 新（参数化） |
|---|---|
| `docs/AI/generated/llms/controls/<name>/index-cn.md` | `<targetRoot>/<projectId>/controls/<name>/index-<lang>.md` |
| `docs/AI/generated/llms/llms.txt` 等 | `<targetRoot>/<projectId>/llms.txt` 等 |
| Verifier 断言 `docs/AI/generated/llms/...` | 断言 `<projectId>/controls/<name>/index-<lang>.md`（相对 targetRoot 的形态） |
| 语言后缀写死 `cn` | 全部由 `config.defaultLanguage` 驱动（`index-<lang>.md`、`llms-full-<lang>.txt`、`llms-semantic-<lang>.md`） |

`-cn` 后缀形态的 stale 正则（`-[a-z][a-z]/(?:index|semantic)-...`）保留不变——它查的是生成内容里的旧语言目录形态，与新布局兼容。

## 4. 配置文件（源项目内，schemaVersion 2）

配置仍在**源项目**内（`<sourceRoot>/docs/AI/generated/llms.config.json`，文档描述自己、生成器读它）。变更：

```jsonc
{
  "schemaVersion": 2,                    // 1 → 2（新增字段 + outputRoot 语义变化）
  "projectId": "AtomUI.Desktop",         // 既是身份也决定目标子目录名
  "displayName": "AtomUI Desktop Controls",
  "defaultLanguage": "cn",
  "languages": ["cn"],
  "visibility": { ... },                 // 不变
  "controlSets": [ { ... } ],            // 不变
  "defaultPackage": "AtomUI.Desktop.Controls",       // 新增：包名推断兜底
  "defaultNamespace": "AtomUI.Desktop.Controls",     // 新增：命名空间推断兜底
  "defaultAxamlNamespace": "https://atomui.net",     // 新增：AXAML 命名空间兜底
  "relatedDocs": [ ... ]                          // 新增（可选）：index「相关文档」外链
}
```

变化点：

1. **删除 `outputRoot`**：输出位置由 CLI 的 `targetRoot` + `projectId` 决定，配置不再声明输出路径（消除两处来源的分歧）。schemaVersion 2 读到 `outputRoot` 忽略并告警。
2. **`InferPackageName` / `InferNamespace` 去写死**：改为 `defaultPackage` / `defaultNamespace`；metadata 表未声明时兜底用它们。现有 `data-grid` / `color-picker` 特殊分支迁移为源项目 metadata 表职责（AtomUI OSS 的 overview.md 本来就带显式 metadata，行为不变）。
3. **`schemaVersion` 校验**：接受 1 和 2；1 = 旧 AtomUI OSS 配置兼容模式（`outputRoot` 忽略、`defaultPackage` 缺省 `AtomUI.Desktop.Controls` 保持旧行为），2 = 新契约。生态项目逐步迁移。
4. 文档标题：`llms.txt` 的 `# <projectId> LLMS`、`llms-full-<lang>.txt` 的 `# <displayName> Full <LANG>` 等全部由 config 驱动。
5. index 中写死的 AtomUI 文档导航链接（`../engineering/control-documentation-guidelines.md`）改为 `relatedDocs` 列表（可选，缺省不输出链接节）。

## 5. 代码改造点（按文件）

| 文件 | 改造 |
|---|---|
| `Program.cs` | 参数解析改为 `<command> <sourceRoot> <targetRoot> [--config]`；repositoryRoot = sourceRoot；generate 后写库级聚合索引 |
| `Config/LLMsGeneratorConfig.cs` | 新增 `DefaultPackage`/`DefaultNamespace`/`DefaultAxamlNamespace`/`RelatedDocs`；标记 `OutputRoot` 废弃 |
| `Config/LLMsGeneratorConfigReader.cs` | schemaVersion 放宽为 1|2；v1 兼容缺省值 |
| `Catalog/ControlInventory.cs` | `BuildOutputPath` 改为 `<projectId>/controls/...`（outputRoot 参数 → projectOutputRoot 参数） |
| `Reader/ControlDocReader.cs` | `InferPackageName`/`InferNamespace`/`AxamlNamespace` 兜底改读 config（传入或注入） |
| `Writers/LLMsControlWriter.cs` | 「相关文档」节由 `relatedDocs` 驱动 |
| `Writers/LLMsIndexWriter.cs` | 标题参数化；导航链接参数化 |
| `Writers/LLMsAggregateWriter.cs` | 聚合相对路径基准改为项目子目录；标题/文件名后缀参数化 |
| `Writers/LLMsDocumentationWriter.cs` | `WriteFiles`/`PruneStaleGeneratedFiles` 的输出根改为 `<targetRoot>/<projectId>`，库级 prune 范围不变 |
| 新增 `Writers/LLMsRepositoryIndexWriter` | 生成 `<targetRoot>/llms.txt` 库级聚合（扫描现有项目） |
| `Verification/LLMsVerifier.cs` | 路径断言改为 `<projectId>/controls/<name>/index-<lang>.md` 形态；`VerifyGeneratedFiles` 接收 targetRoot；stale 扫描范围 = 项目子目录 + 库级索引 |
| `Program.cs` usage 文案 | 更新为新 CLI 契约 |

**不变的资产**：Markdown 解析、Gallery 读取、ControlTheme/Composition 读取、语义表解析——它们只依赖源项目文档树内部约定（`docs/controls/<category>/<name>/`、`Themes/*.axaml`、`ShowCaseItem` 等），这些是生态项目遵循的**源文档契约**，不随目标库变化。生态项目接入的门槛就是按该契约组织文档树（已由 config 的 `docsRoot`/`galleryRoot`/`sourceRoots` 参数化）。

## 6. 错误处理

1. `sourceRoot` 不存在或配置缺失 → 报错退出 1，信息含期望路径。
2. `targetRoot` 不存在 → 自动创建（含 `<projectId>` 子目录）。
3. `generate` 前 prune 仅限 `<targetRoot>/<projectId>` 下的本项目 stale 文件（绝不碰其他项目子目录）；库级索引整体重写。
4. `verify` 对库级索引与项目内文件一并校验；缺文件/stale/内容违规都出诊断。

## 7. 测试策略（合成 fixture，延续现方案）

1. **现有 fixture 改造**：`FixtureRepository` 增加 targetRoot 概念（temp 目录）；配置迁移 schemaVersion 2（去掉 outputRoot、补 defaultPackage 等）。
2. **新增双项目 fixture**：两个 mock 生态项目（复用 fake-repository + 新增第二个简化项目）生成到**同一 targetRoot**，断言互不覆盖、库级索引同时列出两者。
3. **参数化断言**：输出路径断言从 `docs/AI/generated/llms/...` 改为 `<targetRoot>/<projectId>/...`；语言后缀改由 defaultLanguage 驱动的断言（fixture 用 `cn`，另加一个小 fixture 用 `en` 验证不写死）。
4. **v1 兼容测试**：schemaVersion 1 配置照常可读（默认值行为）。
5. CLI 层：`Main` 参数解析错误路径（缺参数、未知 command）有测试。
6. **基准对齐断言**：项目索引 `llms.txt` 的节结构（Navigation links / Control Docs 分组 / Semantic 分组 / Source Docs）、聚合文件的 `Source:` 标记形态与 AtomUIV6 基准产物逐节一致；断言 Navigation links 中**不存在** `../engineering/` 形态的源文档树相对死链。

## 8. 迁移与兼容

- AtomUI OSS 仓库的 `llms.config.json` 保持 schemaVersion 1 即可继续工作（输出改到 targetRoot 由调用方传入）；待其配置迁移 v2 后删除兼容分支。
- AtomUI OSS 侧 CI 若引用旧的「生成物在 docs/AI/generated/llms」约定，需同步改为向 LLMs 库输出——属源项目侧改动，不在本仓库范围。

## 9. 明确不做（YAGNI）

1. projectId 冲突检测（§3 假设）；
2. 目标库 git 管理/版本化（库由使用方自理）；
3. 多语言并行生成（`languages` 列表仍只按 defaultLanguage 生成；多语言是后续独立需求）；
4. dotnet tool 打包发布（后续按工程规范 §10 单独走）。
