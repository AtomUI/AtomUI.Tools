# AtomUI Agent 文档标准设计

日期：2026-10-31
状态：待审阅（过程记录）
范围：生态级标准（`docs/reference/agent-docs/`）、知识抽取工具（`docs/tools/agent-knowledge/`）；跨仓库：AtomUI、
AtomUI.Charts 等产品仓库、AtomUICli

> 本文是设计过程记录。正式契约以 [AtomUI Agent 文档标准](../../reference/agent-docs/overview.md) 与
> [Agent 知识抽取工具](../../tools/agent-knowledge/overview.md) 为准；本文保留决策上下文、调研依据与子项目拆分。

## 1. 背景

P1 生成器只适配 AtomUI 的控件文档形态。调研发现 AtomUI 生态中只有 AtomUI 符合该输入契约，其他产品按
architecture/modules 组织文档。若按产品形态逐个适配，会得到碎片化的输入模型。用户确定的方向：**从 AI Agent
需要什么出发制定标准，生态所有项目遵守同一标准，从源头解决**。

## 2. 调研依据

- **Agent 失败模式**（实证研究，Python 库）：新增 API 失败中约 63% 为幻觉 API；常见错误参数、旧 API、新旧混用、
  遗漏步骤；提供文档后可执行率由 42.55% 升至 66.36%，文档必要但不充分。
- **业界实践**：Ant Design（llms.txt、llms-full/semantic、单组件 .md：When To Use → 示例 → API（含版本列）→
  Semantic DOM → Token → FAQ；`antd` CLI + MCP 内置 v3–v6 离线版本化元数据）；PrimeNG（单组件 .md 含 Props/
  Emits/Templates/Pass Through/Design Tokens；MCP 提供 `validate_usage`）；MUI（API 与示例同文件，Props 表含
  默认值与必填）；Context7（版本化与 `rules`）。
- **AtomUI 源码**（4 个维度并行调研）：
  - 公共 API：`AddOwner` 约 1036 处、跨程序集 Abstract*/Base* 基类、254 个 partial 类、字符串字面量注册、单行写法；
    默认值分布于注册、静态构造覆盖与 ControlTheme Setter；XML 注释覆盖约 3.5%；无组件标记；控件与数据接口的
    关联只在方法体中；回调多为 CLR 自动属性；静态入口与需实例化的服务并存；`TypeConverter` 简写语法只在实现中。
  - 主题：Token 分 Seed/Map/Alias/Control，控件 Token 类 internal 而 `XxxTokenKind` 公开，默认值须运行算法；
    `PART_*` 不是稳定契约；`[SemanticPart]` 是结构化公开定制契约（含 `Since`）；`[PseudoClasses]` 声明不全。
  - 接入：`UseAtomUI(...)` 构建链、App 必须 `partial`、所有包同版本、`atom`/`antdicons` 前缀、图标 `Kind=`、
    与 Avalonia 同名控件；Gallery 示例不可独立编译；控件文档面向维护者；部分 AI 相关文件已过时。
  - 工具链：AtomUI.Generator 已经 buildTransitive 进入所有控件包，有 `AssemblyMetadata` 跨程序集事实传递模式；
    AtomUI.Cli 的元数据管线为正则实现且硬编码旧目录，对 AtomUI 会漏抽。

## 3. 决策记录

