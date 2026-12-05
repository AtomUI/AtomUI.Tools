# Agent 文档工具链开发路线（V0、M0–M8）

> 本文是路线图：把 [Agent 文档工具链架构](../../tools/architecture.md)「现状与迁移」落为可执行的里程碑。每个里程碑在开工前
> 有一份独立的详细实施计划（逐任务、TDD、带测试名与签名）。已写好的详细计划：
> [M0 工程地基](2026-12-04-m0-engineering-foundation.md)、[M1 知识模型对齐](2026-12-04-m1-knowledge-model-alignment.md)。
> M2 起的详细计划依赖 V0 的验证结论与 M1 定下的模型接口，在各自开工前按本文的任务分解编写。

**Spec：** `docs/tools/architecture.md`；正式契约：`docs/reference/agent-docs/`（`conformance.md`、`knowledge-model.md`、
`knowledge-schema.md`、`bundle-schema.md`、`theme-contract.md`、`narrative-contract.md`、`page-template.md`、`validation.md`、
`llms-exports.md`、`code-conventions.md`）与 `docs/reference/llms/`（`repository-layout.md`、`manifest-schema.md`、
`consumer-contract.md`）；发布：`docs/tools/llms-generator/publishing.md`。

## 全局约束（所有里程碑）

- 执行期间不做任何写 git 的操作；每个里程碑完成后统一交用户审查与提交。每个任务以「构建 0 警告 + 相关测试全绿」收尾。
- TDD：先写失败测试，再实现。测试栈 xUnit v3 + Shouldly；测试命令 `dotnet test tests/<Project>/<Project>.csproj --framework net10.0`。
- 代码与测试中不出现任何生态项目的类型名、命名空间或路径（架构原则 1）；测试用合成 fixture。
- **不干扰生态项目的编译**：本仓库不向产品分发任何 Source Generator、Analyzer、MSBuild 属性或构建目标；抽取、校验、合并、渲染
  全部在 `atomui-agent-docs` 进程中进行。交给产品的包只有只含编译期特性的 `AtomUI.Tools.Agent.Annotations`。
- 契约以 Reference 为准；实现中发现契约缺陷时先改文档、再改代码，不在代码里偏离契约。
- 包均未发布，不保留兼容层：模型或命令变化直接替换旧实现。

## 里程碑总览

```text
V0 验证工具侧加载 ─┐
M0 工程地基 ───────┤
M1 知识模型对齐 ───┼─ M2 抽取宿主迁移 ─ M3 主题体系抽取 ─┐
                   ├─ M6 Token 计算 ────────────────────┤
                   └─ M4 合并阶段 ─ M5 渲染与发布 ─ M7 发布流水线 ─ R1 preview 发布 ─ M8 首个产品试点
```

- 关键路径：V0 → M2 → M4 → M5 → M7 → M8；M1 是 M2、M4、M6 的共同前提。
- V0、M0、M1 可同时开始；M3、M6 与 M4 并行。
- R1（preview 发布）：`AtomUI.Tools.Agent.Annotations`、`AtomUI.Tools.Agent.Knowledge` 与工具 `AtomUI.Tools.Agent.Docs`。
  Annotations 没有抽取依赖，可以在 M1 之后单独先发，供 AtomUI 提前编写导出声明与主题角色映射。

## V0 验证工具侧加载

**目标：** 在真实产品上确认「工具进程加载产品项目并抽取」可行，结论写回架构文档；不可行的部分在动工前调整方案。
**依赖：** 无。 **详细计划：** 本节即计划（一次性验证，代码不进入仓库主线）。

| 验证项 | 做法 | 通过标准 |
| --- | --- | --- |
| 加载 | 用 MSBuildLocator + MSBuildWorkspace 加载 AtomUI 的控件项目（指定目标框架） | 无加载失败诊断；引用与真实构建一致 |
| 生成类型可见 | 在得到的 `Compilation` 中查找由产品 Source Generator 产出的类型（Token 引用标记扩展及其枚举、Semantic Part 样式类型） | 全部可解析 |
| 声明可见 | 追加预处理符号 `ATOMUI_AGENT_KNOWLEDGE` 后，程序集级声明特性出现在 `Assembly.GetAttributes()` 中 | 可见 |
| 文档 | 源码符号与 Avalonia 引用符号的 `GetDocumentationCommentXml()` | 均非空（后者在 `.xml` 存在时） |
| 现有抽取逻辑 | 把现有贡献者直接跑在该 `Compilation` 上 | 产出知识清单，与生成器宿主下的结果一致 |
| 耗时与内存 | 记录加载与语义分析时间、峰值内存 | 记录数值，作为流水线超时与后续优化的依据 |

