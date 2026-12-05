# M4 产品知识包合并实施计划

## 目标、输入与交付

在当前 `release/1.0` 实现 Agent 文档管线的合并阶段。交付可由 M5 调用的 Input 层、用于本地核对的 `bundle` 和用于发布方准备库输入的 `plan`。每个选中产品生成一份通过结构与等级校验的 `bundle.json`。Agent 文档库对这两个命令是只读输入。渲染、写入库及重建入口归 M5，Token 快照执行归 M6，Git 检出、推送和重试归 M7。

- [M1 验收](2026-12-04-m1-knowledge-model-alignment.md#2026-12-05-执行与验收)提供 JSON 模型、确定性读写、`BundleValidator` 和快照结构校验器。
- [M2 验收](2026-12-05-m2-extraction-host-migration.md#2026-12-05-执行与验收)提供命令入口、配置读取、程序集清单和 XLIFF 工具。复用 `AgentConfigReader`、`KnowledgeJsonReader`、`XliffDocument` 及成员译文适用规则。
- [M3 验收](2026-12-05-m3-theme-knowledge-extraction.md#2026-12-05-执行与验收)提供含 `standaloneControlTokens` 的清单和 366 项通过的回归基线。开工时核对该验收指纹或后续等价提交。Token 合并用 M1 格式的 fixture 快照独立验收，与 M6 的执行开发可并行。
- 以[产品配置与叙述](../../reference/agent-docs/narrative-contract.md)、[合规等级](../../reference/agent-docs/conformance.md)、[知识包 schema](../../reference/agent-docs/bundle-schema.md)、[版本比对](../../reference/llms/repository-layout.md#版本比对)、[依赖版本解析](../../reference/llms/consumer-contract.md#版本解析)和[三级 manifest](../../reference/llms/manifest-schema.md)为准。新增字段与命令参数在实现前写入对应契约。

## 任务与依赖

| 任务 | 类型 | 消费的前置产出 | 独立交付 |
| --- | --- | --- | --- |
| M4-01 固定合并接口与 fixture | 中立 | M1–M3 验收、正式契约 | 一套合成产品与文档库输入，明确新增字段、命令和快照归属 |
| M4-02 产品与程序集归属 | 中立 | M4-01 输入样例、M2 配置与清单 | 产品分区、实际版本、程序集和包所有者索引 |
| M4-03 库目录与只读加载 | 中立 | M4-01 三级 manifest 样例、M4-02 版本语义 | 可校验的库快照、时点清单与知识包读取 |
| M4-04 跨产品依赖 | 中立 | M4-02 所有者索引、M4-03 版本目录 | 本轮产品拓扑顺序、外部版本选择及外部类型索引 |
| M4-05 计算 `since` | 中立 | M4-02 产品版本、M4-03 历史包读取、M4-01 条目身份 | 唯一基准版本、继承结果与首个收录语义 |
| M4-06 叙述、指南、规则和示例 | 中立 | M4-01 输入契约、M4-02 产品路径 | 可定位的本地叙述、示例及规则模型 |
| M4-07 合并成员说明译文 | 中立 | M4-01 稳定说明身份、M2 的 XLIFF 工具 | 确定性的本地化文本与过期、缺失诊断 |
| M4-08 静态 Token 与快照 | 中立 | M4-01 知识包字段和快照归属、M4-02 所有者索引、M4-04 依赖身份 | 本地 Token、独立 Token 集、外部取值及读取、验证支持 |
| M4-09 稀疏检出 `plan` | 中立 | M4-02 至 05 的归属、版本和历史选择逻辑 | 只读且稳定的路径清单、库输入指纹、待写边界 |
| M4-10 组装与 `bundle` 验收 | 中立 | M4-02 至 09 的可消费接口 | 按等级组装、批量输出、完整与稀疏双路径验收 |
| M4-11 NativeAOT 读取复验 | macOS arm64 | M4-10 的已验收候选、M3 原生冒烟入口 | 实际候选新增知识包字段的原生往返证据 |

M4-01 固定边界后，产品归属、叙述读取和译文可独立推进。M4-05 与依赖拓扑共用版本比较，分别选择历史与依赖版本。M4-09 与 `bundle` 共用选择器，M4-10 集中接线。知识包字段由 M4-08 负责，CLI 参数与入口由 M4-10 统一，计划路径集合由 M4-09 负责。任务按先写失效用例、再实现、再运行对应模块检查执行。全量回归、稀疏对照和 AOT 在候选收敛后合批。

### M4-01 固定接口与验收 fixture

- [x] 使用同一套合成仓库配置覆盖两个本轮产品、多个程序集、一个忽略项，以及一个库内依赖产品。库 fixture 包含首次发布、`6.1.4`、`6.1.5-preview.1` 与 `7.0.0`，产品知识清单、叙述、示例、XLIFF 和独立 Token 集都来自这套输入。故障场景通过替换单个输入派生。
- [x] 命令保留现有 `plan <仓库根> <库根>` 入口，并与 `bundle <仓库根> [<库根>]` 共用工作目录、重复产品过滤及期望版本的解析。建议支持 `--work-dir`、可重复的 `--product` 和可选 `--product-version`。`bundle` 默认输出到工作目录下 `bundles/<Product>/<version>/bundle.json`，省略库根表示离线无历史。源提交为可选的 `--source-commit`，由调用方按实际检出填入。`plan` 在标准输出交付确定性 JSON，字段为 `readPaths`、`writeDirectories` 和 `manifestFingerprint`，诊断单独写出。`bundle --plan <json>` 核对目录指纹和选择结果。
- [x] **2026-12-05 定稿。** v1 新增可选顶层 `standaloneControlTokens`，沿用 M3 的 ID，并增加所属程序集及本地化说明。快照按取值产品从 `<work-dir>/tokens/<Product>/token-values.json` 读取。单产品仓库缺少其产品路径时兼容根级 `token-values.json`。多产品仓库筛选单个产品时沿用该产品路径。M4 fixture 直接提供 M1 格式快照，M6 沿用已更新的主题契约。

### M4-02 产品及程序集归属

- [x] 在 `Input/Merge/ProductPartition.cs` 对每份 `<work-dir>/knowledge/*.knowledge.json` 使用清单 `assembly.name` 确认身份，收集路径及版本用于诊断。配置中的程序集只归一个产品或显式忽略。未归属输入、重复清单、归属和忽略冲突、选中产品缺少所需程序集均报错。显式产品过滤只要求所选产品的清单齐备，仍校验实际读到的输入归属。
- [x] 选中产品的清单使用相同的标准版本、抽取器身份与版本及产品版本。产品版本保留 SemVer 原文，`--product-version` 仅校验。复用 P1 已有的 `ProductVersion` 比较逻辑，将公共逻辑放到共享位置，保持 P1 的调用行为与测试。一个包可包含同产品的多份程序集，包 ID 的产品所有者必须唯一，承载包必须属于该产品。
- [x] `KnowledgeBundleCommandTests` 的分区用例 覆盖完整与子集、显式忽略、未知/重复清单、缺清单、不同版本与抽取器、同包多程序集、跨产品包归属冲突。重排清单文件名与目录枚举顺序，得到同一归属结果。输出 `bundle.assemblies` 只包含本产品程序集。

### M4-03 读取 Agent 文档库

- [x] 在 `Input/Merge/LibraryReader.cs` 从库根 manifest 取得包 ID 到产品的映射，再读产品级 manifest 的版本、`latest` 和版本级 manifest 路径。一个逻辑库输入固定为同一快照。记录参与选择的 manifest 指纹，供稀疏检出和重跑核对。
- [x] 读取选中的版本时核对 manifest 与知识包的产品、版本、schema 和路径边界，按 manifest 规范核对字节数及 SHA-256。版本已登记但所需文件未检出时，列明路径并失败。损坏文件或未知 schema 也失败。有效目录中不存在符合条件的版本由选择阶段按缺少历史或依赖降级规则处理。离线 `bundle` 显式省略库根，`plan` 的空库通过合法空目录清单表达。
- [x] `KnowledgeBundleCommandTests` 的库读取用例 覆盖空目录清单、三级 manifest、相对路径规范、产品及版本不一致、已登记但未检出、内容哈希不一致、未知 schema 和同一库快照。只读操作前后库文件清单与内容哈希一致。

### M4-04 跨产品依赖与排序

- [x] 合并本产品程序集的 `dependencies`，同包同版本去重，冲突版本报告两侧来源。同产品内依赖从对外 `dependencies[]` 省略。包所有者首先由本轮配置和清单证实，其余从库级 manifest 的 `packages` 识别。对不同产品宣称同一包的情况报归属冲突。
- [x] 选中产品按本轮依赖建有向图，被依赖产品先合并并可供之后的产品读取。无边时按稳定产品 ID 排序，发现环时输出完整闭环路径。显式子集只生成所选产品。未选中的同仓库依赖按已发布快照解析，不隐式发布。给定包版本，优先精确匹配，否则只回退到同 `major.minor`、不高于目标的最高正式版。本轮候选也遵守同一规则，同一版本时使用本轮已生成的知识包。
- [x] 保留请求的 `dependencies[].version`，分开记录实际 `product`、`productVersion`。按所选包中的程序集与文档注释 ID 找到可链接的 `externalTypes`，保留来源符号版本和已解析文档产品版本的区别。无匹配时保留本地事实并报告降级，省略无效版本或链接。外部 Token 集按已证实的依赖归属。公开产品只链接可公开的知识目标。
- [x] `KnowledgeBundleCommandTests` 的依赖用例 覆盖本轮拓扑与闭环、精确预发布、同 minor 正式回退、同 major 不同 minor 不回退、缺产品、缺版本、子集引用库和同类型名在不同程序集中的分辨。

### M4-05 `since` 及历史基准

- [x] 在 `Input/Merge/SinceCalculator.cs` 为每个产品只选择一个基准。取库内 SemVer 低于当前版本的最高正式版，排除预发布和当前版本，跨 minor/major 依然按此比较。无基准时省略 `provenance.sinceBase`，未显式声明的条目取当前版本。已有基准而其文件缺失或不合法时按 M4-03 失败。
- [x] 源码显式 `since` 优先。其余事实按身份匹配基准。已存在则继承 `since`，旧基准包中有该条目但缺 `since` 时，使用基准版本作为可证的最早版本。基准中没有该条目时取当前版本。组件、数据类型及成员按文档注释 ID 匹配。Semantic Part 用组件 ID 加部件名，组件与孤立 Token 用 Token 集文档 ID 加 Token 名，全局 Token 用声明程序集加正式名称。版本后缀只在确认声明程序集和符号身份一致后用于归一化匹配，写出的 ID 保留原表示。已确认的内部模板节点保持结构说明字段。
- [x] `KnowledgeBundleCommandTests` 的历史用例 覆盖补发 `6.1.5` 时以 `6.1.4` 为基准，即使目录 latest 为 `7.0.0`。另覆盖预发布不可作基准、跨 minor 的合法基准、首次收录、显式版本优先、历史条目无 `since`、基准中没有的条目、外部依赖版本后缀变化和孤立 Token 成员延续。渲染层用 `sinceBase` 判断首个收录的显示方式。

### M4-06 读取叙述、产品指南与规则

- [x] 按产品 `narrativeRoot` 读取 Markdown frontmatter、章节与译本，保留仓库相对路径及诊断行列。按文档注释 ID 绑定本产品导出组件，一份叙述覆盖多个组件时，仅第一个写 `narrative`，其余用 `narrativeOf`。读取 `setup`、`theming`、版本迁移指南和带稳定 ID 的规则。译本与主件的结构化 ID 对齐，正反例一致。
- [x] 使用行内代码节点解析 API 引用，覆盖文档注释 ID、类型及成员、AXAML xmlns 前缀和 Token 引用枚举。依据本产品及已解析依赖的结构化事实判断。不存在、重复或歧义时报告输入位置和候选。弃用检查复用清单事实。
- [x] `KnowledgeBundleCommandTests` 的叙述、指南和规则用例 验证字段、章节、译本绑定、摘要限制、`narrativeOf`、命名空间消歧、围栏边界、正反例冲突和弃用引用。L2 和 L3 的必填及覆盖由 M4-10 统一执行。

### M4-07 读示例并合并成员译文

- [x] `ExampleReader` 按示例根识别标记、各语言标题、配对 `.axaml/.axaml.cs` 和 `setup-program` 的 `Program.cs`。保留示例 ID 与文件顺序，规范换行，只收录被引用的示例。M4 检查静态约束及引用存在，工程编译结果沿用发布与 PR 的验收入口。
- [x] `TranslationMerger` 复用 XLIFF 读取和成员适用范围。对照 `<source>` 与当前英文 `<summary>`，过期译文不并入，英文原文保留。文本按产品默认语言与声明顺序写出，外部继承成员按契约允许回退。L2 检查已有译文是否过期，L3 另外检查应有译文是否齐全。
- [x] `KnowledgeBundleCommandTests` 的示例和译文用例 覆盖缺失或重复示例 ID、只收录引用项、文件顺序、公开 API 边界、过期与缺失的区分、外部继承回退及实际语言顺序。

### M4-08 合并 `standaloneControlTokens` 和快照

- [x] M3 的孤立集合按 `id` 写入知识包可选顶层字段，附加 `assembly`，保留静态属性与 Token 类型，说明按知识包语言规则转换。独立条目不填组件 `identity`，清单中缺失的 `kindType` 仍省略。校验组件内与独立集合的 ID 冲突。
- [x] 组件内集合和独立集合均用文档注释 ID 匹配该产品快照的 `controlTokens`，再按 Token 名合并 `values`。全局 Token 的名称只在该取值产品范围内解释，沿用快照 `variants` 的顺序、维度与默认条目。各等级的产品声明 Token 集时均须提供该产品快照。按契约允许省略无法表示的单个取值。非法组合键和无法归属的集合应有可定位诊断。
- [x] 本产品为依赖产品定义的集合提供取值时，写到本产品的 `externalTokenValues`，记录依赖的实际产品和文档版本。依赖的集合可以位于组件内或独立集合中，定义方包保持原样。依赖文档暂缺时，沿用依赖解析的警告和降级口径。
- [x] 更新 `BundleDocument`、读写器、结构校验器与 schema 示例。`BundleStandaloneTokenTests` 和 `KnowledgeBundleCommandTests` 的 Token 用例 验证有值或个别取值缺省、ID 冲突、两个产品同名全局 Token、快照缺失或归属冲突、外部孤立集合及未知变体。旧知识包仍可读，空集合省略。孤立成员的 `since` 沿用 M4-05 的身份索引。

### M4-09 稀疏检出 `plan` 的范围

- [x] `Commands/PlanCommand.cs` 从配置和已选程序集清单取得版本、包归属和请求的依赖，再从库内 manifest 做选择。与合并共用归属、拓扑和版本选择逻辑。`readPaths` 输出第二阶段按需读取的库相对文件路径，`writeDirectories` 单独列目标版本目录。路径用 `/`，排序稳定且去重。
- [x] `manifestFingerprint` 记录参加选择的目录清单身份，第二阶段可核对输入。M7 负责固定两阶段使用同一库提交，并在推送冲突后用新快照重新规划。目录指纹用于核对目录，版本级 manifest 的哈希用于验证实际知识包内容。
- [x] 规划阶段通过版本级 manifest 的约定位置及固定 `bundle.json` 文件名列出负载路径。后续读取核对版本 manifest 的 `bundle.path`、哈希及版本身份。

| 阶段 | 路径范围 | 用途与边界 |
| --- | --- | --- |
| 首次目录检出 | 库根 `manifest.json` 与登记的产品级 `manifest.json`。现有发布流程已取出的所选产品版本级 manifest 可继续复用。 | 解析包归属、`latest` 与已有版本，规划本身不读知识包。 |
| 第二次按需检出 `readPaths` | **`since` 基准、库内已选依赖版本、已有同 ID 产品的 latest 归属版本**，分别列其版本级 `manifest.json` 与 `bundle.json`。 | 同一文件承担多个用途时只列一次。首次收录、本轮内存依赖及无可用库内版本时按各自规则省略。 |
| 目标目录 `writeDirectories` | 仅列所选产品的 `<Product>/<version>/`。 | 目录不存在是正常情况。M5 消费该边界并执行不可变目录、重新渲染和强制重建检查。 |
| 范围之外 | 其余历史知识包、无关产品的版本文件、已有页面和示例。 | M4 合并只消费足够的结构化输入。M5 的入口重建及发布文件校验由 M5 验收覆盖。 |

- [x] `KnowledgeBundleCommandTests` 的规划用例 验证补发 `6.1.5` 同时纳入 `6.1.4` 基准和 `7.0.0` 的归属读路径，以及依赖选中的精确或回退版本。验证仅有 manifest 的首阶段可以规划，路径去重，内存依赖无需检出，产品子集只覆盖其所需路径，已登记但未检出的路径可定位。消费已生成计划时，目录指纹变化须重新规划。对比同一快照的完整与稀疏输入，知识包逐字节一致。

### M4-10 组装、等级校验与 `bundle` 命令

- [x] `BundleBuilder` 以已验证的分区构造每产品模型，CLI 与 M5 共用合并入口。合并各程序集的扩展描述与文档级扩展，相同定义或值去重，冲突时报告两侧来源。本轮依赖按先后顺序作为内存包提供。发布归属校验读取最新版本的 `provenance.repository`，即使补发版本的 `since` 基准更早也执行。`--source-commit` 使用调用方明确传入的实际源码提交，缺省按 schema 省略。M7 从实际检出的 HEAD 传入。
- [x] 叙述和译文模块执行等级门槛，`BundleValidator` 负责结构校验。L1 验收事实与适用快照。L2 增加叙述覆盖、必填章节、引用、规则、弃用及已有译文的过期校验。L3 再校验示例、全部声明语言的译文及适用的迁移说明。最后调用 `BundleValidator` 校验程序集、条目、引用及取值组合。
- [x] `Commands/BundleCommand.cs` 缓冲所有所选产品的结果，通过校验后提交本轮工作目录产物。任一产品失败或写入失败时保留上次有效结果，并报告产品、来源路径和原因。输入的 Agent 文档库及工作目录内非目标文件原样保留。
- [x] `KnowledgeBundleCommandTests` 的 CLI 验收 从实际命令入口覆盖两个产品、孤立 Token、外部依赖、不同的基准与 latest、首次收录、历史源码来源、L1/L2/L3、扩展冲突和输出恢复。完整库和仅按 `plan` 准备的库各运行两次，输出与哈希逐字节一致。错误输入退出非零且保留上次有效知识包。

### M4-11 读取兼容性与 NativeAOT

- [x] 用 M4-10 同一候选跑全方案回归。验证 v1 旧知识包继续可读，新增的独立 Token 集没有时省略字段。把含独立 Token 集、所属程序集、静态说明和取值组合的知识包加入现有冒烟入口。
- [x] 在 macOS arm64 发布并运行现有 NativeAOT 冒烟项目。要求知识清单、含新增字段的知识包和 Token 快照均逐字节往返，发布零 AOT/裁剪警告，退出 0。

## 验收与证据

| 验收线 | 归属 | 通过条件 |
| --- | --- | --- |
| 归属和依赖 | M4-02、M4-03、M4-04 | 清单均有明确归属，同产品版本一致，跨产品拓扑与版本解析可复验，歧义与损坏数据可定位。 |
| 历史与 Token | M4-05、M4-08 | 基准选择和成员身份正确，孤立集合落包并可读，独立与外部取值依产品及 ID 对接。 |
| 叙述与合规 | M4-06、M4-07、M4-10 | 结构、等级、译文、示例和规则校验命中各自正反用例，失败保留已有结果。 |
| 稀疏与命令 | M4-09、M4-10 | 补发试例同时读取历史基准和最新归属包。计划没有无关页面路径，完整与稀疏输入输出一致。 |
| 全仓及消费兼容 | M4-11 | 构建零警告，测试全绿，NativeAOT 同一候选通过逐字节往返。 |

源码收敛后的合批验收命令如下。

```bash
dotnet build AtomUI.Tools.slnx -c Release -warnaserror
dotnet test AtomUI.Tools.slnx -c Release --no-build --nologo --logger 'console;verbosity=detailed'
dotnet publish tests/AtomUI.Tools.Agent.Knowledge.AotSmoke -c Release -r osx-arm64 -o .artifacts/verification/m4/aot-smoke -warnaserror
.artifacts/verification/m4/aot-smoke/AtomUI.Tools.Agent.Knowledge.AotSmoke
git diff --check
```

证据集中在本地忽略目录 `.artifacts/verification/m4/`。记录任务 ID、候选源码指纹、环境、库快照和目录指纹、命令及退出码、路径集合、知识包哈希与实际覆盖。M4 验收后，M5 消费同一合并入口，M7 消费 `plan` 的路径集合及固定快照约定。


## 2026-12-05 执行与验收

**结论**　M4 通过，M5 可放行。候选基于 `release/1.0` 的 `7baa88a` 与当前工作区，使用 macOS arm64、.NET SDK `10.0.403`
和 Git `2.51.0`。开工前核对了 M3 通过候选的源码指纹。原始命令日志、候选指纹及验收索引位于
`.artifacts/verification/m4/`，入口为 `evidence.log`。

| 任务 | 实测结果 |
| --- | --- |
| M4-01 至 M4-05 | 通过合成仓库和库目录执行 CLI。两个产品、同包多程序集、显式忽略、版本和归属错误均有用例。补发 `6.1.5` 使用正式的 `6.1.4` 计算 `since`，读取 `7.0.0` 校验发布仓库。覆盖依赖排序、环、子集、精确预发布、同 minor 回退、缺依赖降级及历史继承。 |
| M4-06 至 M4-08 | L1、L2、L3 用例通过。验证了叙述、规则、反引号引用、废弃 API、示例和 XLIFF 的合并，以及缺少迁移指南和过期译文的失败路径。两个产品各从自身快照读取同名全局 Token，独立集合保留声明程序集并承接历史值。依赖产品的集合可有本产品提供的 `externalTokenValues`。 |
| M4-09 至 M4-10 | `plan` 仅用库根和登记的产品 manifest 生成计划。用同一 Git 索引检出所列的 6 个文件，完整输入与稀疏输入各运行 2 次，对两个知识包分别做字节比较。目录变化使旧计划失效。只读库哈希前后一致，失败用例保留已有输出。 |
| M4-11 | Release 构建 0 警告、0 错误。404 项测试通过，0 失败、0 跳过，其中 Knowledge 41、Extraction 172、Docs 62、LLMsGenerator 129。macOS arm64 NativeAOT 发布零 AOT/裁剪警告，原生进程退出 0，知识清单、含孤立 Token 集的知识包和取值快照逐字节往返通过。 |

第二阶段检出 `Core/6.1.4/`、`Core/7.0.0/`、`Utilities/6.1.3/` 各自的 `manifest.json` 和 `bundle.json`。写目标为
`Core/6.1.5/` 与 `Design/6.1.5/`。目录指纹为 `0ef568434b96425c7e90274ec2705b3f2ef0950e8e3b5a094ed9a13d12e67022`。

| 产品 | 每份知识包字节数 | 完整与稀疏输入共同的 SHA-256 |
| --- | ---: | --- |
| Core | 1632 | `cd0c80dc605441c9f1d7e054ba7a33f9a390524d361d2de4d45e0d45158bd5ea` |
| Design | 1352 | `b5d39d9d2c025cddeacffed55e61048191cd1374b1fb2b07889db26c4c371607` |

**M5 放行边界**　M5 可编写实施计划并接入 `bundle` 和 `plan`，启动无 Token 的渲染与发布验收。含 Token 的端到端
`run` 联调仍以 M6 的快照命令为前置。M4 以合成库验证两阶段路径和字节一致性，M7 验收真实库的 Git 提交固定与发布流程。
