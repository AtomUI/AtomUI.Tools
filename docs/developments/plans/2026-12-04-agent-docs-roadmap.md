# Agent 文档工具链开发路线（V0、M0–M8）

> 本文是路线图：把 [Agent 文档工具链架构](../../tools/architecture.md)「现状与迁移」落为可执行的里程碑。每个里程碑在开工前
> 有一份独立的详细实施计划（逐任务、TDD、带测试名与签名）。已写好的详细计划：
> [M0 工程地基](2026-12-04-m0-engineering-foundation.md)、[M1 知识模型对齐](2026-12-04-m1-knowledge-model-alignment.md)、
> [M2 抽取宿主迁移](2026-12-05-m2-extraction-host-migration.md)、
> [M3 主题体系抽取](2026-12-05-m3-theme-knowledge-extraction.md)、
> [M4 产品知识包合并](2026-12-05-m4-knowledge-bundle-merge.md)、
> [M5 渲染与发布](2026-12-05-m5-rendering-and-publishing.md)、
> [M6 Token 快照计算](2026-12-05-m6-token-snapshot-calculation.md)、
> [M7 发布流水线](2026-12-05-m7-publishing-pipeline.md)、
> [R1 预览发布](2026-12-05-r1-preview-release.md)。M8 的详细计划在开工前按本路线图编写。

**Spec：** `docs/tools/architecture.md`；正式契约：`docs/reference/agent-docs/`（`conformance.md`、`knowledge-model.md`、
`knowledge-schema.md`、`bundle-schema.md`、`theme-contract.md`、`narrative-contract.md`、`page-template.md`、`validation.md`、
`llms-exports.md`、`code-conventions.md`）与 `docs/reference/llms/`（`repository-layout.md`、`manifest-schema.md`、
`consumer-contract.md`）；发布：`docs/tools/agent-docs/publishing.md`。

## 全局约束（所有里程碑）

- 执行期间不做任何写 git 的操作；每个里程碑完成后统一交用户审查与提交。每个任务以「构建 0 警告 + 相关测试全绿」收尾。
- TDD：先写失败测试，再实现。测试栈 xUnit v3 + Shouldly；测试命令 `dotnet test tests/<Project>/<Project>.csproj --framework net10.0`。
- 代码与测试中不出现任何生态项目的类型名、命名空间或路径（架构原则 1）；测试用合成 fixture。
- **不干扰生态项目的编译**：本仓库不向产品分发任何 Source Generator、Analyzer、MSBuild 属性或构建目标；抽取、校验、合并、渲染
  全部在 `atomui-agent-docs` 进程中进行。交给产品的包只有只含编译期特性的 `AtomUI.Tools.Agent.Annotations`。
- 契约以 Reference 为准；实现中发现契约缺陷时先改文档、再改代码，不在代码里偏离契约。
- 包均未发布，不保留兼容层：模型或命令变化直接替换旧实现。

## 里程碑总览

- 抽取与发布主线为 `V0 + M1 → M2 → M4 → M5 → M7 → R1 → M8`。M2 后可并行开展 M3、M4 和 M6。M3 的主题抽取为 M8 提供输入，M6 的 Token 快照命令为 M5 的含 Token 联调和 M7 发布演练提供输入。
- V0、M0 和 M1 可同时开始。M0 Task 1 和 M1 Task 8 的产物在 AOT 冒烟处汇合，候选结果计入 R1 放行。
- R1（preview 发布）：`AtomUI.Tools.Agent.Annotations`、`AtomUI.Tools.Agent.Knowledge` 与工具 `AtomUI.Tools.Agent.Docs`。
  放行需有同一候选的 M0/M1 AOT、M7 含 Token 发布演练、NuGet 无推送演练与正式发布确认。见 [R1 实施计划](2026-12-05-r1-preview-release.md)。Annotations 可按独立单包门槛先发。

## V0 验证工具侧加载

**目标：** 在真实产品上确认「工具进程加载产品项目并抽取」可行，结论写回架构文档；不可行的部分在动工前调整方案。
**前置输入：** 可读的真实 AtomUI 检出、产品使用的 SDK、目标项目与构建配置，以及相同配置下的旧宿主比对基线。记录源码提交和工作区状态。**详细计划：** 本节即计划（一次性验证，代码不进入仓库主线）。

