# M2 抽取宿主迁移实施计划

## 目标与范围

在 `release/1.0` 上把现有 Avalonia 通用抽取和 `ATOMUIAGENT001–012` 迁到 .NET 10 工具进程。交付 `AtomUI.Tools.Agent.Extraction` 类库与 `atomui-agent-docs extract`，按程序集向工作目录写出 M1 的知识清单，并把现有 `i18n sync/check` 迁入同一工具。产品通过 `PrivateAssets="all"` 引用 Annotations，在源码中声明导出。

M2 覆盖通用抽取、配置、项目加载、规则、插件、文件输出及本地包验收。主题角色、K16 主题来源、K24、K25 静态部分、K28 和规则 013–016 归 M3，知识包合并及产品依赖排序归 M4，P1 生成器退役归 M5，`tokens` 归 M6。M2 读取并保留相关配置输入供后续里程碑使用。

实施沿用当前分支及工作区。每个任务先写目标用例并确认失败，交付时记录实际测试及候选身份。模块检查随任务执行，全解决方案、打包、实产品联调和 AOT 在相关源码稳定后合批执行。CI 门禁和发布仍按路线图各自阶段处理，本计划使用现有本地构建入口。

## 已满足的依赖与输入

- [V0 实测](../../tools/agent-docs/extraction.md#v0-真实产品验证)证明真实产品可同时读取磁盘导出声明、产品自有生成类型和 Avalonia 引用 XML。使用的是 macOS arm64 上的 `Release/net10.0` 产品项目、SDK `11.0.100` 及 .NET 11 验证宿主。M2 的正式命令运行在 .NET 10，宿主与产品 SDK 的组合仍须由 M2-05 和 M2-09 实测。
- [M1 验收](2026-12-04-m1-knowledge-model-alignment.md#2026-12-05-执行与验收)确定了可消费的标准 v1 模型、序列化与 AOT 读取基线。当前既有证据为 349 项测试通过，`osx-arm64` 原生冒烟通过。开工时记录 `7baa88a` 加已验收 M1 工作区的源码指纹或后续等价提交，以及产品检出的提交、工作区状态、SDK 和配置。
- 规范以[工具链架构](../../tools/architecture.md#抽取的执行方式)、[抽取命令](../../tools/agent-docs/extraction.md#extract加载与抽取)、[仓库配置](../../reference/agent-docs/narrative-contract.md#agentconfigjson)、[导出声明](../../reference/agent-docs/llms-exports.md)、[知识清单](../../reference/agent-docs/knowledge-schema.md)和[规范检查](../../reference/agent-docs/validation.md#抽取期)为准。

同一完整 `Compilation`、引用与 XML 文档输入产生的知识清单在迁移前后逐字节一致。包和组件身份等业务字段原样比较。`extractor.name` 从旧程序集改为 Extraction，`extractor.version` 源自实际候选包版本。这两个来源字段单独断言，并在字节比对两端使用同一来源标识。与旧宿主可见输入比较时，另对产品生成的公开 xmlns 映射建立正向断言。V0 已确认 `https://atomui.net` 映射到 `AtomUI.Theme.Styling` 属于公开事实；合成用例用自己的命名空间证明同一行为。

## 任务依赖与交付

| 任务 | 类型 | 消费的前置产物 | 独立交付 |
| --- | --- | --- | --- |
| M2-01 旧宿主基线与 fixture | 中立 | V0 复验、M1 模型及现有回归 | 固定输入、旧 JSON 与诊断基线、真实项目验证步骤 |
| M2-02 抽取核心迁移 | 中立 | M2-01 的旧 JSON 基线 | `Compilation` 入口、10 个现有贡献者、可复用抽取上下文 |
| M2-03 规范检查迁移 | 中立 | M2-01 的规则基线、M2-02 的上下文及声明查询 | 001–012 的工具侧执行入口与诊断结果 |
| M2-04 工具骨架、配置与译文 | 中立 | M2-01 的基线及配置契约 | `atomui-agent-docs` 命令入口、配置模型及译文子命令 |
| M2-05 工作区加载与引用事实 | 中立 | M2-04 的配置模型、M2-01 的真实项目步骤 | 完整编译、程序集元数据与 XML 文档来源 |
| M2-06 产品抽取插件 | 中立 | M2-02 的扩展接口、M2-04 的插件配置、M2-05 的项目评估 | 可选插件加载和扩展写入约束 |
| M2-07 组装 `extract` 与输出 | 中立 | M2-02、03、04、05、06 的可消费接口 | 端到端命令、归属校验、确定性文件输出与失败处理 |
| M2-08 退役旧宿主与候选包 | 中立 | M2-07 的端到端回归、M1 的 AOT 冒烟入口 | 清理旧项目和资产，产出并核验本地候选包 |
| M2-09 真实产品验收 | macOS arm64 | M2-08 的已打包候选、V0 产品输入 | 安装后的正式命令在真实产品上通过复验，附清理和 AOT 证据 |

M2-01 固定基线后，M2-02 与 M2-04 可并行。M2-05 在配置接口可消费时即核对 .NET 10 命令与产品 SDK 的组合，SDK 问题只阻塞加载及下游联调。M2-02 持有抽取上下文的定义，M2-04 持有命令注册与配置解析，M2-08 收口解决方案、包布局和最终文档。修改相同文件时按这些归属串行交接。M3 消费 Extraction 上下文和规则入口，M4 消费配置与清单输出，M6 消费实际选中的项目、SDK、目标框架与配置；以后续里程碑已确认的接口为准。

### M2-01 固定旧宿主基线

- [x] 在移除旧宿主前用现有 `GeneratorHarness` 和 `AnalyzerHarness` 取得基线。记录现有用例的保留、换入口或退役归属。基线范围覆盖程序集与依赖、XML 映射、组件和成员、排除、继承说明及 001–012。
- [x] 建立一套参数化合成 fixture，含普通控件项目、一个真实生成公开 XML 映射且不打包分发的 fixture Source Generator、引用 XML 和磁盘 `Properties/LLMsExports.cs`。同一 fixture 派生正常、断开的项目引用、规则错误、多产品归属与插件场景。旧结果以数据作对照，旧宿主实现随 M2 清理。
- [x] 用 `ExtractionParityTests` 固定来源字段以外的清单字节。用 `DiagnosticParityTests` 固定各规则 ID、消息及源码位置。另存产品生成源码加入前后的映射差异，避免用生成前的结果否定已确认的公开知识。

### M2-02 迁移通用抽取核心

- [x] 将 `BuiltInContributors`、`Contributors/`、符号解析、导出声明及文档继承等行为迁至 `AtomUI.Tools.Agent.Extraction`（`net10.0`）。主要入口接收完整 `Compilation`、包 ID、产品版本、程序集依赖及引用文档来源，返回 M1 的 `KnowledgeDocument`。CLI 和 MSBuild 处理留在 Docs。
- [x] 将现有 `KnowledgeOptions` 的宿主开关与生成器选择移除。程序集与版本从评估的 `PackageId`、`Version` 及解析后的引用事实传入，保留 SemVer 预发布后缀。用实际项目和包的引用元数据确定依赖项，覆盖包 ID 与 DLL 名不同的场景。移除默认生态名称前缀与 `AtomUIAgentKnowledgeDependencyPrefixes`。
- [x] 将组件、属性、枚举、事件、方法、排除和一致性测试改成直接消费 `Compilation`。同输入比对通过。组件生成的公开映射要进入 `xmlns`，本任务保留生成符号供 M3 使用。

### M2-03 把规则从 Analyzer 迁到抽取入口

- [x] 复用旧规则的判定和位置计算，改由抽取流程直接调用。保留 `ATOMUIAGENT001–012` 的 ID、可定位诊断和默认 `warning`。CLI 按配置应用 `warning/error`，由输出阶段消费结果。
- [x] `RuleTests` 覆盖每个 ID 的命中和合规例；验证源文件与行列、同 ID 警告或错误映射及输出顺序稳定。普通产品构建不运行这些规则。规则在旧 Analyzer 的启停用例退役后，由新入口及候选包消费用例覆盖。
- [x] 重用 M2-02 的导出声明集合及符号解析，避免诊断和抽取对同一声明采用不同归属口径。

### M2-04 建立统一工具、配置读取与译文命令

- [x] 新建 `AtomUI.Tools.Agent.Docs` 和 `AtomUI.Tools.Agent.Docs.Tests`，工具命令为 `atomui-agent-docs`。将现有 `i18n sync/check` 的实现和测试迁入，保留参数、退出码及文件行为。命令帮助只列候选实际提供的子命令。
- [x] 读取仓库根下 `docs/agent/agent.config.json`。支持 `standard`、`repository`、`projects`、`targetFramework`、`ignoredAssemblies`、`ruleSeverity`、`extractionPlugins` 与产品字段。校验标准版本、仓库内产品 ID 与别名唯一、程序集归属不重复或同时忽略、默认语言、配置中的路径和多产品叙述根约束。保留 `themeFiles`、`narrativeRoot`、`samples` 等声明供后续阶段消费。
- [x] `ProgramTests` 和 `AgentConfigReaderTests` 覆盖参数错误、缺失配置、非法映射、重复别名、支持与不支持标准，以及默认和显式工作目录、项目与 TFM 参数优先级。译文回归覆盖遗漏和过期、带版本后缀的外部声明、无效输入保留原文件、成功后才消费目录中的底稿。

### M2-05 加载真实项目、生成类型和引用文档

- [x] 用 MSBuildLocator 与 MSBuildWorkspace 按产品项目的 SDK 约束加载 `.slnx` 或 `.csproj`。CLI 明确选择的项目及 TFM 优先，其后用产品配置。多目标且未指定时给出诊断；传递项目引用使用 MSBuild 实际解析结果。验收采用普通 `Release` 构建配置，记录工具运行时、产品 SDK、TFM 与配置。
- [x] 在工具侧 Roslyn 解析选项中追加 `ATOMUI_AGENT_KNOWLEDGE` 和 XML 注释解析，保留项目原有符号和产品自身的生成器结果。引用文档从已解析引用程序集及其同名 XML 获取，保留源码注释、`inheritdoc`、引用链与缺文档回退。移除对 `AdditionalFiles` 标志和 Avalonia 私有 API 附加目标顺序的依赖。
- [x] 先验证 .NET 10 命令与 V0 产品 SDK 11 的可用组合，固定复现命令与版本，再确定 Workspace、Roslyn 和 MSBuildLocator 的依赖。无法加载时记录实际诊断及阻塞输入；M2-02 至 M2-04 的独立工作可按各自依赖完成。抽取使用已有还原产物，缺少 SDK、工作负载或还原产物时明确失败。
- [x] `ProjectLoaderTests` 断言产品生成源码、公开 xmlns 和带项目路径的诊断可见；覆盖多 TFM、损坏项目或缺失引用。对照测试常规编译参数的引用，按外部文件路径和项目引用身份比较。重复 V0 的可见性判据，避免把仅能加载项目或找到旧输出文件记为通过。

### M2-06 加载产品抽取插件

- [x] 按 `extractionPlugins` 的项目文件和声明顺序加载插件。用项目评估的 `TargetPath` 找到已构建产物，复用与工具一致的 Extraction、Knowledge 与 Roslyn 接口。插件缺产物、签名不匹配或调用失败时报告配置路径及错误，避免因程序集类型身份不一致吞掉插件。
- [x] 内置贡献者先执行。插件用 `IKnowledgeContributor` 读取语义上下文，通过受限的写入口追加命名空间下的 `extensions` 和对应的 `extensionDescriptors`。抽取主模型的可变访问留在内置实现内，插件的公共写入口仅提供契约允许的扩展操作。
- [x] `PluginLoaderTests` 使用独立合成插件项目验证加载顺序、真实写出与描述、失败诊断及内置条目保持。相关 fixture 在本地独立构建，插件不出现在产品项目引用中。

### M2-07 组装 `extract` 与工作目录输出

- [x] 用加载的程序集标识绑定配置中的产品。处理同个项目经不同入口重复加载、带导出声明但未归属、归属重复、忽略项和选定项目无法加载。显式 `--project` 缩小本轮加载范围，归属检查针对实际加载的程序集。只写入已归属且未忽略的目标程序集清单，按稳定顺序处理，多产品各自的知识清单仍为每程序集一份。
- [x] 默认写入仓库根下 `.agent-docs/knowledge/<Assembly>.knowledge.json`，支持显式 `--work-dir`。配置、加载、插件或规则错误返回非零，诊断指向输入。校验完全部结果后提交本轮清单；失败应保留上一次有效结果，成功重跑更新抽取拥有的清单而保留工作目录里的其他文件。
- [x] `ExtractCommandTests` 从命令入口使用实际加载器运行一套多产品 fixture，核对文件集合、版本和 JSON 字节，并覆盖 `--project` 子集。相同输入重复执行的结果一致。分别注入后一个程序集诊断错误和提交清单时的文件 I/O 故障，验证已有清单仍可读，解除故障后普通重试成功。用该输出直接运行 `i18n check`，确认工具合并后的调用链可用。

### M2-08 退役、打包及全量回归

- [x] 按下节清理项目、测试、构建钩子和旧命令。Knowledge 与 Extraction 收敛为 `net10.0`，Annotations 保持 `netstandard2.0`，保留 M1 已验收的 AOT 冒烟入口。同步工具文档中的现状、包目标框架和命令。
- [x] `PackageLayoutTests` 检查本地候选 `.nupkg`。Annotations 的有效负载为 `lib/netstandard2.0` 下的特性程序集；所有候选包在包根无 `analyzers/`、`build/`、`buildTransitive/` 资产，旧工具和旧抽取包不会随候选生成。Extraction 编译引用和工具所需共享程序集可通过本地包解析，Docs 工具包含工作区加载所需的 BuildHost 运行文件。
- [x] 安装打包后的工具到临时位置，用产品侧仅引用 Tools 的 Annotations 包的 fixture 验证普通构建及抽取。普通编译产物的元数据中没有知识清单常量或 `LLMsExport`，构建日志中没有工具注入的规则。合批运行全解决方案与候选包检查，向 M2-09 交付相同候选的 AOT 冒烟入口。

### M2-09 使用候选包复验真实产品

- [x] 固定与 V0 相同的控件项目、`Release/net10.0` 和产品 SDK，记录候选源码、包和产品输入。产品没有常设导出声明时，沿用 V0 的真实磁盘声明与本地 Annotations 包做可恢复的临时接入，结果写到独立工作目录。
- [x] 用已安装的 `atomui-agent-docs extract` 验证两条真实声明进入清单、产品生成类型与引用 XML 可读、公开 xmlns 映射保留。普通编译元数据仍保留公开样式映射，工具自己的导出声明不进入发布程序集。对照相同候选输入覆盖装包运行时与普通编译引用一致性。
- [x] 记录实际引用、运行耗时和峰值内存，附 SDK 和候选包身份。使用同一候选的 Knowledge 运行 `osx-arm64` NativeAOT 冒烟。V0 的耗时与内存数值供对照，M2 以实际触达的场景和正确输出判定。清理临时产品声明及引用后再核对产品工作区和普通项目输入。

## 旧宿主清理边界

| 处置 | 范围与核查 |
| --- | --- |
| 删除旧宿主与常量输出 | `AgentKnowledgeGenerator`、`DefaultAgentKnowledgeGenerator`、`ManifestSourceWriter`、`AtomUIAgentKnowledge.g.cs` 的生成路径及 `AtomUIAgentKnowledgeManifest.Json`。以文件输出和候选普通程序集的元数据检查代替旧常量断言。 |
| 移除 Analyzer 宿主 | 旧 Analyzer 注册、启用开关、Analyzer release 文件、仅服务旧宿主的包项及 `AnalyzerHarness`。保留 001–012 的判定、ID、消息和位置行为，迁入工具规则入口。 |
| 移除旧 MSBuild 接线及打包 | `AtomUI.Tools.Agent.SourceGeneration` 的旧项目身份、`AtomUIAgentPackAnalyzer`、`buildTransitive/*`、`CompilerVisibleProperty` 与 `AdditionalFiles` 的 `ReferenceDocs` 标签，旧目标及关联测试。以 Workspace 读取文档的回归覆盖原有用例价值。 |
| 移除旧开关与命令 | `AtomUIAgentKnowledge`、`AtomUIAgentKnowledgeGenerator`、`AtomUIAgentKnowledgeDependencyPrefixes` 的运行入口，以及 `Agent.Export` 项目和 `atomui-agent-knowledge` 命令。译文业务逻辑继续通过新命令工作。 |
| 保留产品声明及已有能力 | `ATOMUI_AGENT_KNOWLEDGE` 预处理符号继续仅在工具侧追加；产品自行使用的 Source Generator、Analyzer 与构建规则保持各自作用。Annotations 与 M1 Knowledge 格式继续供下游使用。P1 的 `AtomUI.Tools.LLMsGenerator` 及其测试保留至 M5。 |
| 区分历史证据 | 旧计划、历史日志和已冻结基线可提及旧宿主。残留检查以活动源码、项目引用、解决方案、帮助文本和候选包内容为准。 |

## 里程碑验收与证据

| 验收项 | 归属 | 通过标准 |
| --- | --- | --- |
| 通用算法与诊断保真 | M2-02、M2-03 | 同完整输入 JSON 逐字节一致，生成的公开映射有正向断言。001–012 的命中、位置与严重性对照通过。 |
| 项目入口与文件状态 | M2-05、M2-07 | 真实磁盘声明、产品生成源码及引用 XML 可见；多产品 fixture 归属正确；错误退出码非零，失败后旧清单可读，普通重试成功。 |
| 插件和译文 | M2-04、M2-06 | 正常插件写出扩展与描述，失败可定位；已迁移的译文用例与文件副作用断言通过。 |
| 迁移、打包与隔离 | M2-08 | 解决方案构建零警告，全量测试通过且各项目实际运行用例。候选包资产符合边界，普通产品编译不出现 Agent 规则或清单常量。 |
| 真实产品与 AOT | M2-09 | 安装后的工具在 V0 目标上通过抽取；同一 Knowledge 候选在 macOS arm64 完成三种格式 AOT 往返，发布零 AOT/裁剪警告、程序退出码 0。 |

最终合批入口：

```bash
dotnet build AtomUI.Tools.slnx -c Release -warnaserror
dotnet test AtomUI.Tools.slnx -c Release --nologo
dotnet pack AtomUI.Tools.slnx -c Release -o .artifacts/verification/m2/packages
dotnet publish tests/AtomUI.Tools.Agent.Knowledge.AotSmoke -c Release -r osx-arm64 -o .artifacts/verification/m2/aot-smoke -warnaserror
.artifacts/verification/m2/aot-smoke/AtomUI.Tools.Agent.Knowledge.AotSmoke
git diff --check
```

原始证据统一放在忽略的 `.artifacts/verification/m2/`。每项记任务 ID、候选提交或工作区指纹、包哈希、目标配置、实际命令及退出码、关键断言、产物和清理结果。路线图记录阶段状态并链接本计划。M2 验收完成后，M3、M4 和 M6 按路线图消费对应产物。

## 2026-12-05 执行与验收

**结论**　M2 通过。验收基于 `release/1.0` 的 `7baa88a` 加当前工作区实现，在 macOS arm64 和 .NET SDK `10.0.403` 执行。候选输入与包哈希、原始输出和真实产品清单统一保存在本地 `.artifacts/verification/m2/`，以 `evidence.log` 为索引。

| 任务 | 验收结果 |
| --- | --- |
| M2-01 | 移除旧宿主前运行 171 项测试，其中含一个临时捕获用例。保留 57 条诊断场景记录，覆盖 001–012，并冻结包含公开生成 xmlns 的清单和只含旧宿主可见输入的清单。 |
| M2-02、M2-03 | 147 项抽取回归通过。同一完整编译的清单在归一化抽取器身份和版本后逐字节一致，迁入的规则与冻结诊断的 ID、消息、严重性和位置一致。旧开关、程序集常量和打包目标专属用例由新入口与候选包断言接替。 |
| M2-04、M2-06、M2-07 | Docs 23 项通过，覆盖配置、多产品和 CLI 子集、插件加载、译文行为以及诊断和 I/O 故障后的清单恢复。安装版对真实清单补齐 27 个临时翻译单元后，`i18n check` 返回 0。 |
| M2-05 | 早期探针以 .NET `10.0.14`、Roslyn `5.0.0` 加载 SDK `11.0.100` 的真实项目，9 个项目、755 份生成文档、0 个工作区诊断、0 个编译错误，引用 XML 可读。 |
| M2-08 | Release 全解决方案构建 0 警告、0 错误，337 项测试通过。5 个本地候选包通过布局检查，普通产品 fixture 构建未注入 Agent 规则或清单常量。独立的包布局测试入口也通过。 |
| M2-09 | 从本地安装 `atomui-agent-docs` 1.0.3，在 AtomUI `5026e4427` 的 `Release/net10.0` 上生成含 Button、Tag 的清单，并保留公开 xmlns。安装版加载的 210 条文件引用和 6 条项目引用都与普通 Csc 对应，Avalonia XML 注释可读。按无抽取符号的普通语义发出的程序集保留公开映射，导出声明为 0。临时产品文件清理后，Git 状态恢复为试验前状态。NativeAOT `osx-arm64` 发布成功，三种格式逐字节往返，退出 0。 |

真实产品安装版抽取耗时 63.26 秒、峰值 RSS 约 1,232 MiB。仅声明两个控件的验收输入产生 195 条产品规则警告，其中 189 条为未导出的控件。本实验覆盖工具宿主与抽取链路，产品合规验收沿用 M8 的范围。

M3 的抽取上下文与规则入口、M4 的配置及知识清单输出、M6 的项目加载与工具入口均已交付。三项在本仓库的 M2 前置均已满足。M6 的实际 Token 联调仍消费产品方提供的快照入口。