**退出标准：** 六项结论与数据写入 `docs/tools/agent-knowledge/overview.md`；任一项不通过时先修订架构再继续。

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

## M2 抽取宿主迁移

**目标：** 抽取从产品编译内的 Source Generator 迁到工具进程；产品不再引用任何抽取组件。
**依赖：** V0、M1。 **详细计划：** 开工前编写。

| 任务 | 文件 | 验收测试 |
| --- | --- | --- |
| 建立工具项目与子命令骨架；迁入 `i18n sync/check`；删除 `AtomUI.Tools.Agent.Export` | 新项目 `src/AtomUI.Tools.Agent.Docs`（`Program.cs`、`Commands/*`、`I18n/*`） | `ProgramTests`：子命令与参数错误退出码；迁移后的 i18n 测试全绿 |
| `AtomUI.Tools.Agent.SourceGeneration` 改造为 `AtomUI.Tools.Agent.Extraction`：保留贡献者、符号解析、规范检查逻辑；删除生成器宿主、`ManifestSourceWriter`、buildTransitive props/targets、引用文档收集 | `src/AtomUI.Tools.Agent.Extraction` | 现有贡献者与规则测试迁移后全绿（测试直接在 `Compilation` 上运行） |
| 规范检查从 Analyzer 改为抽取期执行，支持 `ruleSeverity` | `Extraction/Rules/*` | `RuleTests`：001–012 各自的报告与不报告用例；严重性映射 |
| `agent.config.json` 读取与校验（含 `projects`、`targetFramework`、`ignoredAssemblies`、`ruleSeverity`、`extractionPlugins`、多产品与别名） | `Docs/Input/AgentConfigReader.cs` | `AgentConfigReaderTests` |
| 项目加载：MSBuildWorkspace、目标框架选择、追加 `ATOMUI_AGENT_KNOWLEDGE`、加载失败即错误 | `Docs/Extract/ProjectLoader.cs` | `ProjectLoaderTests`：fixture 解决方案（含一个自带 Source Generator 的项目）加载成功且生成类型可见；损坏项目报错 |
| `extract` 子命令：按产品归属抽取、写出知识清单、退出码 | `Docs/Commands/ExtractCommand.cs` | `ExtractCommandTests`：fixture 仓库端到端，输出逐字节确定 |
| 抽取插件加载 | `Docs/Extract/PluginLoader.cs` | `PluginLoaderTests`：插件写入 `extensions` 与描述 |
| 守护测试：本仓库任何包都不含 `analyzers/`、`build/`、`buildTransitive/` 资产 | `tests/.../PackageLayoutTests.cs` | 打包后断言 Annotations 包只含 `lib/` |

**退出标准：** fixture 仓库只引用 Annotations，`atomui-agent-docs extract` 产出与迁移前一致的知识清单；仓库中不再有 Source Generator、Analyzer 与 buildTransitive 资产。

## M3 主题体系抽取

**目标：** 按主题知识契约抽取 K16 主题来源、K24、K25 静态部分、K28；新增规则 013–016。
**依赖：** M2。 **详细计划：** 开工前编写。

| 任务 | 文件（`src/AtomUI.Tools.Agent.Extraction`） | 验收测试 |
| --- | --- | --- |
| 主题角色映射读取：从编译与引用程序集读取 `AtomUIAgent.Theme.*` `AssemblyMetadata`，解析为角色类型 | `Symbols/ThemeContract.cs` | `ThemeContractTests`：映射在本程序集、在引用程序集、缺 `ContractVersion`、版本不受支持、值无法解析 |
| Semantic Part 抽取（含定制入口类型 `<组件名><部件名>Style`） | `Contributors/SemanticPartContributor.cs` | `SemanticPartKnowledgeTests`：同名属性映射、枚举成员名到输出值、无 Style 类型时省略、Style 类型由 fixture 生成器产出时可见 |
| 组件 Token 集与全局 Token 抽取（基类链止于 `TokenRootType`、层级枚举、`<X>Token`↔组件、`<X>TokenResourceExtension` 的引用枚举写入 `kindType`） | `Contributors/TokenContributor.cs` | `TokenKnowledgeTests`：继承链收集、孤立 Token 集、引用枚举同时含全局与组件 Token |
| 主题 AXAML 读取与 K16/K28：`ControlTheme`、直接 `Setter`、`^[Property=Value]` 条件、Token 引用、模板树与截断；输入取自 `themeFiles` | `Themes/AxamlThemeReader.cs`、`Contributors/ThemeDefaultsContributor.cs`、`Contributors/AbstractTemplateContributor.cs` | `ThemeDefaultsKnowledgeTests`、`AbstractTemplateKnowledgeTests` |
| 规则 013–016 | `Rules/ThemeContractRules.cs`、`Rules/TokenSetRules.cs` | `RuleTests`：四条规则各自的报告与不报告用例 |