| 决策 | 结论 | 理由 |
| --- | --- | --- |
| 方向 | 以 Agent 需求定标准，生态统一遵守 | 用户确定；从源头消除按产品适配 |
| 服务任务 | 写业务 UI、主题定制、接入与升级；不含库内部维护 | 用户选择 |
| 硬事实来源 | 编译期从代码抽取 | 幻觉 API 与参数错误是首要失败类型；代码是唯一不会过时的来源 |
| 路线 | 叙述与事实分层（方案 A） | 全结构化方案写作负担重；推广现有契约无法覆盖非控件产品且事实会过时 |
| 抽取实现 | Roslyn 语义模型 source generator | 正则无法处理 `AddOwner`、基类链、partial 与外部程序集 |
| 知识模型 | 标准以知识清单 K1–K27 为核心（`knowledge-model.md`），其余文档引用编号 | 用户要求先讲清「给 Agent 哪些数据」 |
| 基础库定位 | AtomUI.Tools 下 `AtomUI.Tools.Agent.*` 基础包即标准的可执行实现；各产品引用并可编写自己的 AI 知识 SG，SG 基础能力全部来自基础包 | 用户确定 |
| 命名 | AtomUI.Tools 下项目与命名空间统一 `AtomUI.Tools.Agent.*`；产物称「知识清单」`*.knowledge.json`；开关 `AtomUIAgentKnowledge` | 用户确定；符合工程规范命名空间根规则 |
| 抽取器位置 | Avalonia 通用抽取与 AtomUI 主题体系抽取（K16 theme、K24、K25）都在 AtomUI.Tools 基础包；产品默认只引用基础包，专属概念才写可选的产品 SG | 用户确定：通用功能不放 AtomUI；生态产品都建立在 AtomUI.Core 主题体系上，这些概念是全生态共用的 |
| 导出声明 | 不在业务源码中加类型级/成员级标注；每个程序集一个 `Properties/LLMsExports.cs`，用程序集级特性 `LLMsExport` / `LLMsExportDataTypes` / `LLMsExclude` 集中声明，形成正式规范 `llms-exports.md` | 用户指出类型级标注会大量污染源码；集中声明零侵入、可一处审阅，`typeof`/`nameof` 保证类型安全 |
| 分类 | 生态级封闭枚举 `LLMsCategory`（11 个：General、Layout、Navigation、DataEntry、DataDisplay、Feedback、Window、Visualization、Code、AI、Other），顺序与中英标题由标准内置；可选产品内 `Group`（kebab-case，标题在 agent.config.json） | 用户要求分类枚举化并标准化；调研 AtomUI/Mobile/antd 七大类 + AtomUI Window + Charts/编辑器/AI 产品形态 |
| Token 数值 | 基础包导出工具 `atomui-agent-knowledge tokens` 调用 AtomUI.Core 新增的公开 `TokenSnapshotExporter` 计算 | 用户确定；避免每个产品各写计算器，且不依赖 AtomUI.Core 的 internal 类型 |
| 成员说明 | 英文 XML `<summary>` 强制（Analyzer）；中文放 `docs/agent/i18n/<culture>.xlf`，按文档注释 ID 关联并检测过期 | 用户选择；说明与代码同处，IDE 同时受益 |
| 继承成员 | 全部列出并标注 `declaredBy`；页面中分组折叠 | 用户选择；避免 Agent 因看不到 `Content` 而臆造 |
| 示例 | 独立示例工程 `samples/Agent`，CI 编译 | Gallery 示例依赖 `gallery:` 资源与 ViewModel；编译即证明 API 真实存在。用户暂按建议采纳，待看到 Button 示例页后确认 |
| Token 默认值 | 构建后独立步骤运行算法计算三套值 | 用户约束：不得影响日常开发编译时长 |
| 性能 | 全部 Agent 文档工作由 `AtomUIAgentKnowledge` 开关控制，默认关闭，仅 CI 与发布流水线开启 | 同上 |
| 产物通道 | 生成器产出含事实 JSON 常量的 `.g.cs`；构建后 `atomui-agent-knowledge export` 以 MetadataLoadContext 只读导出 | 生成器不能写磁盘；只读元数据不执行产品代码；开关关闭时正式程序集不含事实 |
| 打包 | 基础 SG 包把 Knowledge DLL 打入自身 `analyzers/`；可选的产品 SG 同样打入 | Roslyn 不按 NuGet 依赖加载分析器；source-only 会产生多份算法副本 |
| 定制契约 | Semantic Part + 组件 Token 为公开定制入口；`PART_*` 标注 internal-observable | 与 AtomUI 现有兼容性承诺一致 |
| 输出层 | 保留 P1 的版本目录、三层 llms.txt、manifest；组件页章节由生成页面模板拥有 | P1 输出已符合 llms.txt 标准，只替换输入端与页面结构 |

