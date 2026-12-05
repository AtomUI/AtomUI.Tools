# M5 渲染与发布实施计划

## 目标与验收顺序

- 复用已验收的 M4 合并逻辑。以 v1 `BundleDocument` 为页面唯一事实来源，从当前分支完成内存渲染、三级 manifest、本地发布与只读校验。M4 的 404 项测试及完整与稀疏合并证据是开工基线，M5 对新增的页面和发布边界单独取证。[M4 实测记录](2026-12-05-m4-knowledge-bundle-merge.md#2026-12-05-执行与验收)
- 第一轮用**无 Token** 的合成仓库与文档库验收 `generate → verify`、`run`、重渲染、强制重建和本地文件集导出。Token 渲染器用构造或 M4 已验证的 v1 知识包独立验收。真实快照进入一键流程的联调等待 M6，详见 [M6 联调](#m6-联调)。
- P1 在新入口、发布边界和保留用例通过后退役。M7 负责真实库 Git 检出、提交、推送、冲突重试与发布演练。M8 负责首个真实产品试点。当前范围为本地文档产物，包内目录的实际 NuGet 集成、发布、`design.md` 及外部仓库迁移沿用后续安排。
- 实现遵照 [工具链架构](../../tools/architecture.md)、[页面模板](../../reference/agent-docs/page-template.md)、[库布局](../../reference/llms/repository-layout.md)、[manifest schema](../../reference/llms/manifest-schema.md)、[消费契约](../../reference/llms/consumer-contract.md) 与 [发布说明](../../tools/agent-docs/publishing.md)。实施与验收结果见本文末尾。

## 任务与依赖

| 任务 | 前置与实际消费的产物 | 交付和独立验收 |
| --- | --- | --- |
| M5-01 固定接口与 fixture | M4 的模型、目录读取、合并与计划 | 分层接口、命令参数及两个仓库的一套合成输入。原 P1 与 M4 有效证据登记到对应任务 |
| M5-02 页面模型与通用渲染规则 | 01 的知识包输入与语言用例 | 页面组织、路径规划、语言回退、章节数据和 Markdown 转义 |
| M5-03 组件页与语义页 | 02 的页面和章节模型 | 控件正文、item 合并、语义部件和已抽取的模板 |
| M5-04 服务、API、指南与规则 | 02 的页面和章节模型 | 服务、helper、setup、theming、rules 与 migration 页 |
| M5-05 Token 页面与组件 Token 列 | 02 的页面模型、03 的样式章节接口 | 用已有格式知识包验证展示，无需 M6 |
| M5-06 llms.txt 与聚合 | 03、04 的页面集合。05 提供含 Token 分支的可选页面 | 三级入口的索引构造器和三种聚合。先验收无 Token |
| M5-07 三级 manifest 与库视图 | 01 的目录边界，06 的索引顺序和页面元数据 | 三级读写、哈希及 latest 选择，生成完整与稀疏发布清单 |
| M5-08 发布事务及写入边界 | 07 的库视图和候选文件集 | 新版本发布、受限清理、失败恢复、只读旧版本和其他产品 |
| M5-09 重新渲染、强制重建与本地包内目录 | 05 的可选 Token 输出、07 的 manifest 与 08 的提交边界 | 三种发布模式及缓存发现证据，版本文件集本地导出 |
| M5-10 `generate` 与 `verify` | 06–09 的渲染、发布模式与目录边界，M4 合并逻辑 | 命令级无 Token 发布、只读验收及完整与稀疏对照 |
| M5-11 无 Token `run` 与多仓批次 | 10 的命令服务，M2 抽取、M4 拓扑和 08 的事务 | 多个仓库共用流程，真实源提交记录、脏工作区限制、批次失败复验 |
| M5-12 P1 退役及无 Token 验收 | 10、11 的端到端证据，02–09 已迁入的共享能力和用例 | 旧工具退役，统一文档入口，完成 Release 构建及全量回归 |
| M5-13 含 Token `run` 联调 | 05、11 的接口与无 Token 基线，M6 的快照命令及来源校验 | 两产品真实计算的 fixture 快照走完整管线。结果交 M7 发布演练 |

任务为中立型，本轮计划的本地目标环境沿用 M4 的 macOS arm64 与仓库 `global.json` 所定 SDK。执行时先写失效用例，再实现并运行对应模块测试。03 与 04 共用 02 的接口，可以独立推进。06、07 先用无 Token 候选合并接口，05 的局部用例与之独立。08 统一拥有发布写入边界，09–11 复用它。昂贵的全方案回归和工具包检查安排在退役候选收敛后。主工程沿用当前分支与工作目录。

## 详细步骤与验收

### M5-01 固定接口与 fixture

- [x] 复用 M4 的合成知识清单、库目录和 M2 抽取 fixture。用同一驱动生成两份无 Token 产品输入，覆盖双语的 control、item、service、helper、公开数据类型和枚举、指南与规则、L1 降级和一处语言缺失。补齐历史正式版、预发布、其他产品与库内非生成文件。用参数变化派生首次发布、补发、脏工作区、损坏文件及写入故障，复用同一组产物。
- [x] 明确边界为 `Input → Pages → Render → Publish`。Render 返回带路径、语言、章节 ID 和 UTF-8 内容的内存文件集。Verify 消费该文件集与只读库视图。把 M4 组包循环提为可供命令共享的入口，保留 `bundle` 的现有输出与 `plan` 的合并路径约定。渲染或重渲染可关闭产品源码访问。
- [x] 固定命令参数草案。沿用 `--work-dir`、重复的 `--product`、`--product-version`、`--source-commit` 及 M4 `--plan`。新增模式与路径写入工具文档。用 `GenerateOptionsTests` 覆盖模式互斥、显式目标、重复参数和只读验证入口。

| 命令草案 | 输入与可观察行为 |
| --- | --- |
| `generate <repo> <library> [--plan <file>] [--source-commit <sha>] [--allow-dirty]` | 读取抽取清单及适用快照，复用 M4 合并，校验完整候选后发布。新版本可写，已有版本拒绝 |
| `generate <repo> <library> ... --force` | 从目标版本的原源提交重新执行适用阶段，重建已发布目录。核对实际检出、清单来源和产品版本 |
| `generate --rerender <library> --product <id> --product-version <v>` | 已发布目标的 `bundle.json` 提供全部渲染事实。库目录提供发布及入口重建所需的 manifest 和索引 |
| `verify` | 支持生成目标和重渲染目标的同等选择参数。只读比较，验证不存在写入、清理或索引更新 |
| `run <library> <repo>... [--allow-dirty]` | 按产品依赖组织整个本地批次。所有阶段通过后一次提交库改动 |
| `generate ... --package-output <directory>` | 候选参数。显式导出对应的完整版本文件集到本地，单产品单版本路径与目录语义由 09 固定 |

### M5-02 页面模型与通用渲染规则

- [x] 建立 `Pages/` 的条目索引与页面路径表，按导出分类顺序、分组、条目顺序组织。控件和服务使用稳定 kebab-case 目录。校验重名、路径重复、大小写折叠冲突和逃出目标目录。用文档注释 ID 解析同版页面链接，保留外部引用的结构化产品及版本，外部 URL 口径见 [契约核对](#执行选型与边界)。
- [x] 按实际可用语言发出页面和 `docs.<lang>`。成员说明按请求语言、产品默认语言、英文原文查找并标注回退。缺少整页语言时从默认语言消费，当前语言索引省略该条目。通用层处理 Markdown 表格、代码围栏、链接、章节 ID 与生成标记，manifest 从同一页面模型读取 H2 元数据。
- [x] `PageModelTests` 验证 cn/en、缺译文与缺整页、两种默认语言、路径冲突、表格转义、围栏中的假 H2 及非默认语言链接。断言输入知识包在渲染前后保持相同序列化字节，生产渲染路径不访问 Roslyn、Gallery、产品目录或主题 AXAML。

### M5-03 组件页与语义页

- [x] 实现 `ComponentPageRenderer`。按页面模板固定 `usage → not-usage → import → examples → api → enums → styling → composition → pitfalls → versions → ext-*`；只输出适用章节。呈现安装与命名空间、同名冲突、默认值来源、成员、数据契约、继承及枚举、弃用替代与扩展。按 `narrativeOf` 及已知所属关系合并 item，登记无法唯一归属的诊断。首个收录版本按 `sinceBase` 省略「新增于」。
- [x] 实现 `SemanticPageRenderer`，用知识包渲染 `semantic-parts`、`abstract-template`、`template-parts`。保持 K28 事实、截断说明及 `internal-observable` 定制边界。缺事实时省略小节，不生成虚构模板。服务无语义页。
- [x] `ComponentPageRendererTests` 与 `SemanticPageRendererTests` 断言中英文页面 golden、章节 ID 和顺序、L1 与有叙述时的差异、item 合并、历史与弃用、模板有无和内部节点边界。样例同时验证页面与 manifest 使用同一数据。

### M5-04 服务、API、指南与规则

- [x] 实现 `ServicePageRenderer`、`ApiPageRenderer` 与 `GuidePageRenderer`。服务渲染获取方式、静态成员、方法、属性、事件和注册指南链接。helper 合入产品 API 页，按类型名排序、使用 `helper-<slug>`，关联适用类型。按知识包内容生成 setup、theming、rules、migration，稳定保留规则 ID、正反例和示例引用。
- [x] `ServicePageRendererTests`、`ApiPageRendererTests`、`GuidePageRendererTests` 覆盖 cn/en、不同可用语言、源链接不存在时的处理、服务无语义文件、helper 无独立入口、规则锚点及指南章节。示例仅渲染知识包中收录的文件和标题。

### M5-05 Token 渲染

- [x] 在 `styling` 渲染组件内 Token 集，`TokenPageRenderer` 按全局 Seed/Map/Alias、`standaloneControlTokens` 与 `externalTokenValues` 的顺序渲染产品级 Token 页。列使用快照中 `featured` 的组合并保留顺序，标题取 `dimensions`，缺值保持空缺。值表不会改变知识包保存的完整取值组合。
- [x] `TokenPageRendererTests` 用 v1 知识包覆盖 featured 与未精选组合、独立集合、外部取值、缺部分数值、只有 Token 的产品。无 Token fixture 不产生 Token 页面、入口或虚构数值。外部 Token 的可点击目标与回退分别按 [链接口径](#执行选型与边界) 验收。

### M5-06 各层 llms.txt 与聚合文件

- [x] 生成默认语言 `llms.txt` 与其他语言 `llms-<lang>.txt`。版本入口按 `Docs`、标准分类及分组、末尾 `Optional` 输出。产品入口由实际 latest 的版本入口派生，调整相对路径并附每个 major.minor 系列的最高版本。库根按产品 ID 列出默认入口与 latest 描述，保留其他产品。
- [x] 生成 `llms-full-<lang>.txt`、`llms-small-<lang>.txt`、`llms-semantic-<lang>.md`。全量依合同拼接指南和页面，精简只保留 rules 与条目的 H1、摘要、usage/import/api，语义聚合只拼语义页。带版本化标题、生成标记和 `Source:` 行。链接和章节来自同一页面模型。
- [x] `IndexRendererTests`、`AggregateRendererTests` 断言入口顺序、历史压缩、双语、空分类、已有 latest、相对链接重写和聚合裁剪。用固定版本的上游 `parse_llms_file` 离线检查真实索引样本，另用本库校验器检查必需摘要、H2、`Optional` 末位和链接范围。聚合文件按各自契约校验。[llms.txt 规范](https://llmstxt.org/) · [上游解析器](https://llmstxt.org/core.html)

### M5-07 三级 manifest 和稀疏发布读边界

- [x] 版本级以候选文件集和实际知识包生成 `product/version`、来源提交、`generator`、`standard`、`conformanceLevel`、`extractor`、`packages`、`bundle`、`indexes`、`aggregates`、`categories`、`controls`、`services`、`pages`。覆盖 `entry`、语言文档、可选 `sourcePath` 及实际 H2 的 ID/标题。writer 按契约固定属性顺序，UTF-8 无 BOM、LF、两空格缩进、末尾 LF。文件哈希和长度取 LF 归一化字节。
- [x] 产品级从实际发布版本汇总，SemVer 降序，优先最高正式版，无正式版才采用最高预发布。库级按各产品 latest 的知识包及版本 manifest 汇总包与别名。补发旧版本保持较新 latest。已有其他产品由其已登记摘要与产品 manifest 参与汇总，验证包和别名归属，与本批次输出叠加构建视图。
- [x] M4 `plan.readPaths` 继续负责知识包选择。发布读取另需已选产品的已发布版本 manifest、仍为 latest 的版本索引及所需历史入口。首次发布使用内存的新索引。对未变的 latest 从实际磁盘索引派生，不能以当前渲染器重算较新版本来替代。全量目录按实际版本扫描。稀疏候选使用同一库快照的清单及显式发布路径，以已登记但缺文件的路径报错，避免推出旧版本不存在。
- [x] `ManifestWriterTests` 用 schema 样本和 M4 `LibraryReader` 回读，覆盖首次发布、预发布、跨系列补发、别名/包、语言缺页、章节、未知 schema、文件篡改及 CRLF。以 `6.1.5` 补发验证完整和显式稀疏发布使用相同输出集合。M7 消费附加路径与固定 Git 提交契约，所选历史版本索引及链接校验所需材料见 10。

### M5-08 发布事务、边界与失败恢复

- [x] `Publish/` 对整个选中批次先预检来源、路径、版本目录与内容，再暂存。以同一库的发布锁和可回滚提交写选定版本、受影响产品入口和库根入口。根入口按最终批次恢复/重建一次。普通发布只接受目标首次出现，空目录或部分目录也算已存在。M4 的输出锁和回滚思路可复用，库发布新增多层索引事务。
- [x] 只有显式重渲染或强制重建可以清理目标版本旧生成形态文件，清理由 `GeneratedPathRules` 与 verify 共用。保留目标中的非生成文件、其他版本、其他产品目录及库根其它文件。验证路径、符号链接和大小写冲突。报告具体故障文件。发生中途提交故障时恢复已写的版本与各层索引，回滚本身失败时保留恢复材料并阻止普通重试覆盖。
- [x] `PublishTests` 注入根索引替换故障和第二产品的提交故障，比较变更前后整个受影响范围的文件集合与哈希，解除故障后普通发布能重试。验证存在目录冲突、归属冲突、非生成文件、未选中产品、stale 清理边界和锁。验收原始状态有已发布版，避免用空库代替回滚场景。

### M5-09 版本模式、缓存与本地包内目录

| 模式 | 输入与准入 | 版本目录写入与消费方可见变化 |
| --- | --- | --- |
| 普通发布 | 本轮组包，产品 ID 归属一致，版本目录尚未存在 | 整套新版本写入，重建产品、库入口。重复运行默认报已发布 |
| 显式重新渲染 | 已发布版本自己的原始 `bundle.json`，校验身份、哈希和 schema。无产品源仓库 | 页面、聚合、版本 manifest 整体更新，`generator` 反映当前渲染器。原 bundle 字节、元数据及 `bundle.sha256` 保持。受影响的页面缓存可重新验证 |
| 显式强制重建 | 有缺陷的知识包。用目标版本原源提交重新取得抽取清单与适用快照，核对实际源提交 | 整套版本生成物含 bundle 一并替换，更新其 `bundle.sha256`。从旧 manifest 比较时可识别整套知识已更换 |
| 普通叙述改动 | 随下一个产品版本发布 | 旧版本继续保留原包与页面 |

- [x] `RerenderTests` 用一种渲染器差异检查页面和 manifest 的哈希变化，用原始字节比较 bundle；包含没有源仓库、未知 bundle schema、缺少已发布包、旧缓存端重新取 manifest。非 latest 重渲染保持其他版本哈希，latest 重渲染重新派生对应产品入口。
- [x] `ForceRebuildTests` 用同版本同源提交的修正抽取候选验证新 bundle 哈希，拒绝错源提交、错误工具产物身份、脏工作区及未提供可验证原提交的重建。旧产物缺少 `sourceCommit` 时默认失败。有可信原始源码证据的历史版本可另行确定补录方案。当前 M4 清单没有源码提交字段，强制重建应在核对实际 HEAD 后重新执行抽取，复用预抽取产物时须有与该提交绑定的证据，显式参数或版本号无法单独证明清单来源。
- [x] `PackageOutputTests` 检查本地文件集与同一版本目录的生成物逐字节一致，含版本 manifest 和 bundle，只有版本内路径。选择一致的承载包与独立输出路径，目标冲突或失败回滚按发布边界执行。实际打入承载 NuGet 包与推送沿用后续发布范围。

### M5-10 generate、verify 与确定性

- [x] `GenerateCommand` 同 M4 CLI 复用合并服务，批次内后置产品消费内存中已验证的前置包。依赖与历史照旧按 M4 选择。可传 `--plan` 核对输入目录快照，候选校验完成后由 Publish 一次落盘。
- [x] `VerifyCommand` 默认只读取。以 M4 已合并输入或已发布 bundle 重新计算选中版本的候选，核对文件集合、LF 归一后的内容、各层 manifest、bundle 哈希、章节、stale、归属和入口重建一致性。按契约检查生成索引中链接目标及范围。已发布历史版本核对其当时的版本 manifest 和已存索引，不按当前渲染器重写或推断。稀疏校验按显式范围补齐索引及其所需目标文件，缺项报路径。库在发布前漂移时重新规划。发布后按提交结果核对新库视图，发布前的目录指纹只用于写入前校验。
- [x] `M5EndToEndTests` 对无 Token 的合成初始库做两次独立 `generate → verify`，比较所有生成路径和字节（包括三级 manifest 与入口）。在同一初始快照以完整与明确稀疏的输入分别生成，断言变更文件集和字节相同。验证篡改内容、缺少生成文件、遗留 stale、损坏 manifest、相对链接越界及 CRLF 场景。用前后文件哈希证明 `verify` 无副作用。标准命令不可重复覆盖同一已发布目录，确定性对照使用独立的合成目标目录。

### M5-11 无 Token run 与多仓

- [x] `RunCommand` 读取并抽取所有源仓库的所选产品，再用 M4 的依赖选择器建立跨仓产品图。确认不存在重复产品身份或环，按拓扑组包。完成所有渲染和候选 verify 后提交一次库事务。显式登记这批产品只有无 Token 输入时可跳过快照阶段；需要快照的产品在阶段不可用或快照失败时报告产品并终止批次。
- [x] 用只读 Git 检查实际 HEAD 和工作区状态。干净源码记录实际提交，显式 `--source-commit` 必须匹配。脏工作区默认拒绝写库，显式 `--allow-dirty` 只用于本地演练，省略知识包和版本级 manifest 的 `sourceCommit`。这一规则也适用于从源仓发布的 `generate`。处理多个仓库时各自记录来源。
- [x] `RunCommandTests` 倒序传入两个仓库，验证前置产品包在内存可见，两个产物引用正确。用第二个产品候选校验失败复现整批不落盘，再修复并普通重跑。验证脏检查、来源冲突、`--allow-dirty`、缺快照及禁止部分提交。Git 行为使用可控输入与仓库现有只读证据，fixture 无需建研发分支或 worktree。

### M5-12 P1 退役

| 处置 | 对象与验收 |
| --- | --- |
| 迁入共享行为 | `ProductVersion` 已在 M4 迁到 Knowledge，保持使用。迁入版本选择、路径与清理边界、哈希、语言表、结构校验、产品入口和库根聚合中仍符合正式契约的实现。对应 P1 的 SemVer、H2、路径、CRLF、索引、manifest、stale、确定性和故障用例先改用新入口。 |
| 删除旧实现与包配线 | 删除 `src/AtomUI.Tools.LLMsGenerator/` 与 `tests/AtomUI.Tools.LLMsGenerator.Tests/`，从 `AtomUI.Tools.slnx` 摘除两项目。删除旧工具专用 `build/Versions.props` 的 `LLMsGeneratorVersion`、旧包标识与命令 `atomui-llms-gen`、旧根级 NuGet README 及 P1 专用 fixture。核对实际构建、打包与活跃文档引用。 |
| 替换旧的事实来源 | P1 的 `llms.config.json` 与控件盘点、旧 Markdown 事实表、Gallery、主题 AXAML 和 C# 启发式读取、预渲染控件模型与 P1 专属输出直接退役。事实由 M2–M4 提供。现行 `LLMsExport` 特性、Knowledge、Extraction、Agent.Docs 继续由统一工具链使用。 |
| 迁移活跃文档 | 工具使用与发布说明收敛到 `docs/tools/agent-docs/`，同步工具索引、Reference 链接、架构现状和新工具 NuGet README。历史设计、实施记录与过往验收证据保留可追溯链接；旧链接若承载历史引用，指向存档或迁移位置。外部产品仓库、已发布历史版本目录与工作流迁移有各自里程碑。 |

- [x] 退役前后一并对照保留下来的验证行为。迁移测试通过后再删旧项目和专用配置。Release 全解决方案构建 0 警告，所有仍适用的测试通过。用实际打包产物检查安装命令、`--help` 和 `generate/verify` 入口均来自 `AtomUI.Tools.Agent.Docs`，检查不存在旧命令或旧包输出。记录迁入的用例与有意退役的测试范围，测试总数用于观察，覆盖以验收映射为准。

### M6 联调

- [x] **M5-13 前置**：M6 能从同一常规构建产物独立执行快照入口，记录并核对源提交、TFM、配置，按取值产品写入 `<work-dir>/tokens/<Product>/token-values.json`。M5-05、M5-11 的实现和无 Token 证据已可复用。
- [x] `RunWithTokensTests` 使用同一 fixture 验证常规构建产物 → M6 执行入口 → M4 合并 → M5 渲染、发布和 verify。两个产品分别校验同名全局 Token、附着集合、独立集合和本产品给依赖提供的 `externalTokenValues`。对照真实快照哈希、知识包完整变体和页面 featured 列。
- [x] 篡改或移除第二个产品快照，覆盖旧构建、不同 TFM/配置以及非法契约或变体的代表性失败。失败批次库内容不变，修复后正常重试。纯渲染与重渲染复用知识包即可独立签收。M6 未验收时，本条联调记为待前置，M7 的含 Token 演练仍等此结果。

## 执行选型与边界

| 涉及任务 | 决策边界 |
| --- | --- |
| 02、05 外部页面链接 | 用户确认「跨产品链接有明确可移植的 URL 才生成链接，否则显示名称和已解析版本」。v1 知识包可保存该目标的可选 `url`，有可移植的 HTTP(S) 地址时输出链接。现有合并输入未提供对应地址时使用名称和版本，非法地址也走回退。重渲染用包内信息决定链接。 |
| 06、10 外链与旧禁匹规则 | `relatedDocs` 保留绝对 HTTP(S) 地址并进入 `Optional`。生成标记、占位词与路径范围继续校验。P1 专用 `forbiddenPatterns` 与 Gallery 筛选随旧配置退役，历史契约保留在归档。 |
| 07、10 稀疏发布追加路径 | `plan --publish` 增加 `publishReadPaths`，保留原合并计划。M7 从固定的同一提交追加检出。写入前校验发布路径，写入后用新目录验收。重渲染与强制重建时完整检出选定目标版本目录。 |
| 09 模式参数与包内本地目录 | `--rerender` 显式选择已发布产品和版本。`--force` 核对版本 manifest、知识包和实际 Git HEAD 的源提交后重建。`--package-output` 只接受库外新的单产品目录，导出与库写入共用候选。 |

## 验收门槛与记录

| 验收线 | 关门条件 | 证据 |
| --- | --- | --- |
| M5 无 Token 主线 | M5-01 至 12 的适用用例通过，`generate → verify` 与双仓 `run` 两条命令链通过。无 Token 真实运行不读取快照，完整与稀疏发布、保留行为及本地文件集均有字节证据 | 模块测试，端到端输出路径与 SHA-256，旧/新发布模式、故障恢复和工具包检查 |
| M5 已有知识包的 Token 渲染 | 05 用知识包级 fixture 验证 featured 列、各 Token 页章节与缺值，证据在取得真实快照前独立有效 | Token 渲染器用例、期望片段与知识包字段 |
| 依赖 M6 的联调 | 13 用 M6 实际执行证明确认快照身份、数据路径、完整及失败批次 | 快照与知识包哈希、命令退出码、回滚记录及页面样本 |

执行后在本文补记任务 ID、候选源码与工具版本、OS/架构、库及源身份、执行命令、退出码、输出文件集与哈希。原始证据集中到
`.artifacts/verification/m5/`，路线图只更新状态和证据链接。源码稳定后集中运行 `dotnet build AtomUI.Tools.slnx -c Release -warnaserror`、
`dotnet test AtomUI.Tools.slnx -c Release --no-build --nologo`、候选工具包和命令级检查，以及 `git diff --check`。


## 2026-12-05 执行与验收

**结论**　M5-01 至 M5-12 通过，P1 已退役。执行于 `release/1.0`，以 M4 的 259 个已验收输入指纹为起点，使用 macOS arm64、.NET SDK `10.0.403` 和 Git `2.51.0`。局部复验及最终候选日志收录在 `.artifacts/verification/m5/`，以 `evidence.log` 为索引。

| 验收 | 实测结果 |
| --- | --- |
| M5-01 至 M5-07 页面与三级 manifest | 双语页面、单语言回退、item 合并、服务与 helper、规则和聚合测试通过。索引、章节、文档 ID、长度与哈希按发布文件核对。上游 `llms-txt` 0.0.7 解析了 5 个真实生成的索引。可移植外部 URL 与名称、版本回退分支通过。 |
| M5-08 写入边界 | 注入根索引写入和第二产品写入故障。两次均恢复到原始文件集合与哈希，解除注入后普通重试通过。其他版本和非生成文件保持原样。 |
| M5-09 版本模式 | 普通重复发布拒绝。移除源仓输入后，以历史包重渲染页面，CRLF 知识包原始字节和登记哈希保持。用同一原始 HEAD 重新抽取，修复模拟缺陷的知识包，错误的源提交被拒绝。本地包内输出只有版本文件集。 |
| M5-10 无 Token 命令与稀疏发布 | 同一个 Git 索引快照补发 `Core/6.1.5`。完整输入两次，稀疏输入一次，三次均运行 `generate → verify`，17 个变更文件逐字节一致，库根索引和库级 manifest 也单独比对。7.0.0 继续作为 latest，`since` 使用 6.1.4。篡改被 verify 检出。 |
| M5-11 双仓 run | 倒序传入两个真实可抽取的合成仓库，先出依赖产品，再出消费产品。逐仓核对源 HEAD 及知识包依赖版本。第二个产品缺叙述时整批无产物，修复后普通重跑通过。脏源码默认拒绝，演练模式省略来源提交。 |
| M5-12 P1 退役与回归 | 迁入版本、路径、索引、哈希及故障用例后移除 P1 工具和测试项目、版本属性与包配线。Release 构建 0 警告、0 错误，302 项通过，含 Knowledge 41、Extraction 172、Docs 89。单独安装候选 `atomui-agent-docs`，实际执行 `generate → verify` 成功。macOS arm64 NativeAOT 的清单、含独立 Token 和外部 URL 的知识包、Token 快照往返通过。 |
| M5-13 含 Token 联调 | 初次 M5 验收时等待 M6，现已通过。[M5-13 执行与验收](#m5-13-执行与验收) |

**M7 放行边界**　可以启动工作流骨架、对接两阶段路径和无 Token 的 Git 发布演练。含 Token 的可复用工作流完整演练与发布放行等待
M6 快照验收和 M5-13 的端到端结果。


## M5-13 执行与验收

2026-12-05，使用通过 M6 的同一候选和两份实际构建的产品快照，完成双产品 `run → verify`。校验了
`externalTokenValues`、独立 Token、同名全局 Token 与 featured 列。第二个 worker 返回非法 JSON 后，快照和既有库文件
集合与哈希保持原状。修复后普通发布成功。从原 HEAD 的含 Token 强制重建与已发布候选哈希一致。M7 完整演练的工具侧前置已满足。
[M6 验收与证据索引](2026-12-05-m6-token-snapshot-calculation.md#2026-12-05-执行与验收)
