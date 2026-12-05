# M7 发布流水线实施计划

## 目标、基线与范围

- 把通过 M5、M6 和 M5-13 验收的工具接入 GitHub Actions。从指定产品源码 ref 生成文档，以一次提交发往测试库，验收历史补发与并发推送恢复。交付手动 NuGet 发布入口和 R1 发布前验收证据。
- 已核对 M6 候选的 223 个源码与构建输入。复用该候选的双产品快照、失败回滚与安装包证据，再独立验收 Git 检出、工作流调用和远端推送。[M6 验收](2026-12-05-m6-token-snapshot-calculation.md#2026-12-05-执行与验收) · [M5-13 验收](2026-12-05-m5-rendering-and-publishing.md#m5-13-执行与验收)
- 先做本地路径、工件和恢复测试，再用正式入口演练 GitHub 测试库。生产库、正式标签与 NuGet 上架按批准范围执行。M8 的实际产品接入沿用独立验收。
- 本文规划 M7 对外提供的 workflow 和 action。M0 通用 CI、受影响验证与 runner 运维沿用原计划。当前研发位置为 `release/1.0`，与测试库的目标分支及工具仓实际默认分支分别核对。[发布流程](../../tools/agent-docs/publishing.md) · [工具链架构](../../tools/architecture.md) · [文档库布局](../../reference/llms/repository-layout.md)

## 任务与依赖

| 任务 | 前置与实际消费的产物 | 交付与独立验收 |
| --- | --- | --- |
| M7-01 固定接口与演练输入 | M5/M6/M5-13 的候选、发布契约与 R1 路线图 | 两个 action 的交接包、输入输出、版本、目标和模式、故障场景 |
| M7-02 `agent-docs-build` 与凭据复用 | 01 的接口，M2 抽取与 M6 捕获、快照入口 | 实际产品 HEAD、TFM、配置和普通构建的可复验交接包 |
| M7-03 `agent-docs-publish` 的两阶段检出 | 01 的接口、02 的交接包、M4/M5 的 `plan --publish` | 固定库 SHA，补齐发布读路径，生成与校验候选变更 |
| M7-04 历史补发与显式重建 | 02 的旧 ref 产物，03 的库视图和不可变检查 | 旧标签来源、历史基准和 latest，强制重建复用已核验工件 |
| M7-05 单提交与冲突重试 | 03 的候选，04 的版本模式 | 一次提交，非快进时重新规划，保留并发提交和原快照 |
| M7-06 可复用 workflow 及直接调用 | 01 的接口，02 至 05 的两个 action | 跨仓库调用绑定 workflow 的工具仓提交，准备与发布正确交接 |
| M7-07 GitHub 测试库演练 | 06 的入口与工具候选，获准测试库、调用仓及凭据 | 无 Token、含 Token、历史发布和两写者冲突的远端证据 |
| M7-09 工作流标签分发 | 06 的调用接口，07 的测试证据，获准的标签范围 | 测试标签可调用，正式精确/主版本标签同源且兼容范围明确 |
| M7-10 NuGet 候选制品验收 | M0 Task 1、M1 AOT 基线、M6/M5-13 候选、01 的包清单 | Release 候选包、安装与消费证据、AOT 和摘要绑定 |
| M7-11 手动 NuGet 发布入口 | 10 的包清单和摘要、NuGet 授权条件 | 默认演练、显式发布、包白名单、部分成功的续作判据 |
| M7-12 M7 签收与 R1 放行 | 07、09 至 11 的同候选证据，R1 版本、范围与批准 | 真实发布演练签收及 R1 放行决定 |

02 与 10 可并行准备。03 至 05 共用一套发布实现。07 的 GitHub 结果用于 M7 签收。包与标签的演练使用测试范围，正式分发按 R1 放行。

## 详细实施与验收

### M7-01 固定命令和数据交接

- [ ] 复用 M6 双产品 fixture 的同名全局 Token、依赖 Token 集和逐产品哈希。测试库含两条正式版本线、预发布、另一产品和非生成文件。用固定同步点制造并发，复用 fixture 派生错 ref、错版本、缺失文件和坏凭据用例。
- [ ] 保留 `tool-version`、`ref`、`build-command`、`dotnet-global-json`、`products`、`product-version`、`library-repository`、`force`。建议用布尔型 `publish` 区分演练与推送，默认演练。产品版本参数用于校验清单，产品列表先解析去重。单独记录实际产品 HEAD、工具包版本及 SHA-256、workflow 源 SHA、库 base SHA 和最终发布 SHA。

| 入口 | 负责的步骤 | 交接结果 |
| --- | --- | --- |
| `.github/workflows/publish-agent-docs.yml` | `workflow_call`、输入与权限、源和工具的检出身份、准备与发布 job 编排 | 传递交接包与摘要，输出成功库 SHA、产品和版本 |
| `.github/actions/agent-docs-build/action.yml` | 固定 SDK 与工具，还原、抽取、捕获或复用普通构建证据、`tokens` | 源 HEAD、产品版本、有效 TFM/配置、凭据、逐产品快照、相对路径及哈希 |
| `.github/actions/agent-docs-publish/action.yml` | 核对工件、固定库 base、两阶段检出、`plan → generate → verify`、提交、重试 | 各次 base、规划指纹、变更范围及远端发布 SHA |

### M7-02 构建 action 和 M6 证据复用

- [ ] 按实际产品 HEAD 与指定 `global.json` 安装 SDK，锁定工具版本及包摘要。先准备还原产物，再以一致的项目选择、TFM 与 Configuration 执行抽取和 M6 捕获。产品常规构建沿用自身的项目、目标、配置和参数，记录 SDK 和实际编译输出。
- [ ] 衔接发布文档里的 `build-command` 与 M6 当前的项目级 `tokens capture`。定稿为用 `tokens capture -- dotnet build ...` 原样传递普通构建参数，只追加二进制日志，以同次成功 Csc 和目标 DLL 留证。特殊 SDK、workload 或预处理由调用方准备，再用两个 action 交接可核验的构建凭据。捕获接口面向参数化的 `dotnet build`，构建结果无法证明来源时报告原因。
- [ ] 封存 `knowledge/*.knowledge.json`、抽取凭据、`token-build.json`、逐产品 `tokens/<Product>/token-values.json` 与 `receipt.json` 或跳过状态。按源 HEAD、工具候选、配置/TFM、文件集合和 SHA-256 交接，保持原始字节。发布端以清单与快照生成文档。不同 job 以相对路径搬运工件，保留原凭据字节，并在新的源码检出位置核对产品 HEAD、凭据与快照哈希。
- [ ] 验收两个产品有各自的真实快照，无 Token 产品跳过。旧 HEAD、错 TFM/配置、替换的 DLL 和传输后篡改单个文件均失败。相同提交与仍匹配的运行时文件命中复用。发布重跑的构建、抽取、计算计数保持不变。

### M7-03 同一库提交上的两阶段稀疏检出

- [ ] 每次尝试只从目标库远端 `main` 解析一次 base SHA，在专用发布目录分离检出并登记仓库与 SHA。产品源码另按工件绑定的 HEAD 核对。计划 JSON、凭据及工具文件放在库提交范围外。
- [ ] 第一阶段物化库根索引和 manifest、库级登记的各产品 manifest，以及**所选产品各已发布版本的 manifest**。用同一 SHA 的 Git 树定位路径。执行 `plan <repo> <library> --publish`，保存 `readPaths`、`publishReadPaths`、`writeDirectories`、`manifestFingerprint`。
- [ ] 第二阶段在同一 base SHA 上增补 `readPaths ∪ publishReadPaths`。保留第一阶段文件，同时给 `writeDirectories` 准备可写范围。读入基准、依赖和发布归属所需的 bundle、版本级 manifest 及最新/历史索引。显式重建要求现有目标版本目录完整物化。按文件级规则校验必需路径，避免将无关产品的版本负载带入。 [Git 稀疏检出文档](https://git-scm.com/docs/git-sparse-checkout)
- [ ] 核对库 HEAD 再执行 `generate --source-commit <sourceHead> --plan <file>`。产物写出后，对同一目标和选项执行带稀疏语义的 `verify`。发布前计划只用于写入前验证，新库视图使用生成后的索引与清单。
- [ ] 验收同一库 SHA、产品 HEAD、工具包和工件集合下，完整与两阶段稀疏检出的生成路径集合及原始字节一致。覆盖补发、已有其他产品、第二阶段缺文件和误切 HEAD。阶段间远端前进时，本次仍消费原 base，由推送阶段处理竞争。

### M7-04 历史补发与显式重建

- [ ] `ref` 可指定标签、分支或提交。检出后取得实际产品 HEAD，作为抽取、构建、快照和发布来源。对同名分支与标签有歧义时要求完整 ref。期望版本比对清单版本。旧 tag 缺配置、导出声明或适用快照时诊断产品、提交和路径。
- [ ] 库已有 `6.1.4` 与 `7.0.0` 时补发 `6.1.5`。校验 `sinceBase=6.1.4`、归属按 `7.0.0` 核对、入口保留 `7.0.0`，版本 manifest 与 bundle 的 `sourceCommit` 均为实际旧标签的 SHA。普通发布遇到已存在的目标目录按不可变规则失败。
- [ ] 已增加经验证的预备产物入口 `generate --force --reuse-prepared`。直接运行 `generate --force` 沿用本地重建路径。进入 M7 重建和冲突重试前须核对已有 bundle、版本 manifest、原始来源和当前 HEAD，再比对 M6 工件凭据。用相同的已核验产物重建，保留现有本地直接重建行为。
- [ ] 验收错源、无可信原提交或归属冲突均失败。显式重建只替换所选版本生成物，保留其他版本和非生成文件。重建发生冲突时记录 worker 调用次数。重新渲染仍按 M5 的独立模式使用原包，并保持包字节。

### M7-05 一次提交与推送冲突重试

- [ ] `verify` 通过后按实际 Git diff 暂存已批准的所选版本生成物、相关产品入口和库根索引与 manifest，含合法的目标版本清理。整批创建一个提交，父提交等于本次 base。按现行消息规则标明版本与重建，向目标分支做普通快进推送。
- [ ] 以结构化 Git 推送结果识别非快进，并核对远端已前进。首跑后最多重试三次。记录失败尝试的本地提交，下一次从新远端 SHA 开始重新检出、规划、生成、校验和提交。继续使用同一产品 HEAD、工具包和工件哈希。权限、分支保护、重复发布和归属冲突各按自身原因结束。应答不明时先从远端确认是否已收到本次提交。[Git 推送结果](https://git-scm.com/docs/git-push#_output)
- [ ] 用两个写者从同一 SHA 出发，控制 A 先推送。B 在一次非快进后从 A 的提交重新计算并成功快进。检查 B 的最终父提交等于新 base、双方产物均保留，B 的构建和快照哈希未变，旧本地候选未误报为远端已发布。另验收两个写者抢同一产品同一版本、权限拒绝、重试耗尽和无生成差异。不同 base 的候选可因依赖或历史变化而改变。

### M7-06 可复用 workflow 和直接调用

- [ ] `workflow_call` 负责编排。准备 job 按产品 ref 检出后调用 build action，发布 job 按交接包的实际产品 HEAD 重检出、恢复工件并调用 publish action。分别检出工具仓和产品仓。在 GitHub.com 用 `job.workflow_repository` 与 `job.workflow_sha` 锁定定义该工作流的源码，两个 action 跟随该提交。直接调用 action 的例子也固定同一标签或 SHA。 [GitHub Actions workflow 身份](https://docs.github.com/en/actions/reference/workflows-and-actions/contexts#example-usage-of-job-context-workflow-identity) · [GitHub Actions 复用](https://docs.github.com/en/actions/concepts/workflows-and-actions/reusing-workflow-configurations)
- [ ] 推送凭据只用于获准的发布路径。GitHub App 优先，限制在明确目标库及其所需的 `contents: write`。fine-grained token 由管理员确认后可替代。准备 job 与 PR 演练保持只读权限和无发布凭据。调用方按输入传参数，自动触发由各产品自行接入，发布状态与产品发版独立。 [GitHub App 安装令牌范围](https://docs.github.com/en/apps/creating-github-apps/authenticating-with-a-github-app/generating-an-installation-access-token-for-a-github-app)
- [ ] 验收独立调用仓用精确测试引用调用 reusable workflow，并对照调用方额外准备后直接串用两个 action 的结果。检查实际源码、工具和库三套身份、交接包及产物字节。覆盖同名标签、手工历史 ref、PR 无凭据演练和目标库权限不足。

### M7-07 GitHub 测试库演练

- [ ] 确认测试调用仓、测试 GitHub 库、目标分支规则和仅指向测试库的推送身份。运行无 Token、双产品含 Token、历史补发、显式重建和两个写者冲突。记录工作流链接、产品和工具身份、每次库 base、最终远端 SHA。
- [ ] 从远端提交读回三级 manifest、bundle、Token 页面和索引，核对单提交含完整所选批次。失败场景核对远端没有异常提交或残缺版本。用同一候选和同一 base 对照本地与发布 workflow，验收变更文件逐字节一致。
- [ ] 登记已确认的 GitHub 测试提交和远端读回结果。测试库写权限不足时登记为远端验收缺口，保留各项本地仿真结果。

### M7-09 workflow 与标签分发

- [ ] 准备 `release-agent-docs-workflow.yml`。精确标签 `agent-docs/v<major>.<minor>.<patch>` 固定已批准的工具仓提交，主版本标签 `agent-docs/v<major>` 指向该系列已批准的最新兼容版本。记录兼容的工具包版本范围。调用方分别锁定 workflow 引用和 `tool-version`。
- [ ] 先用获准的测试引用和标签验证调用。核对 workflow/action SHA、精确标签冲突、主版本移动规则及不兼容输入的处理。正式标签按 R1 批准更新。主版本标签在对应的可消费工具包和精确标签回验通过后移动。依赖 `workflow_dispatch` 的入口须出现在所属仓库实际默认分支，该分支名称以仓库设置为准。 [GitHub 手动 workflow 触发条件](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/manually-run-a-workflow#configuring-a-workflow-to-run-manually)

### M7-10 NuGet 候选制品与兼容验收

- [ ] 复用现有 Release 打包配线。M0 通用脚本尚未可用时，以同一候选的实际 Release 构建、回归和按项目打包取证。登记包 ID、版本、候选源码 SHA、包依赖、原始包 SHA-256。按 `AgentKnowledgeVersion` 核对实际 `.nuspec`。preview 版本由用户确认，当前 `1.0.3` 只作为已有候选版本记录。
- [ ] 核对 R1 的三个包。Annotations 仅含 netstandard2.0 声明特性。Knowledge 为 net10.0，复用并核验 M0/M1 的 NativeAOT 和裁剪证据。Docs 为 `atomui-agent-docs` 工具包，含抽取、快照 worker、MSBuildWorkspace 等所需运行资产。M6 的工具包已嵌入 Extraction 和 Knowledge，正式候选仍需查验包内容。Extraction 继续按实际配线产包和验插件，独立上架由 R1 确认范围。
- [ ] 从隔离的本地包源实际安装候选工具并运行 `extract`、`tokens`、`generate → verify`。普通产品验证 Annotations 编译资产。用候选 Knowledge 包验证清单、bundle、快照的 NativeAOT 往返及裁剪警告。已有证据须匹配候选、工具链和目标，差异只补跑受影响范围。实际推送与验收绑定同一份制品字节。

### M7-11 手动 NuGet 发布入口与门槛

- [ ] 实现 `.github/workflows/publish-nuget.yml` 的 `workflow_dispatch`，默认打包、验收与留档。推送 job 同时要求显式发布开关、已批准的候选 SHA 与包清单、正确目标源、发布环境和包所有权。逐包核对摘要和依赖，先发布依赖包再发布工具。默认演练可在无推送凭据时完成。
- [ ] 推荐由包所有者配置 NuGet Trusted Publishing，限定对应仓库、workflow、环境和包范围，明确允许新包或新版本。若采用 API key，由管理员核定 owner、包范围与有效期，认证只在实际推送步骤取得。 [NuGet Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing)
- [ ] 验收默认演练无上传，并产生版本与包白名单及 SHA-256。正式推送前查同 ID/版本实际状态。部分成功时登记已发布项及身份，续作仅针对已确认的缺项。版本冲突须明确报告。正式回验从指定源安装该版本，核对 owner、版本、描述和资产。registry 增加签名时，按包身份和内容核对回验产物，保留原始上传文件摘要。

### M7-12 M7 签收与 R1 放行

- [ ] 汇总同候选的 GitHub 发布、补发、冲突恢复和 NuGet 演练证据。绑定运行链接、产品 HEAD、workflow SHA、工具与工件摘要、各次库 base、规划指纹、最终提交与实际退出码。
- [ ] 对照下表逐项签收 R1。环境和权限由对应所有者确认，正式发布与发布后核验分开记录。候选包版本或实质内容变化时复验受影响的验收点。

## R1 放行条件

| 放行项 | 可核验的通过条件 | 当前状态 |
| --- | --- | --- |
| M7 真实发布演练 | 同候选完成含 Token 的 GitHub 测试库发布，完整/稀疏逐字节一致，历史 ref 的源 SHA 正确，冲突重试复用相同 M6 工件且保留并发方结果 | GitHub 测试库演练已通过，最终 preview 候选按 R1 计划复验 |
| 候选包与 AOT | Release 构建与回归通过，候选 Annotations、Knowledge、Docs 的版本、依赖、内容及摘要可核对。M0/M1 的 NativeAOT 与裁剪证据匹配候选，实际本地安装和消费成功 | 有本地基线，待最终 preview 候选取证 |
| workflow 分发与 NuGet 演练 | 外部仓能从测试引用调用同一 workflow 和 action。精确标签与主版标签的兼容关系可查。手动 NuGet 默认演练零推送，正式路径只接受已批准的工件 | 测试标签调用和 NuGet 无推送演练已通过，正式路径按 R1 计划确认 |
| 版本、所有权与发布批准 | 确认 preview 版本、公开包集合、Git 标签及发布目标。确认 NuGet owner、实际发布权限与明确的操作批准 | 待所有者确认 |

R1 放行后按批准执行正式操作，再回验标签 SHA、公开包的实际安装与消费。Annotations 如需单独先发，沿用路线图的单包验收和授权。

## 待确认项与证据记录

- 两项接口已由用户确认，见 M7-02 和 M7-04。R1 仍需确定正式 preview 版本和发布权限。
- GitHub 测试调用仓和测试库、实际默认分支、测试写入身份、NuGet owner 与发布环境待核实。缺口影响相应的远端测试或正式发布。本地实现及故障用例可以先推进。GitHub 真实演练登记实际 runner OS、架构、Git 与 SDK。R1 preview 版本与 Extraction 独立包是否同期上架留待 R1 审查。
- 先跑本地路径、工件、错配和竞争用例，稳定后合批执行工作流和真实推送验收。后续在本文按任务 ID 补记验收结论，详细证据集中到 `.artifacts/verification/m7/` 或对应 workflow 产物，路线图只更新状态和引用。


## 2026-12-05 执行与验收

**当次实测结论**　M7 的 GitHub 发布、历史补发、冲突重试和 NuGet 无推送验收通过。实现和验收基于 `release/1.0` 的 `7baa88a` 加本次工作区，开工前核对 M6 的 223 项候选输入。原始记录集中到 `.artifacts/verification/m7/`，以 `evidence.log` 为索引。

| 范围 | 实测结果 |
| --- | --- |
| M7-01/02 接口与 M6 工件 | 实装两个 composite action 及其共享脚本。GitHub 托管构建留存 `buildInvocationSha256`，核对为 fixture 原构建参数的哈希。无 Token 本地演练跳过快照，完整与稀疏结果一致。 |
| M7-03/04 完整、稀疏、补发和重建 | 本地裸库夹具与 GitHub 测试库均通过同一 base 的完整/稀疏字节对照。托管补发验证 24 个生成文件。版本 `6.1.5` 的 `sourceCommit` 为旧标签 HEAD `ee1abe84f2ba`，`sinceBase` 为 `6.1.4`，产品 latest 为 `7.0.0`。托管强制重建用交接包中的凭据与快照，未向发布 job 传运行时 DLL，24 个文件一致且无新提交。 |
| M7-05 真实 GitHub 非快进 | 同一基准 `2ae1ca16c8c2` 上先推送 Core，再让 Design 的本地提交遭远端拒绝。Design 改从 `ed344ae790c2` 重算并快进到 `2fb6cce75b0d`，保留 Core 提交。两个尝试都通过完整/稀疏比较，复用交接摘要 `21e67a5acc4e…`。 |
| M7-06/07/09 workflow 和 GitHub 演练 | 公开调用仓以精确测试标签引用另一个仓的 reusable workflow。托管的历史补发和 force 均成功。工具仓正式标签仍等 R1。运行链接见下文。 |
| 历史镜像状态 | 实测期间，Gitee 镜像按用户指示暂缓，未执行镜像演练。 |
| M7-10/11 NuGet 无推送 | 本地 `1.0.3` 构建产出 4 个候选包，R1 推送清单为 Annotations、Knowledge、Docs。候选清单与包摘要校验通过，缺少批准参数的发布请求被拒绝。使用实际候选 Knowledge 包做 macOS arm64 NativeAOT，三类文档逐字节往返通过。未上传任何包到 NuGet。 |
| 回归 | Release 构建 0 警告、0 错误，305 项 .NET 测试和 6 项 Python 测试通过。workflow 校验通过；本地 actionlint 尚未内置 GitHub 当前文档中的两个 `job.workflow_*` 属性，单独忽略这两项模型诊断，由托管运行实证。 |

本轮使用 `qinware` 初始化获准的公开合成测试仓，Actions 在公开调用仓运行。先前按授权创建的两个 `qinware` 私有空仓未运行 CI。
演练临时写入凭据只作用于公开测试库。当次候选来自工作区，正式 R1 仍需确认 preview 版本、验收最终候选并取得发布授权。
[公开测试库](https://github.com/AtomUI/atomui-m7-library) · [托管补发](https://github.com/AtomUI/atomui-m7-caller/actions/runs/47511577048) · [托管强制重建](https://github.com/AtomUI/atomui-m7-caller/actions/runs/47511763686)

**范围更新（2026-12-05）**　按用户指示删除 Gitee 镜像相关任务与验收要求。当前 M7 验收沿用上表的 GitHub 和 NuGet 实测结果。正式发布门槛见 [R1 实施计划](2026-12-05-r1-preview-release.md#尚待满足的放行条件)。