## 4. 子项目拆分

| # | 子项目 | 仓库 | 依赖 | 交付 |
| --- | --- | --- | --- | --- |
| S1 | 标准文档 | AtomUI.Tools | — | 本次已写入 `docs/reference/agent-docs/` 与 `docs/tools/agent-knowledge/` |
| S2 | 基础包（K4 K5 K9 K15–K23 K26 的通用抽取）：`AtomUI.Tools.Agent.Annotations`、`AtomUI.Tools.Agent.Knowledge`、`AtomUI.Tools.Agent.SourceGeneration`（含 Analyzer） | AtomUI.Tools | S1 | NuGet 包；用合成控件 fixture 测试 |
| S3 | 导出工具 `atomui-agent-knowledge`（export + tokens，tokens 按快照入口契约调用 AtomUI.Core） | AtomUI.Tools | S2 | dotnet tool |
| S2.1（已实施） | 导出声明重构：Annotations 改为程序集级 `LLMsExport` / `LLMsExportDataTypes` / `LLMsExclude`；抽取器与 Analyzer 改读集中声明；新增 ATOMUIAGENT009–012；约定排除命名空间；数据类型自动导出 | AtomUI.Tools | S2 | 符合 `llms-exports.md` |
| S2b | 基础包 AtomUI 主题体系抽取器：K24 Semantic Part、K25 Token 静态部分、K16 主题来源默认值（含主题 AXAML 的 AdditionalFiles 接入） | AtomUI.Tools | S2 | 扩展 `AtomUI.Tools.Agent.SourceGeneration` |
| S4 | AtomUI：AtomUI.Core 新增公开 `TokenSnapshotExporter`；各控件项目引用基础包 | AtomUI | S2b、S3 | 产出 AtomUI 全部程序集的知识清单（含 Token 数值） |
| S5 | atomui-llms-gen 改造：读取知识清单与 `docs/agent/**` 叙述，按页面模板生成；执行生成期校验 | AtomUI.Tools | S2 | 取代 P1 的 overview.md 解析输入 |
| S6 | AtomUI 迁移：补英文 `<summary>`、`[AgentComponent]` 等标注、叙述文档、示例工程、中文译文 | AtomUI | S4、S5 | Desktop 达标并发布首个版本 |
| S7 | AtomUI.Cli 改为消费知识清单，新增用法校验 | AtomUICli | S2、S4 | 替换正则管线 |
| S8 | 任务评测集与基线 | AtomUI.Tools | S5、S6 | `eval/agent-docs/` |
| S9 | 其他产品接入（Mobile、Charts、DockSystem、DataGrid 等） | 各产品仓库 | S2–S5 | 按产品逐个 |

与原分期的关系：P2（多语言）并入 S5（叙述译本与成员译文）；P3（发布流水线）保持独立，可与 S2 并行；
P4（Cli 对接）由 S7 取代。

建议顺序：S2 → S2.1 → S2b → S3 → S4 → S5 → S6，其后 S7、S8、S9 可并行。S2 是下一个进入实施计划的子项目。

## 5. 风险