| 验证项 | 做法 | 通过标准 |
| --- | --- | --- |
| 加载 | 用 MSBuildLocator + MSBuildWorkspace 加载 AtomUI 的控件项目（指定目标框架） | 无加载失败诊断；引用与真实构建一致 |
| 生成类型可见 | 在得到的 `Compilation` 中查找由产品 Source Generator 产出的类型（Token 引用标记扩展及其枚举、Semantic Part 样式类型） | 全部可解析 |
| 声明可见 | 让产品项目从磁盘编译 `Properties/LLMsExports.cs`，通过项目引用的 Annotations 包绑定声明，再追加预处理符号 `ATOMUI_AGENT_KNOWLEDGE` 检查 `Assembly.GetAttributes()` | 声明绑定到实际产品类型，抽取结果包含对应组件。产品未常设接入时，可用同一路径的临时项目声明和本地包完成验证 |
| 文档 | 源码符号与 Avalonia 引用符号的 `GetDocumentationCommentXml()` | 均非空（后者在 `.xml` 存在时） |
| 现有抽取逻辑 | 在同一份完整 `Compilation` 上对照现有贡献者和旧生成器，再与旧宿主可见输入比较 | 同一输入的清单逐字节一致。旧宿主输入的预期差异须逐项对应到实际公开契约，复验确认没有其他差异 |
| 耗时与内存 | 记录加载与语义分析时间、峰值内存 | 记录数值，作为流水线超时与后续优化的依据 |

