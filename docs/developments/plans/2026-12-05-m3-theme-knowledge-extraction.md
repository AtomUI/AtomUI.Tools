# M3 主题体系抽取实施计划

## 目标与验收基线

在当前 `release/1.0` 上扩展 `atomui-agent-docs extract`，让程序集知识清单包含 K16 主题来源默认值、K24 Semantic Part、K25 静态 Token 知识和 K28 抽象模板，并在工具进程内检查 `ATOMUIAGENT013–016`。

M3 交付可由知识清单读写器消费的静态事实。Token 数值和快照执行归 M6，知识包合并归 M4，页面渲染归 M5，真实 AtomUI 产品接入归 M8。M3 可以与 M4、M6 并行，孤立 Token 集的清单形状确定后交接给 M4，继续沿用 M6 的 Token 集文档注释 ID 对接数值。

- [M2 验收](2026-12-05-m2-extraction-host-migration.md#2026-12-05-执行与验收)已提供完整 Roslyn 编译、配置入口、规则严重性策略和失败后保留有效清单的输出路径。基线为 337 项通过。开工时核对 M2 的源码指纹或后续等价提交。
- [V0 实测](../../tools/agent-docs/extraction.md#v0-真实产品验证)和 M2 已证明真实产品生成的公开样式、Token 引用类型和 xmlns 对工具可见。M3 复用该输入能力，以合成 fixture 验收新契约。fixture 使用自有生成器及定义方引用，生产代码和测试不依赖真实生态产品的类型名、命名空间或路径。
- 正式依据为[主题角色与规则](../../reference/agent-docs/theme-contract.md)、[知识模型](../../reference/agent-docs/knowledge-model.md)、[知识清单 schema](../../reference/agent-docs/knowledge-schema.md)、[产品配置](../../reference/agent-docs/narrative-contract.md#agentconfigjson)和[抽取期校验](../../reference/agent-docs/validation.md#抽取期)。发现契约冲突时，记录具体条款、影响范围和拟定的验收口径。

## 任务与依赖

| 任务 | 类型 | 所需前置产出 | 独立交付 |
| --- | --- | --- | --- |
| M3-01 固定 fixture 与字段口径 | 中立 | M2 验收、主题契约及 M1 读写器 | 可复用 fixture、输出样例和已确认的序列化口径 |
| M3-02 解析主题角色与符号 | 中立 | M3-01 的角色 fixture | 每编译共享的角色解析结果与可定位问题 |
| M3-03 读取主题文件与 AXAML | 中立 | M3-01 的输入样例、M2 的项目与产品归属 | 主题文件归属及按符号解析的 ControlTheme 候选 |
| M3-04 K24 Semantic Part | 中立 | M3-02 的 Semantic Part 角色 | `semanticParts[]` 与公开样式入口 |
| M3-05 K25 静态 Token | 中立 | M3-02 的 Token 角色、M3-01 的孤立 Token 字段 | 组件、独立与全局 Token 静态事实及引用枚举索引 |
| M3-06 K16 主题来源默认值 | 中立 | M3-03 的主题候选、M3-05 的引用枚举索引、M2 的属性事实 | 附在已有导出属性上的 `theme` 记录 |
| M3-07 K28 抽象模板 | 中立 | M3-03 的默认主题候选、M3-01 的截断口径 | `abstractTemplate` 与确定性截断 |
| M3-08 013–016 抽取期规则 | 中立 | M3-02 的映射问题、M3-05 的关联及入口检查 | 四条规则的诊断、位置和严重性测试 |
| M3-09 集成命令及回归 | 中立 | M3-04、M3-05、M3-06、M3-07、M3-08 的可消费结果 | 命令端到端清单、失败与重复运行验证、文档同步 |
| M3-10 NativeAOT 读取复验 | macOS arm64 | M3-09 候选、M2 已有冒烟入口 | 知识清单改变时验证原生往返；输入一致时引用已有验收 |

M3-01 固定输入后，角色解析与 AXAML 读取可以并行。M3-04、M3-05 共用角色解析，M3-07 只等 AXAML 输入与截断口径。共同修改点集中在 `KnowledgeContext`、贡献者清单和规则入口，由 M3-09 收口。经确认的字段口径供对应的读写及消费任务复用。各任务先写验收用例并确认预期失败，再实现并运行模块检查。

### M3-01 固定 fixture 与字段口径

- [x] 扩展 M2 的参数化 fixture，加入主题定义方、使用方、无角色的纯 Avalonia 产品、主题 AXAML 和一个自有生成器。生成器产出公开 Style、组件 Token 引用扩展及枚举，并证明这些类型来自本轮编译。定义方分别以源码项目引用和带程序集元数据的已编译引用验收。
- [x] 按用户在 2026-12-05 确认的口径同步契约与样例。孤立集合写可选的顶层 `standaloneControlTokens`，按文档注释 ID 排序，空集合省略。非法或缺失引用入口下只写可确认的静态事实，未解析的 `kindType` 省略。
- [x] 不支持的主题契约版本拒绝消费该程序集的角色映射，以 `ATOMUIAGENT013` 报告，命令退出仍由 `ruleSeverity` 决定。
- [x] K28 每个模板最多 16 层、256 个节点，根计第 1 层和 1 个节点。按源码子节点顺序保留，在发生省略的最近保留节点写 `truncated: true`。恰好达到上限且无遗漏时省略标志。

### M3-02 解析主题角色与符号

- [x] 在 Extraction 的 `Symbols/ThemeContract.cs` 读取当前编译和引用程序集的 `AssemblyMetadataAttribute`，识别 `AtomUIAgent.Theme.*` 与契约版本 1。按定义程序集身份绑定 Roslyn 类型或方法符号。产品生成类型与手写类型使用同一查询路径，配置作用域由符号决定。
- [x] 按角色组检查所需元数据及形状，保留可用的声明位置。缺版本、版本不支持、类型或方法解析失败交给 013，解析成功但形状不符交给 014。未声明主题角色是正常输入。已声明的 SnapshotProvider 在此只解析元数据，静态 Token 功能无需声明或调用快照入口。
- [x] `ThemeContractTests` 覆盖本程序集、已编译引用、无映射、只有 Semantic Part 的局部契约、开放泛型、缺版本、未知版本、无效类型或方法。不同程序集中的同名 CLR 类型按身份区分，结果不依赖引用加载顺序。各抽取任务复用同一角色结果。

### M3-03 读取主题文件与 AXAML

- [x] 在 Docs 按已加载程序集与产品归属选择文件。显式 `themeFiles` 使用仓库相对 glob，缺省时用该产品各项目目录下的 `**/Themes/**/*.axaml`。保留省略和显式空列表的区别，显式空列表表示本轮不读主题文件。重叠 glob 去重，按稳定的仓库相对路径传递。Extraction 消费文件路径与内容。
- [x] 在 Extraction 的 `Themes/AxamlThemeReader.cs` 按 XML 结构读取 `ControlTheme`、`TargetType`、资源键、Setter、选择器和 Template。使用 Avalonia 平台符号及编译中的 `XmlnsDefinition` 解析类型、属性与扩展，覆盖产品自有生成器产出的映射。抽取阶段只读这些静态输入。
- [x] `ThemeFileSelectionTests` 覆盖缺省、显式 glob、空列表、重复匹配和多产品归属。`AxamlThemeReaderTests` 覆盖命名空间前缀替换、生成后映射、同名不同 CLR 类型和错误 AXAML 的文件位置。按目标符号归属候选，保持源码及文件选择顺序可复验。

### M3-04 K24 Semantic Part

- [x] 在 `Contributors/SemanticPartContributor.cs` 读取导出组件上的已映射特性。允许多个声明，从构造函数第一个字符串参数或 `Name` 取部件名，输出契约定义的 `selectorClass`、`contractType`、`cardinality`、`customization`、`crossVisualRoot`、`runtimeCreated` 和源码显式 `since`。枚举按成员名称转换成固定的 schema 字面值。
- [x] 在组件所属程序集中查找按 `<组件名><部件名 PascalCase>Style` 命名的公开 Avalonia Style 派生类型，写入 `styleType` 的文档注释 ID。覆盖含路径分隔的部件名、产品生成的样式以及无样式部件。匹配入口必须满足程序集、公开性及基类三个条件。
- [x] `SemanticPartKnowledgeTests` 分别断言构造参数与 `Name`、各契约字段、枚举映射、多个部件、生成样式、缺样式时省略字段、其他程序集或非公开同名类型不被采用，以及未导出组件没有条目。K23 的既有 `templateParts[]` 继续回归。

### M3-05 K25 静态 Token

- [x] 在 `Contributors/TokenContributor.cs` 按角色发现组件 Token 集。收录公开实例属性的名称、类型和英文说明，基类链止于且排除 `TokenRootType`。同名覆写或隐藏用既有最近声明口径。可关联的集合以文档注释 ID 写到导出组件的 `controlTokens`，孤立集合走 M3-01 确认的独立字段，并为 015 提供问题记录。Token 输出沿用组件导出与排除边界。
- [x] 全局 Token 仅收录带 `TokenLayerAttribute` 的属性，将 `Seed/Map/Alias` 转换成 `seed/map/alias`。组件入口按同程序集的 `<X>TokenResourceExtension` 查找，经已映射的泛型基类取得实际引用枚举，填写 `kindType`。提供扩展符号与枚举成员的索引给 K16。引用枚举可以同时含全局与组件成员。
- [x] `TokenKnowledgeTests` 覆盖基类中止、最近声明、非公开与静态属性过滤、三个全局层级、孤立 Token 集读写、生成的引用扩展、任意合法的枚举名称和混合枚举。遗漏组件 Token 时记录缺失。断言清单只含静态事实，计算表达式、数值、取值组合仍由各自阶段管理。

### M3-06 K16 主题来源默认值

- [x] 在现有属性贡献者之后运行 `ThemeDefaultsContributor`，用已解析的 ControlTheme 目标和 Setter 属性符号关联已有导出属性。保持 M2 的 `register → override` 次序，再附加 `theme`。直接 Setter 写可确认的字面值，`^[Property=Value]` 嵌套样式写 `condition`，如 `[SizeType=Large]`。
- [x] 用 M3-05 的索引解析 xmlns 指向的 Token 标记扩展及相应的枚举成员，写 `tokenRef` 为 `<枚举短名>.<成员名>`。其他嵌套选择器确实设置该组件属性时，仅写 `source=theme`。无法归属到组件属性、复杂绑定或无法解析的 Token 引用保留可确认的事实，值字段按契约省略。
- [x] `ThemeDefaultsKnowledgeTests` 覆盖直接字面值、条件、全局与组件 Token、同名或未知扩展、复杂选择器的无值记录，以及模板子节点的 Setter 不误挂到组件。没有主题角色映射的产品保留 M2 的注册值和覆盖值。

### M3-07 K28 抽象模板与截断

- [x] 在 `AbstractTemplateContributor` 选择目标恰为该导出组件的默认主题。验收以与 `TargetType` 解析到同一组件符号的类型资源键为默认项，并区分命名变体及基类主题。多个候选都符合默认条件时记录可定位的冲突证据。主题资源键写入 `abstractTemplate.theme`。
- [x] 从 ControlTheme 的 Template 内容输出实际元素树。节点写已解析的类型 ID 和源码中的 `Name` 或 `x:Name`，具名节点标为 `internal-observable`。属性容器、资源与 Setter 作为 XML 结构处理，实际子元素按出现顺序保留。应用 M3-01 确认的深度、总节点预算与截断口径。
- [x] `AbstractTemplateKnowledgeTests` 覆盖默认主题、命名变体、多个候选、属性容器、具名和匿名节点、深度与节点上限各自的临界及超出值，以及截断后重复输出。K28 按 K27 用于说明结构。只有 Avalonia 平台主题时也应能生成可解析的 K28 节点。

### M3-08 013–016 抽取期规则

- [x] 在 `Rules/ThemeContractRules.cs` 和 `Rules/TokenSetRules.cs` 复用 M3-02 和 M3-05 的问题结果，接入工具侧 `RuleRunner`。源码声明使用实际位置，引用元数据没有源码位置时在诊断中写明真实定义方程序集、角色或 Token 集。
- [x] 按表为每个 ID 各写命中和合规用例；使用已有 `ruleSeverity` 测试默认警告和升格错误。定义方将 013、014 配为错误时，`extract` 非零退出且保留旧清单。015、016 在警告下保留可确认的静态事实。普通产品编译仍沿用产品自己的诊断路径。

| ID | 必测命中 | 必测合规与定位 |
| --- | --- | --- |
| 013 | 有角色但缺版本、版本不支持、类型或方法解析失败 | 无角色、正确本地或引用映射通过。命中定位到声明方，引用时包含定义程序集身份。 |
| 014 | 类型可解析，但特性用途、构造参数、同名属性类型、枚举或泛型形状不符合角色契约 | 合法角色、可选参数缺省通过。命中指向不合规声明或角色。 |
| 015 | 组件 Token 集在本程序集内找不到约定的同名组件 | 正确关联通过。其他程序集的同名组件不参与关联。诊断指向 Token 集，并断言孤立事实仍在。 |
| 016 | 缺约定的扩展、扩展的封闭泛型不符，或引用枚举缺该集合的 Token 名 | 生成的有效扩展、含全局成员的完整枚举通过。命中指向 Token 集或对应入口，列出缺失成员。 |

### M3-09 命令接线与端到端验收

- [x] 接入 `KnowledgeContext`、内置贡献者和规则注册。基础属性先于主题默认值，角色与 Token 入口解析先于消费，全部主题事实先于产品插件。沿用 M2 的输出事务和标准版本。
- [x] 用同一参数化 fixture 经正式 `atomui-agent-docs extract` 生成清单，读取并逐字段对照四类知识。两次产物逐字节相同。错误角色配为错误时验证非零退出及旧清单完整。另加无角色产品作对照。
- [x] 合批运行全解决方案构建与测试，核对 M2 基线回归。同步工具文档中的已实现范围、模板上限和输出行为，并向 M4 交接新增静态字段及 ID 对接说明。

### M3-10 NativeAOT 读取复验

- [x] 如 schema 或 Knowledge 读写实现有变，在已有 AOT 冒烟入口加入能触及变化的主题清单，例如独立 Token 集。使用 M3-09 同一候选在 `osx-arm64` 发布与运行，比较 UTF-8 往返字节，要求零 AOT/裁剪警告、退出 0。若相关源码与构建输入和 M2 一致，引用其有效证据并记录比对。

## 验收标准与证据

| 验收线 | 归属 | 通过条件 |
| --- | --- | --- |
| 角色与文件输入 | M3-02、M3-03 | 本地和引用解析正确，生成类型可见，主题文件进入对应产品，AXAML 按符号解析。 |
| K24 和 K25 | M3-04、M3-05 | 部件字段及公开入口正确，组件、独立和全局 Token 静态事实可读，引用枚举从实际泛型符号取得。 |
| K16 和 K28 | M3-06、M3-07 | 默认值顺序、条件和 tokenRef 正确。默认模板、具名节点及截断边界符合已确认口径。 |
| 诊断及输出状态 | M3-08、M3-09 | 013–016 分别有正反用例，严重性可配置，错误保留旧清单，产品常规编译行为通过对照。 |
| 候选回归与兼容性 | M3-09、M3-10 | 全方案零警告、测试全绿，两次 fixture 清单逐字节一致。读取路径有变时具备同一候选的 AOT 证据。 |

源码收敛后合批执行：

```bash
dotnet build AtomUI.Tools.slnx -c Release -warnaserror
dotnet test AtomUI.Tools.slnx -c Release --nologo
git diff --check
```

M3-10 需要复验时，使用现有冒烟项目执行 `dotnet publish tests/AtomUI.Tools.Agent.Knowledge.AotSmoke -c Release -r osx-arm64 -o .artifacts/verification/m3/aot-smoke -warnaserror` 并运行原生程序。原始证据统一放在忽略的 `.artifacts/verification/m3/`，记录任务 ID、候选源码指纹、环境、执行命令、清单哈希、实际覆盖及诊断。路线图引用本计划的验收结论。

## 2026-12-05 执行与验收

**结论**　M3 通过。验收基于当前 `release/1.0` 的 `7baa88a` 加本次工作区实现，在 macOS arm64、.NET SDK `10.0.403` 上执行。工作区输入指纹、命令日志及 fixture 清单统一记录在本地 `.artifacts/verification/m3/`，以 `evidence.log` 为索引。

**确认依据**　用户明确「孤立 Token 集用可选的 standaloneControlTokens，K28 上限为 16 层、256 个节点，不支持的契约版本拒绝消费该映射，是否退出按 ruleSeverity 决定。」正式字段、映射行为和截断上限已分别同步到 Reference 与抽取工具文档。

| 验收项 | 结果 |
| --- | --- |
| 角色、文件与新增事实 | 合成 fixture 通过本地和已编译引用的角色解析、生成的公开样式及引用枚举、产品级文件归属。命令清单覆盖 K16、K24、K25 静态部分、K28，实际包含孤立 Token 集。两次命令输出逐字节一致。 |
| 诊断与失败状态 | 013–016 的命中、合规及定位用例通过。实际命令在 013 为警告时拒绝消费该映射并继续，在升为错误时退出非零并保留旧清单。 |
| 全仓回归 | Release 构建 0 警告、0 错误。366 项测试通过，0 失败、0 跳过。其中 Knowledge 40、Extraction 172、Docs 25、LLMsGenerator 129。 |
| NativeAOT | `osx-arm64` 发布零 AOT/裁剪警告，程序退出 0。实际执行了三种格式的 UTF-8 逐字节往返，知识清单样例含 `standaloneControlTokens`。 |

**M8 前置**　仓库侧的 M3 主题抽取前置已满足。只读核对相邻 AtomUI 检出 `5026e4427` 时，尚未发现常设主题角色声明、导出声明或产品配置。真实产品仍按 M8 核对 S4/S6 的角色、快照入口与产品接入，以及其余里程碑。M4 可以按清单中的独立 Token 集文档 ID 合并后续产物。