| 风险 | 缓解 |
| --- | --- |
| S6 迁移量大（约 2000+ 个成员需补英文 `<summary>`，约 90 个组件需叙述与示例） | Analyzer 先告警后升级；按组件分批；叙述可借助现有中文控件文档改写 |
| ControlTheme Setter 默认值与条件选择器解析复杂 | S2b 首版只解析直接 Setter 与 `[Property=Value]` 条件，其余标注为「主题设置」不给值 |
| Token 计算依赖 AtomUI internal 的 ThemeCompiler | AtomUI.Core 提供公开快照入口，基础包只调用该契约 |
| 基础包按元数据名识别 AtomUI 主题契约，AtomUI.Core 改名或改参数会导致漏抽 | 基础包以 fixture 锁定识别规则；AtomUI 主题契约变更时同步发布基础包 |
| 继承成员使页面变长 | 页面中按基类分组折叠，完整信息走 CLI/MCP 查询 |
| 叙述内容与代码漂移 | 生成期引用校验 + 弃用检查 + 译文过期检测 |

## 6. 修订记录

### 2026-12-03：按三条架构原则修订

用户确立三条原则：本项目不与任何 AtomUI 生态项目紧耦合，理论上能为所有生态项目生成 AI 文档；本项目制定规范，
生态项目遵守，以便工具高效、准确地生成；生成物要考虑版本。据此取代第 3 节中的两条决策：

| 被取代的决策 | 新结论 | 理由 |
| --- | --- | --- |
| 抽取器位置：基础包按元数据名识别 AtomUI 主题契约（K16 theme、K24、K25） | 主题体系抽取仍在基础包，但改为按「主题知识契约」识别：定义方程序集用 BCL `AssemblyMetadataAttribute` 声明 `AtomUIAgent.Theme.*` 角色映射，基础包不出现任何生态项目的类型名 | 原方案让工具跟随 AtomUI.Core 改名发版，方向与原则 2 相反；Annotations 特性只在编译期存在，下游读不到，因此用 BCL 特性 |
| Token 数值：`tokens` 调用 AtomUI.Core 新增的公开 `TokenSnapshotExporter`（固定命名空间与签名，算法 default / dark / compact） | 快照入口由定义方通过映射声明；输出按入口自定义的取值组合（设计语言、明暗、密度等维度）给出，写入独立的 `token-values.json`，不写回知识清单 | 去除对 AtomUI.Core 具体 API 的耦合；AtomUI 主题体系已演进为设计语言 × 轴，固定三种算法不再成立 |

同时补充：标准整体版本号与合规等级 L1–L3（`reference/agent-docs/conformance.md`）、知识清单与 manifest 的来源记录、
产品版本取自知识清单、`since` 的版本比对口径、知识包不可变而页面可重新渲染。Token 计算表达式不再抽取（取值规则属于
各设计语言的内部实现）。整体架构以 `docs/tools/architecture.md` 为准。

### 2026-12-04：Agent 文档库改名与生态发布

- 生成物仓库由 `AtomUI/AtomUI.LLMs` 改名为 `AtomUI/AtomUI.AgentDocs`：库中已不只有 llms.txt，还有面向程序的 `bundle.json`
  与 manifest，名称与「AtomUI Agent 文档标准」、工具 `atomui-agent-docs` 保持一致；llms.txt 等文件名遵循 llmstxt.org 不变。
  正式文档中「LLMS 库」统一称「Agent 文档库」，`reference/llms/` 目录名暂不改。
- 每个生态项目用一个 workflow 调用 AtomUI.Tools 的可复用 workflow（或两个 composite action），以发布标签锁定 workflow，
  以 `tool-version` 锁定工具，结果统一推送到 Agent 文档库。
- `agent.config.json` 改为仓库级声明，支持一个仓库发布多个产品：每个产品声明所含程序集、叙述根与示例工程；同一次运行
  按产品依赖顺序生成并一次提交；产品 ID 由首个发布它的仓库独占。
- 推送凭据改为组织级（推荐 GitHub App）；发布时两阶段稀疏检出（先 manifest，再按 `plan` 输出追加）。

### 2026-12-04：与 AtomUI.Cli 的结合（S7 重新定义）