**退出标准：** 六项结论与数据写入[抽取工具文档](../../tools/agent-docs/extraction.md#v0-真实产品验证)。失败、未覆盖和仅通过内存探针验证的场景分别记录。任一通过条件未满足时，M2 使用对应的诊断和复验结果作为放行证据。

**2026-12-05 状态：** V0 通过。真实磁盘声明和生成命名空间均已复验。见[实测记录](../../tools/agent-docs/extraction.md#v0-真实产品验证)。

## M0 工程地基

**目标：** 仓库具备 CI、受影响验证、打包脚本，Knowledge 包的 net10.0 目标 AOT/裁剪兼容。
**依赖：** 无。 **详细计划：** [2026-12-04-m0-engineering-foundation.md](2026-12-04-m0-engineering-foundation.md)

| 任务 | 文件 | 验收 |
| --- | --- | --- |
| Knowledge AOT/裁剪兼容 | `src/AtomUI.Tools.Agent.Knowledge/*.csproj`、`build/ProjectDefaults.props` | Release 构建开启 trim/AOT 分析器后 0 警告 |
| 受影响验证（照搬 AtomUI：Python 入口 + 可单测的规划器） | `scripts/verification/test.py`、`scripts/verification/affected/*` | 典型 diff（单项目、构建文件、纯文档、删除项目）得到预期项目集与 JSON 报告 |
| CI workflow | `.github/workflows/verify.yml` | PR 跑受影响验证，`workflow_dispatch` 跑全量 |
| 打包脚本与工程文档 | `scripts/Build-NuGetPackages.ps1`、`docs/engineering/workflows/affected-verification.md`、工程规范 §7 §10 | 打包产出全部可打包项目；工程规范不再有「待建」 |

**退出标准：** CI 在 PR 上运行并通过；`Build-NuGetPackages.ps1` 产出所有包。

## M1 知识模型对齐

**目标：** Knowledge 包的模型与读写器逐字符合知识清单 schema、产品知识包 schema 与 `token-values.json` 格式。
**依赖：** 无（与 M0 并行）。 **详细计划：** [2026-12-04-m1-knowledge-model-alignment.md](2026-12-04-m1-knowledge-model-alignment.md)

| 任务 | 验收 |
| --- | --- |
| JSON 写出器抽取为共享的内部组件，支持缩进与紧凑两种模式 | 现有知识清单输出逐字节不变 |
| 知识清单模型：新增 `standard`、`controlTokens.id`、`abstractTemplate`；删除 `tokenAlgorithms`、Token `expression`/`values` | schema 示例往返一致 |
| 知识清单扩展：`extensions`、`extensionDescriptors` | 无扩展时省略；有扩展时往返一致 |
| `token-values.json` 模型、写出、读取与结构校验 | 主题知识契约示例往返；四类结构错误各有诊断 |
| 产品知识包模型与紧凑写出、读取：来源、产品、程序集、依赖、本地化文本 | schema 示例往返；未知 `schemaVersion` 拒绝 |
| 知识包条目：组件、成员、数据类型、枚举、Token 取值、叙述 | schema 示例往返 |
| 知识包附属部分：取值组合、外部取值、外部类型、指南、规则、示例、扩展 | schema 示例往返 |
| 知识包结构校验器 | schema「结构校验」五条各有失败用例 |

**退出标准：** Knowledge 测试全绿；SourceGeneration 测试随模型调整后全绿。

**2026-12-05 状态：** M1 通过。全解决方案 349 项测试通过，三种格式的原生 AOT 冒烟通过。见 [M1 执行与验收](2026-12-04-m1-knowledge-model-alignment.md#2026-12-05-执行与验收)。

## M2 抽取宿主迁移

**目标：** 抽取从产品编译内的 Source Generator 迁到工具进程；产品不再引用任何抽取组件。
**依赖：** V0、M1，均已通过验收。**详细计划：** [M2 抽取宿主迁移](2026-12-05-m2-extraction-host-migration.md)，实施前按计划固定输入和验收判据。

| 任务 | 文件 | 验收测试 |
| --- | --- | --- |
| 建立工具项目与子命令骨架；迁入 `i18n sync/check`；删除 `AtomUI.Tools.Agent.Export` | 新项目 `src/AtomUI.Tools.Agent.Docs`（`Program.cs`、`Commands/*`、`I18n/*`） | `ProgramTests`：子命令与参数错误退出码；迁移后的 i18n 测试全绿 |
| `AtomUI.Tools.Agent.SourceGeneration` 改造为 `AtomUI.Tools.Agent.Extraction`：保留贡献者、符号解析、规范检查逻辑；删除生成器宿主、`ManifestSourceWriter`、buildTransitive props/targets、引用文档收集 | `src/AtomUI.Tools.Agent.Extraction` | 现有贡献者与规则测试迁移后全绿（测试直接在 `Compilation` 上运行） |
| 规范检查从 Analyzer 改为抽取期执行，支持 `ruleSeverity` | `Extraction/Rules/*` | `RuleTests`：001–012 各自的报告与不报告用例；严重性映射 |
| `agent.config.json` 读取与校验（含 `projects`、`targetFramework`、`ignoredAssemblies`、`ruleSeverity`、`extractionPlugins`、多产品与别名） | `Docs/Input/AgentConfigReader.cs` | `AgentConfigReaderTests` |
| 项目加载：MSBuildWorkspace、目标框架选择、追加 `ATOMUI_AGENT_KNOWLEDGE`、加载失败即错误 | `Docs/Extract/ProjectLoader.cs` | `ProjectLoaderTests`：fixture 解决方案（含一个自带 Source Generator 的项目）加载成功且生成类型可见；损坏项目报错 |
| `extract` 子命令：按产品归属抽取、写出知识清单、退出码 | `Docs/Commands/ExtractCommand.cs` | `ExtractCommandTests`：fixture 仓库端到端，输出逐字节确定 |
| 抽取插件加载 | `Docs/Extract/PluginLoader.cs` | `PluginLoaderTests`：插件写入 `extensions` 与描述 |
| 目标框架收敛：抽取不再运行在分析器宿主中，`Extraction` 与 `Knowledge` 只保留 net10.0；`Annotations` 因被产品项目引用，保留 netstandard2.0 | 各 csproj | 全仓构建与测试全绿；AOT 冒烟通过 |
| 守护测试：本仓库任何包都不含 `analyzers/`、`build/`、`buildTransitive/` 资产 | `tests/.../PackageLayoutTests.cs` | 打包后断言 Annotations 包只含 `lib/` |

**退出标准：** fixture 仓库只引用 Annotations。同一完整编译的抽取结果与迁移前算法逐字节一致，并通过回归用例验证生成的公开 XML 命名空间映射进入知识清单。仓库完成旧 Source Generator、Analyzer 与 buildTransitive 资产的移除。

**2026-12-05 状态：** M2 通过。337 项测试通过，候选包已在 SDK 11 真实产品上复验，NativeAOT 冒烟通过。M3、M4、M6 的仓库内前置已满足，可按各自范围推进。见 [M2 执行与验收](2026-12-05-m2-extraction-host-migration.md#2026-12-05-执行与验收)。

## M3 主题体系抽取

**目标：** 按主题知识契约抽取 K16 主题来源、K24、K25 静态部分、K28；新增规则 013–016。
**依赖：** M2。 **详细计划：** [M3 主题体系抽取](2026-12-05-m3-theme-knowledge-extraction.md)。

| 任务 | 文件（`src/AtomUI.Tools.Agent.Extraction`） | 验收测试 |
| --- | --- | --- |
| 主题角色映射读取：从编译与引用程序集读取 `AtomUIAgent.Theme.*` `AssemblyMetadata`，解析为角色类型 | `Symbols/ThemeContract.cs` | `ThemeContractTests`：映射在本程序集、在引用程序集、缺 `ContractVersion`、版本不受支持、值无法解析 |
| Semantic Part 抽取（含定制入口类型 `<组件名><部件名>Style`） | `Contributors/SemanticPartContributor.cs` | `SemanticPartKnowledgeTests`：同名属性映射、枚举成员名到输出值、无 Style 类型时省略、Style 类型由 fixture 生成器产出时可见 |
| 组件 Token 集与全局 Token 抽取（基类链止于 `TokenRootType`、层级枚举、`<X>Token`↔组件、`<X>TokenResourceExtension` 的引用枚举写入 `kindType`） | `Contributors/TokenContributor.cs` | `TokenKnowledgeTests`：继承链收集、孤立 Token 集、引用枚举同时含全局与组件 Token |
| 主题 AXAML 读取与 K16/K28：`ControlTheme`、直接 `Setter`、`^[Property=Value]` 条件、Token 引用、模板树与截断；输入取自 `themeFiles` | `Themes/AxamlThemeReader.cs`、`Contributors/ThemeDefaultsContributor.cs`、`Contributors/AbstractTemplateContributor.cs` | `ThemeDefaultsKnowledgeTests`、`AbstractTemplateKnowledgeTests` |
| 规则 013–016 | `Rules/ThemeContractRules.cs`、`Rules/TokenSetRules.cs` | `RuleTests`：四条规则各自的报告与不报告用例 |

**退出标准：** 合成主题体系 fixture（主题类型由 fixture 生成器产出）的知识清单与 schema 示例结构一致；代码中无生态项目名称（以测试 grep 守护）。

**2026-12-05 状态：** M3 通过。366 项测试及含独立 Token 集的原生往返通过。M8 的主题抽取前置已满足。见 [M3 执行与验收](2026-12-05-m3-theme-knowledge-extraction.md#2026-12-05-执行与验收)。

## M4 合并阶段

**目标：** 实现合并阶段（Input 层），产出产品知识包。
**依赖：** M1、M2，以及 M3 已验收的静态主题清单。**详细计划：** [M4 产品知识包合并](2026-12-05-m4-knowledge-bundle-merge.md)。

| 任务 | 文件（`src/AtomUI.Tools.Agent.Docs`） | 验收测试（`tests/AtomUI.Tools.Agent.Docs.Tests`） |
| --- | --- | --- |
| 知识清单归属、库只读访问和依赖版本选择 | `Input/Merge/ProductPartition.cs`、`LibraryReader.cs`、`MergeTopology.cs` | `KnowledgeBundleCommandTests` 的分区、依赖和库完整性用例 |
| 叙述、指南、规则、引用、示例与译文 | `Input/Merge/NarrativeMerge.cs`、`NarrativeReferences.cs`、`ExampleReader.cs`、`TranslationMerger.cs` | L1–L3 与输入错误用例 |
| 历史基准、`since`、孤立 Token 集及按产品的快照 | `Input/Merge/SinceCalculator.cs`、`TokenSnapshotMerger.cs` | 历史、归属、快照及 v1 读写用例 |
| 组装、输出和稀疏检出规划 | `Input/Merge/BundleBuilder.cs`、`Commands/BundleCommand.cs`、`Commands/PlanCommand.cs` | 两个产品各在完整与稀疏输入生成两次，逐字节一致 |

**退出标准：** 对同一库快照执行完整与稀疏流程，生成两份通过结构校验的知识包，且每个产品的输出逐字节一致。

**2026-12-05 状态**　M4 通过。两个产品各 4 次生成的知识包分别逐字节一致，404 项全量测试和 macOS arm64 NativeAOT
冒烟通过。M5 可以启动无 Token 的渲染与发布，含 Token 的端到端联调依赖 M6。见
[M4 执行与验收](2026-12-05-m4-knowledge-bundle-merge.md#2026-12-05-执行与验收)。

## M5 渲染与发布

**目标：** 从知识包渲染全部页面并发布到 Agent 文档库；删除 P1 生成器。
**依赖：** M4 已验收。先验证无 Token 的渲染与发布，并用已构造的知识包独立验收 Token 页面。含 Token 的 `run` 联调消费 M6 的 `tokens` 命令及带来源校验的快照。**详细计划：** [M5 渲染与发布](2026-12-05-m5-rendering-and-publishing.md)。

| 任务 | 当前交付 | 验收 |
| --- | --- | --- |
| 页面、索引、聚合与三级 manifest | `Render/`、`Publish/LibraryManifests.cs` | 双语及语言回退，页面和 manifest 同源，离线解析测试 |
| 发布、重渲染、强制重建、本地版本文件输出 | `Publish/`、`PublicationCommand` | 原包字节保持、原源提交重新抽取、两处提交失败均回滚 |
| 完整与稀疏发布、无 Token 双仓 `run` | `plan --publish`、`generate`、`verify`、`run` | 17 个变更文件逐字节一致，触发第二个产品失败时整批无写入 |
| P1 退役 | 统一工具和现行文档入口 | 302 项回归及候选工具包命令通过 |
| 含 Token 的端到端 `run` | M5-13 | 双产品发布、坏快照整批回滚及同源强制重建均通过 |

**2026-12-05 状态**　M5 无 Token 主线通过，P1 已退役。M5-13 也已通过，M7 完整发布演练可启动。见
[M5-13 执行与验收](2026-12-05-m5-rendering-and-publishing.md#m5-13-执行与验收)。

## M6 Token 计算

**目标：** 从经过来源核验的常规构建产物发现快照入口，在独立进程按产品计算并写出 `<work-dir>/tokens/<Product>/token-values.json`。
**依赖：** M1 快照模型、M2 抽取、M3 主题契约、M4 产品归属和合并。**详细计划：** [M6 Token 快照计算](2026-12-05-m6-token-snapshot-calculation.md)。

| 任务 | 交付物 | 验收 |
| --- | --- | --- |
| M6-01 至 03 接口、抽取身份与构建凭据 | 共同解析的实际源提交、TFM、配置和运行时输入摘要 | 同次构建通过，旧 DLL、目标框架和配置错配分别在执行前拒绝 |
| M6-04 至 05 入口发现和执行 | 只读元数据定位、可独立失败的逐产品 worker | 本地和依赖入口、合规与歧义、独立进程、依赖错误和超时 |
| M6-06 至 08 校验、输出与候选验收 | v1 快照、外置来源凭据与真实 CLI 验收 | 两产品不串值、重复生成字节一致、无效快照整批回滚、M4 可消费 |

**2026-12-05 状态**　M6 通过。真实编译的两份快照重复生成字节一致，旧 DLL、TFM 与配置错配均拒绝，305 项测试通过。
M5-13 已完成，M7 完整演练可启动。真实 AtomUI.Core 入口随 S4 接入。见 [M6 执行与验收](2026-12-05-m6-token-snapshot-calculation.md#2026-12-05-执行与验收)。

## M7 发布流水线

**目标：** 生态项目可以用一个 workflow 发布到 Agent 文档库；本仓库包可以手动发布到 nuget.org。
**依赖：** M5 的发布命令和 M6 的 Token 快照命令。骨架与无 Token 演练可提前推进。完整演练消费已通过 M6 和 M5-13 的同一候选。**详细计划：** [M7 发布流水线](2026-12-05-m7-publishing-pipeline.md)。

| 任务 | 文件 | 验收 |
| --- | --- | --- |
| composite action `agent-docs-build`（常规构建、`extract`、`tokens`；不向构建追加任何属性） | `.github/actions/agent-docs-build/action.yml` | fixture 产品仓库上产出知识清单与 `token-values.json` |
| composite action `agent-docs-publish`（两阶段稀疏检出、`plan`、generate、verify、提交、重试） | `.github/actions/agent-docs-publish/action.yml` | 对测试库演练成功；稀疏检出与完整检出生成一致；记录库输入提交；并发推送冲突时在新库快照上重算并重新校验 |
| 可复用 workflow（输入含 `ref`，支持手动触发与历史补发）与 `agent-docs/v<major>` 标签发布 | `.github/workflows/publish-agent-docs.yml`、`.github/workflows/release-agent-docs-workflow.yml` | 以标签引用调用成功；指定历史 tag 时 `sourceCommit` 等于实际检出的产品 HEAD；旧 tag 缺必要声明时给出可定位诊断 |
| NuGet 发布 workflow（`workflow_dispatch`、显式发布开关） | `.github/workflows/publish-nuget.yml` | 演练模式只打包不推送 |

**退出标准：** 同一候选完成含 Token 测试库发布、历史补发、完整/稀疏字节对照及跨写者冲突恢复。NuGet 无推送演练通过。正式预览发布按 [R1 放行条件](2026-12-05-m7-publishing-pipeline.md#r1-放行条件)单独签收。

**2026-12-05 状态**　公开 GitHub 测试库、历史补发、完整/稀疏字节对照、非快进重试和 NuGet 无推送验收均通过。
R1 仍待最终 preview 候选验收及正式发布授权。见 [M7 执行与验收](2026-12-05-m7-publishing-pipeline.md#2026-12-05-执行与验收)。

## R1 预览发布

**目标：** 在 NuGet.org 首发 Annotations、Knowledge、Docs 三个预览包，分发同源的 workflow 预览精确标签并验收公开消费。
**确认版本：** `1.0.0-preview.1`，只发布精确标签 `agent-docs/v1.0.0-preview.1`。**详细计划：** [R1 预览发布](2026-12-05-r1-preview-release.md)。

**2026-12-05 状态：** R1 预览标签入口、本地候选包、NativeAOT 与 NuGet 无推送验收通过。正式放行待固化干净候选提交并取得正式发布授权。[R1 本地候选验收](2026-12-05-r1-preview-release.md#2026-12-05-本地候选验收)

## M8 首个产品试点

**目标：** AtomUI 以 L1 发布到 AtomUI.AgentDocs，跑通端到端。
**依赖：** M2–M7；AtomUI 侧 S4/S6（主题角色映射、Token 快照入口、`LLMsExports.cs`、`agent.config.json`）。AtomUI 的构建配置不做任何改动。

| 任务 | 归属 | 验收 |
| --- | --- | --- |
| AtomUI 声明映射、快照入口、导出声明、产品划分 | AtomUI 仓库 | `extract` 的 013–016 诊断为零；从试点选定的真实控件核对语义部件、组件 Token、引用入口及快照值进入相应产物 |
| 修复试点暴露的工具问题 | 本仓库 | 回归测试覆盖每个问题 |
| AtomUI 以 L1 发布 | AtomUI workflow | AtomUI.AgentDocs 出现产品版本目录，`verify` 通过 |

**之后：** S8 任务评测集（`eval/agent-docs/`）、AtomUI.Cli 接入知识包（CLI 仓库）、design.md 渲染、包内文档发布、AtomUI 逐步提升到 L2/L3。

## 开工前需要决定

| 事项 | 影响 |
| --- | --- |
| 确认 `1.0.0-preview.1` 的干净候选提交与正式发布授权 | R1 |
| 远端是否补建 `main` 作为 PR 目标与默认分支（当前远端只有 `release/1.0`） | M0 的 CI 触发分支 |
| 组织级推送凭据用 GitHub App 还是 fine-grained token（需组织管理员） | M7 |
| 执行方式：在当前分支顺序执行，还是每个里程碑一个分支或 worktree | 全部 |