**退出标准：** 合成主题体系 fixture（主题类型由 fixture 生成器产出）的知识清单与 schema 示例结构一致；代码中无生态项目名称（以测试 grep 守护）。

## M4 合并阶段

**目标：** 实现合并阶段（Input 层），产出产品知识包。
**依赖：** M1、M2（工具骨架与 `agent.config.json` 读取）。 **详细计划：** 开工前编写。

| 任务 | 文件（`src/AtomUI.Tools.Agent.Docs`） | 验收测试（`tests/AtomUI.Tools.Agent.Docs.Tests`） |
| --- | --- | --- |
| 知识清单收集与产品划分（程序集归属、`ignoredAssemblies`、版本一致、产品依赖排序与循环检测） | `Input/ProductPartition.cs` | `ProductPartitionTests` |
| 叙述读取（frontmatter、章节、译本、反引号引用解析） | `Input/NarrativeReader.cs` | `NarrativeReaderTests` |
| 指南与规则读取 | `Input/GuideReader.cs`、`Input/RulesReader.cs` | `RulesReaderTests`：译本反例/正例不一致失败 |
| 示例读取（标记注释、各语言标题、文件顺序、`setup-program`） | `Input/ExampleReader.cs` | `ExampleReaderTests` |
| 译文合并为本地化文本（过期译文不并入） | `Input/TranslationMerger.cs` | `TranslationMergerTests` |
| 库只读访问：基准版本与 `since`、依赖解析到产品版本、`externalTypes`、`externalTokenValues` | `Input/LibraryReader.cs`、`Input/SinceCalculator.cs`、`Input/DependencyResolver.cs` | `SinceCalculatorTests`（多版本线、预发布、首个收录）、`DependencyResolverTests` |
| 知识包组装、按合规等级校验、`bundle` 子命令 | `Input/BundleBuilder.cs`、`Input/ConformanceValidator.cs` | `BundleBuilderTests`、`ConformanceValidatorTests`（L1/L2/L3 各自启用的规则） |
| `plan` 子命令（只读 manifest，输出需要的库内路径） | `Commands/PlanCommand.cs` | `PlanCommandTests` |

**fixture：** `tests/AtomUI.Tools.Agent.Docs.Tests/fixtures/multi-product-repo/`（两个产品、知识清单、叙述、示例、xlf）与
`fixtures/library/`（含历史版本与依赖产品的知识包）。
**退出标准：** 对 fixture 执行 `bundle` 得到两份通过结构校验的知识包，且逐字节确定。

## M5 渲染与发布

**目标：** 从知识包渲染全部页面并发布到 Agent 文档库；删除 P1 生成器。
**依赖：** M4。 **详细计划：** 开工前编写。

| 任务 | 文件（`src/AtomUI.Tools.Agent.Docs`） | 验收测试 |
| --- | --- | --- |
| 页面模型；组件页与语义页渲染器（cn/en） | `Pages/*`、`Render/ComponentPageRenderer.cs`、`Render/SemanticPageRenderer.cs` | `ComponentPageRendererTests`：章节顺序与 ID、Token 列、L1 降级 |
| 服务页、产品 API 页、Token 页 | `Render/ServicePageRenderer.cs`、`Render/ApiPageRenderer.cs`、`Render/TokenPageRenderer.cs` | 对应 `*RendererTests` |
| 指南页与规则页 | `Render/GuidePageRenderer.cs` | `GuidePageRendererTests` |
| 各层 llms.txt 与聚合文件 | `Render/IndexRenderer.cs`、`Render/AggregateRenderer.cs` | `IndexRendererTests`（用 llmstxt.org 参考解析器校验） |
| manifest 写出（services、pages、entry、provenance、packages、aliases、bundle） | `Publish/ManifestWriter.cs` | `ManifestWriterTests` |
| 发布层：从 LLMsGenerator 迁入版本、路径、清理边界（新增路径）、入口重建；只读边界；产品 ID 归属校验 | `Publish/*` | `PublishTests`：外来 stale 文件被清理、其他版本只读、归属冲突失败 |
| 重新渲染、强制重建、包内文档输出 | `Publish/RerenderMode.cs` 等 | `RerenderTests`：重新渲染时 `bundle.json` 字节不变 |
| `generate` / `verify` 端到端与确定性 | `Commands/GenerateCommand.cs`、`Commands/VerifyCommand.cs` | `EndToEndTests`：两次生成逐字节相同；篡改文件 verify 报 stale |
| `run`：本地与 CI 共用的一键流程，支持多个仓库并按产品依赖排序；工作区不干净时默认拒绝写入（`--allow-dirty` 不记录 `sourceCommit`） | `Commands/RunCommand.cs` | `RunCommandTests`：两个 fixture 仓库按依赖顺序生成；脏工作区被拒绝；任一步失败不写入文档库 |
| 删除 `AtomUI.Tools.LLMsGenerator` 与其测试（有价值的用例先迁移）；工具文档合并为 `docs/tools/agent-docs/` | — | 全仓构建与测试全绿 |