- S7 由「AtomUI.Cli 改为消费知识清单」改为「改为消费产品知识包」：CLI 的知识查询、MCP 与项目分析只读 Agent 文档库中的
  `bundle.json`，按消费契约的来源顺序解析；CLI 的构建期源码分析管线（MetadataBuilder、`.workspace/AtomUI`、内置快照）退役。
- CLI 不内置产品知识，按项目引用的版本选择知识包；读取经 `AtomUI.Tools.Agent.Knowledge`，该包须 AOT 与裁剪兼容。
- 三项取舍：产品短名由 `agent.config.json` 新增的 `aliases` 提供；CLI 的 `--lang zh` 在读取时映射为库语言代码 `cn`；
  `changelog` 由版本间知识包差异与迁移指南构成，不收录发布说明原文。
- CLI 侧设计见 AtomUI.Cli 仓库 `docs/architecture/agent-docs-integration-design.md`。

### 2026-12-04：抽取移出产品的编译过程

用户明确要求：文档生成不得干扰生态项目的编译，必须与产品的编译过程完全抽离。据此取代第 3 节中的三条决策：

| 被取代的决策 | 新结论 | 理由 |
| --- | --- | --- |
| 抽取实现：Roslyn 语义模型 source generator | 仍用 Roslyn 语义模型，但宿主改为工具进程：`atomui-agent-docs extract` 用 MSBuildWorkspace 加载产品项目后抽取 | 生成器运行在产品编译内，即使默认关闭也占用编译过程；且 Source Generator 看不到其他生成器的产出，AtomUI 的 Token 引用标记扩展与 Semantic Part 样式类型都由其自有生成器产出，在编译内无法抽取 |
| 产物通道：生成器产出含事实 JSON 常量的 `.g.cs`，构建后以 MetadataLoadContext 导出 | 工具直接写出知识清单；产品程序集中不含任何知识数据 | 不再需要把数据塞进程序集再读出，也不再需要隔离「知识构建」与正式构建 |
| 性能：`AtomUIAgentKnowledge` 开关控制，默认关闭 | 取消开关。产品只引用只含编译期特性的 Annotations；本仓库不向产品分发任何 Source Generator、Analyzer、MSBuild 属性或构建目标 | 用户约束「不得影响日常开发编译时长」由结构保证，而不是靠开关 |

连带变化：规范检查（`ATOMUIAGENT` 规则）改为抽取期由工具执行；原先的 MSBuild 属性（主题 AXAML 位置等）改为 `agent.config.json` 字段
（`projects`、`targetFramework`、`themeFiles`、`ruleSeverity`、`extractionPlugins`）；产品 SG 扩展点改为抽取插件；打包规则中「分析器程序集」
相关内容作废。主题知识契约同时更正：Token 引用入口以 `<X>TokenResourceExtension` 的泛型实参为引用枚举，不再约定枚举名为 `<X>TokenKind`
（AtomUI 实际的引用枚举是同时含全局与组件 Token 的 `<X>TokenKey`）。实施前先在 AtomUI 上验证工具侧加载（路线图 V0）。

### 2026-12-04：文档生成与产品发版解耦

用户要求：由发版 workflow 触发知识生成应当是可选的，不强制。结论：文档生成是独立流程，触发方式（手动、随发版、发版之后、本地运行）
全部可选；workflow 增加 `ref` 输入，可为任意已发布版本生成或补生成；文档生成失败不影响发版；文档库不保证包含产品的每个已发布版本，
消费方按版本解析规则回退。

### 2026-12-04：本地开发机生成并推送

用户要求：本地开发机也能用工具为所有生态项目生成文档并推送到 AtomUI.AgentDocs。结论：本地运行是与 CI workflow 并列的正式路径。
新增 `run` 子命令（一个或多个仓库，按产品依赖排序，依次 extract、tokens、generate、verify）；工具仍不执行 git 操作，提交与推送由
维护者完成；用于发布时要求干净工作区并检出目标 tag，否则默认拒绝写入；文档库接受发布机器人与有写权限维护者两类推送。