**退出标准：** fixture 仓库 + fixture 库端到端 `generate` → `verify` 通过。

## M6 Token 计算

**目标：** `tokens` 子命令按主题知识契约调用快照入口，写出 `token-values.json`。
**依赖：** M1、M2（工具骨架）；与 M4 并行。 **详细计划：** 开工前编写。

| 任务 | 文件 | 验收测试 |
| --- | --- | --- |
| 快照入口发现：从产品常规构建输出的程序集及其引用的元数据读取 `TokenSnapshotProvider` | `Tokens/ProviderLocator.cs` | `ProviderLocatorTests`：找到、未声明（跳过）、方法签名不符 |
| 独立进程执行：工作进程加载产品输出（独立 AssemblyLoadContext）、调用入口、回传 JSON | `Tokens/TokenWorker.cs` | `TokenWorkerTests`：测试内编译的 fixture 入口 |
| 校验并写出 `token-values.json`（M1 模型） | `Commands/TokensCommand.cs` | `TokensCommandTests` |

**退出标准：** fixture 入口产出的文件通过 M1 校验器。与 AtomUI.Core 真实入口的联调随 AtomUI 的 S4 进行。

## M7 发布流水线

**目标：** 生态项目可以用一个 workflow 发布到 Agent 文档库；本仓库包可以手动发布到 nuget.org。
**依赖：** M5（命令形态），骨架可提前搭建。 **详细计划：** 开工前编写。

| 任务 | 文件 | 验收 |
| --- | --- | --- |
| composite action `agent-docs-build`（常规构建、`extract`、`tokens`；不向构建追加任何属性） | `.github/actions/agent-docs-build/action.yml` | fixture 产品仓库上产出知识清单与 `token-values.json` |
| composite action `agent-docs-publish`（两阶段稀疏检出、`plan`、generate、verify、提交、重试） | `.github/actions/agent-docs-publish/action.yml` | 对测试库分支的演练运行成功；并发推送冲突时重试 |
| 可复用 workflow（输入含 `ref`，支持手动触发与为历史版本补生成；不要求接入发版流程）与 `agent-docs/v<major>` 标签发布 | `.github/workflows/publish-agent-docs.yml`、`.github/workflows/release-agent-docs-workflow.yml` | 以标签引用调用成功 |
| NuGet 发布 workflow（`workflow_dispatch`、显式发布开关） | `.github/workflows/publish-nuget.yml` | 演练模式只打包不推送 |
| AtomUI.AgentDocs：`mirror-gitee.yml`、Gitee 仓库、组织级凭据（需管理员） | AtomUI.AgentDocs 仓库 | 推送 main 后 Gitee 同步 |

**退出标准：** 一个 fixture 生态仓库通过可复用 workflow 把产品发布到测试库并同步镜像；R1 可发布。

## M8 首个产品试点

**目标：** AtomUI 以 L1 发布到 AtomUI.AgentDocs，跑通端到端。
**依赖：** M2–M7；AtomUI 侧 S4/S6（主题角色映射、Token 快照入口、`LLMsExports.cs`、`agent.config.json`）。AtomUI 的构建配置不做任何改动。

| 任务 | 归属 | 验收 |
| --- | --- | --- |
| AtomUI 声明映射、快照入口、导出声明、产品划分 | AtomUI 仓库 | `extract` 无 013–016 错误 |
| 修复试点暴露的工具问题 | 本仓库 | 回归测试覆盖每个问题 |
| AtomUI 以 L1 发布 | AtomUI workflow | AtomUI.AgentDocs 出现产品版本目录，`verify` 通过 |

**之后：** S8 任务评测集（`eval/agent-docs/`）、AtomUI.Cli 接入知识包（CLI 仓库）、design.md 渲染、包内文档发布、AtomUI 逐步提升到 L2/L3。

## 开工前需要决定

| 事项 | 影响 |
| --- | --- |
| 首发版本号：重置为 `1.0.0-preview.N`，还是从当前 `1.0.3` 继续 | R1 |
| 远端是否补建 `main` 作为 PR 目标与默认分支（当前远端只有 `release/1.0`） | M0 的 CI 触发分支 |
| 组织级推送凭据用 GitHub App 还是 fine-grained token（需组织管理员） | M7 |
| 执行方式：在当前分支顺序执行，还是每个里程碑一个分支或 worktree | 全部 |
