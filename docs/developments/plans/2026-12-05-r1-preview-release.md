# R1 预览发布实施计划

## 发布范围与当前结论

- 首发版本已确认为 **`1.0.0-preview.1`**。把 Annotations、Knowledge、Docs 与 workflow 预览精确标签绑定到同一批准提交。发布日期在实际发布时登记。
- 2026-12-05 只读核对了 NuGet.org 的包版本索引。三个 R1 包以及可独立打包的 Extraction 均无可取版本。M7 的 `1.0.3` 是工作区和 GitHub 测试库使用的演练候选，首发以 `1.0.0-preview.1` 重新组包和验收。索引结果只用于判断交付历史，包名归属及发布权另行确认。[NuGet 包版本索引](https://learn.microsoft.com/en-us/nuget/api/package-base-address-resource#enumerate-package-versions) · [NuGet 预览版本规则](https://learn.microsoft.com/en-us/nuget/concepts/package-versioning#pre-release-versions)
- 当前本地分支为 `release/1.0`，HEAD 为 `7baa88a`。已核对 M7 候选的 243 个源码、脚本和配置输入。M7 的 GitHub 补发、完整与稀疏对照、冲突恢复、无推送包及包级 AOT 已有证据。工作区尚有未提交实现，远端默认分支在本次核对时指向 `99fb141`，工具仓未查到 `agent-docs/*` 分发标签。[M7 实测](2026-12-05-m7-publishing-pipeline.md#2026-12-05-执行与验收)
- **本地发布准备与候选验收已通过。** 版本、公开包范围和精确标签已获确认。正式 R1 仍需固化获准的干净源提交、获取对应候选证据和正式操作授权。

## 版本、包与标签

| 对象 | R1 确定值 | 边界与检查 |
| --- | --- | --- |
| 版本权威 | `build/Versions.props` 中的 `AgentKnowledgeVersion=1.0.0-preview.1` | 已更新。核对四个候选包的 nuspec、Docs 工具版本及 bundle 中的工具版本。产品版本继续来自产品清单。 |
| `AtomUI.Tools.Agent.Annotations` | `1.0.0-preview.1`，公开 NuGet 包 | `netstandard2.0` 声明特性，产品侧使用 `PrivateAssets="all"`。实际包与 fixture 证明普通构建不接入 Analyzer、Source Generator 或 buildTransitive。 |
| `AtomUI.Tools.Agent.Knowledge` | `1.0.0-preview.1`，公开 NuGet 包 | `net10.0` 知识清单、知识包和 Token 快照读写。用实际候选包验收 NativeAOT 和裁剪。 |
| `AtomUI.Tools.Agent.Docs` | `1.0.0-preview.1`，公开 dotnet tool | 命令 `atomui-agent-docs`。核对内嵌 Extraction/Knowledge、MSBuildWorkspace 构建宿主和快照 worker 可用。 |
| `AtomUI.Tools.Agent.Extraction` | 同版打包与检查 | 作为 Docs 的内嵌运行资产验收。独立 Extraction 包留在候选工件中，沿用现有 R1 三包发布白名单。独立上架另行审批。 |
| workflow 预览精确标签 | `agent-docs/v1.0.0-preview.1` | 指向与候选包相同的已批准源码 SHA。调用方同时固定 workflow 标签和 `tool-version: 1.0.0-preview.1`。 |
| 主版本移动标签 | `agent-docs/v1` | R1 发布只写预览精确标签。 |

标签 workflow 已改用 `release_tag.py` 校验当前版本、已批准提交及已有远端标签。无推送模式默认开启，正式路径只推预览精确标签。
M7 在 `AtomUI/atomui-m7-library` 验收的测试标签已有历史证据，R1 的正式标签发布目标为 `AtomUI/AtomUI.Tools`。
[标签工作流](../../../.github/workflows/release-agent-docs-workflow.yml) · [M7 分发与演练](2026-12-05-m7-publishing-pipeline.md#m7-09-workflow-与标签分发)

## 任务与依赖

| 任务 | 前置 | 交付与验收 |
| --- | --- | --- |
| R1-01 确认版本、渠道与放行口径 | M7 证据和本次只读远端核对 | 首发版本、公开包白名单、preview 标签与批准范围形成记录 |
| R1-02 发布说明与 P1 迁移 | 01 的版本和受众，现有命令、配置及包交付证据 | 首发范围清楚，旧工具、旧输入及构建接入变更有可复验的迁移步骤 |
| R1-03 支持预览精确标签 | 01 的标签策略、M7 workflow 入口 | 预览只写精确 ref，冲突拒绝，现有滚动 ref 保持，同一精确 SHA 可复验 |
| R1-04 固定发布 SHA 与候选包 | 01–03 已确认的源码和发布材料，仍在 `release/1.0` | 干净批准提交的四个候选产物和三包发布清单，绑定 workflow run ID 与摘要 |
| R1-05 候选验收 | 04 的同一批包与 workflow 源、M0/M1/M7 的可复用证据 | Release 回归、真实安装与消费、NativeAOT、NuGet 无推送和标签演练 |
| R1-06 正式授权及调度前核对 | 05 的通过记录、NuGet 与 GitHub 所有者权限 | 精确提交、包、发布去向、标签和操作范围得到批准，发布前复查无冲突 |
| R1-07 推送及核对公开 NuGet 包 | 06 的明确授权、被批准的候选 artifact | 三包按序推送，逐包核对 registry 结果；同一候选可恢复部分完成状态 |
| R1-08 分发标签与发布后验收 | 07 的公开包可取证据和 06 的标签批准 | 精确标签指向批准 SHA，从 NuGet 全新安装后完成无推送使用与 workflow 调用验收 |

R1-02 和 R1-03 可并行完成。R1-04/05 固定并验收候选。R1-06 至 08 完成授权、发布和远端回验。

## 实施步骤与验收

### R1-01 版号、包范围与发布口径

- [x] 用户确认首发 `1.0.0-preview.1`、三个公开包及正式预览精确标签。正式推送与打标签仍待单独确认。
- [ ] 复查 NuGet.org 的包 ID、目标版本、公开所有权和 GitHub 预览标签状态。当前 HTTP 404 说明公开内容索引没有可取得版本，账号能否以该 ID 首发由 NuGet 所有者核定。已有同版或同标签冲突时停在该候选，记录实际身份，再决定是否使用后续预览号。

### R1-02 发布说明与迁移取证

| 对象 | 当前已核对的变化 | 后续验收 |
| --- | --- | --- |
| 三个公开包的首发基线 | NuGet.org 当前无公开版本记录。M6/M7 测试者曾以本地源或公开测试 GitHub 资产使用 `1.0.3` | 明示这是公开 NuGet 首发，安装示例显式选 preview，测试候选使用者按新包号和精确标签迁移 |
| P1 生成命令与配置 | `atomui-llms-gen` 和 P1 专用的 `llms.config.json`、Gallery 事实扫描已退役 | 指出 `atomui-agent-docs` 的配置、抽取、Token 和发布顺序，给出一套实际跑通的迁移命令 |
| 源码导出与产品构建 | 旧编译期知识生成器、Analyzer 和旧抽取宿主已经清理。产品走 Annotations 声明，工具进程独立抽取 | 以普通产品构建与测试确认未注入工具构建资产，说明哪些试用方要改包引用或重新生成 |
| 结构化消费者和库 | 已有 v1 知识包、三级 manifests、本地发布和重渲染验收。P1 老库与工具内部试用 API 是否可直接迁移仍要按实际样本判断 | 说明现有文档库和结构化消费方需要核对的契约及升级顺序，缺证据的兼容结论保持待核实 |

- [x] 首发说明和 P1 迁移指南已写入未发布区段。版本、包 ID、安装命令和预览 workflow 引用已对齐。正式发布日期在发布后登记。 [发布说明](../../releases/overview.md) · [P1 退役记录](2026-12-05-m5-rendering-and-publishing.md#m5-12-p1-退役)

### R1-03 预览标签入口

- [x] 标签入口接受已确认的 `1.0.0-preview.1` 并只推精确标签。校验 `approved-commit`、实际 checkout HEAD、workflow SHA、版本属性和已有远端 ref。同一标签与同一提交幂等，指向其他提交时拒绝写入。
- [x] 本地单测覆盖预览精确 ref、同标签幂等、远端冲突、拒绝稳定版和不匹配提交。对正式仓只读演练得到预期 ref。正式标签发布留在 R1-08。

### R1-04 固定候选提交并打包

- [ ] 版本及范围确认后，在当前分支收口源码、`AgentKnowledgeVersion`、工具安装示例、发布说明和 preview 标签入口。审查现有未提交实现的纳入范围。经实际授权后将候选固定为干净提交，记录完整 SHA。生产手动 workflow 须在工具仓实际默认分支可触发，调度的 ref 解析结果必须等于批准 SHA。当前默认分支为 `release/1.0`。[GitHub 手动运行 workflow](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/manually-run-a-workflow#configuring-a-workflow-to-run-manually)
- [ ] 对该 SHA 运行 Release 构建与 `publish-nuget.yml` 的无推送分支。固定 SDK 和依赖，登记同仓 `nuget-candidate` workflow run ID、工件名、`candidate.json` SHA-256、四个包的版本与原始包摘要、R1 三包白名单。候选 `cleanSource` 为真，`candidate.json` 的源提交与运行的 head SHA 一致。保留官方通道验收需要的包副本。

### R1-05 同候选验收

- [x] 对本地 preview 候选运行 Release 构建、回归、包清单核对和脚本/工作流检查。验证 Annotations 仅有编译声明资产，Knowledge 的实际候选包在 macOS arm64 通过 NativeAOT 和裁剪验证，Docs 从候选源全新安装可调用 MSBuild 宿主及快照 worker。包、提交和配置完全对应的既有证据可以引用。M7 的工作区 `1.0.3` 证据作为基线。
- [x] 使用同一候选工具与 workflow 引用跑 fixture 的 `extract → tokens capture → tokens → plan --publish → generate → verify`。核对实际源提交、快照与库索引。复跑受工具版本、工作流或输出版本元数据变化影响的完整/稀疏与冲突场景，按相同候选与同一库 base 比对字节。可复用未受改变的历史故障证据。
- [x] 记录两条发布演练结果。NuGet 无推送必须产出待审制品与摘要并保留发布权限关闭的证据。标签演练报告预览的唯一精确 ref。GitHub 测试库按既有授权范围复验。

### R1-06 取得授权并核对发布入口

- [ ] 分开记录候选提交/推送到工具仓、正式 NuGet 推送、正式 GitHub 标签和发布后测试调用的权限范围。批准内容至少包含用户确认的版本、三包 ID、候选 SHA、artifact 运行 ID、`candidate.json` SHA-256、目标 `nuget.org`、工具仓及精确标签。前序 M7 测试库授权和临时凭据单独留档。
- [ ] 确认工具仓 `nuget-release` 和 `workflow-release` 的环境限制与批准人。核对 NuGet 所有者与三个包 ID 的首发权限。现有工作流使用环境中的受限 `NUGET_API_KEY`，实际方法以所有者配置为准。将受保护的 `NUGET_CANDIDATE_RUN_ID` 指向批准的成功无推送 run，复核其 workflow 名、源 SHA 与制品摘要。测试库 Deploy Key 已撤回，正式发布走对应环境凭据。
- [ ] 调度前再次核对实际发布 ref 的 HEAD、空缺的目标版本、预览标签及当前 `agent-docs/v1` 的实际状态。发现候选变动或版本碰撞，保留审查结果并暂停正式操作。

### R1-07 NuGet 推送与逐包登记

- [ ] 获准后在 `publish-nuget.yml` 显式选择 `publish=true`，填入 `approved-commit`、`approved-version` 和 `approved-manifest-sha256`。发布 job 下载获准的同仓候选工件，脚本核对摘要与干净源码。按白名单顺序发布 Annotations、Knowledge、Docs。正式提交的包字节须与批准工件一致。
- [ ] 对部分成功逐包记录实际 registry 状态及 workflow 结果。恢复时使用同一候选，只补齐仍缺的包；已在远端的同版须校验身份及内容。已上架内容与候选不一致时保留现状并交回决定是否使用后续 preview。遇索引延迟，按批准的观察窗口重查公开源并记录可取状态。[NuGet 发布方法](https://learn.microsoft.com/en-us/nuget/nuget-org/publish-a-package#publish-to-nugetorg)

### R1-08 发布后验收

- [ ] 从 `nuget.org` 的公开源逐包核对 owner、ID、精确版本、预览属性、依赖、许可、README 和实际可下载内容。使用独立包缓存和工具路径，安装 `AtomUI.Tools.Agent.Docs --version 1.0.0-preview.1`。实际还原 Annotations 消费样例，并用公开 Knowledge 包运行实际读写。若 NuGet 添加仓库签名，按已审批包的 nuspec 和载荷摘要比对，保留提交前的原始 nupkg 哈希。
- [ ] NuGet 实际可用后，按批准的预览精确标签调度标签 workflow。从远端复查 tag SHA 与 NuGet 候选提交一致，并记录 `agent-docs/v1` 的前后值。以公开安装的工具和精确标签在获准的 fixture 调用仓做无推送验收，核对实际 workflow/action SHA、工具版本、产品 HEAD、生成的 bundle 与三级 manifest。
- [ ] 记录 NuGet 包页、安装及 fixture 工作流运行链接、版本、SHA 和结果。发布说明保留两种语言的对应信息。逐项签收正式标签、可安装包及消费验证。R1 签收后由 M8 使用该预览版本开展真实产品试点。

## 尚待满足的放行条件

| 条件 | 当前状态 | 解除条件 |
| --- | --- | --- |
| 首发值及接入方式 | `1.0.0-preview.1`、三包与预览精确标签已确认，入口已完成本地演练 | 已满足 |
| 最终候选与验收 | 工作区的 `1.0.0-preview.1` 已通过本地同候选验收，`candidate.json` 记录 `cleanSource=false` | 固化已批准的干净源提交，在其 SHA 上取得无推送运行与候选包证据 |
| 正式授权和远端入口 | 尚无本次 NuGet 推送和正式标签批准。远端默认分支仍需承载获准 workflow，NuGet owner 和保护环境待核验 | 在 R1-06 固定实际操作者、目标和候选摘要，并取得对应权限与授权 |

R1 实施记录保存在本文，原始日志、工件清单和候选摘要集中在 `.artifacts/verification/r1/` 或对应 workflow run。路线图引用本文状态和验收证据。


## 2026-12-05 本地候选验收

**结论**　R1 本地发布准备通过。执行于 `release/1.0`，以 `7baa88a` 和当前工作区为候选，开工前核对了 243 项 M7 基线输入。环境为 macOS arm64 和 .NET SDK `10.0.403`。正式放行仍待干净提交的候选证据与用户发布授权。

| 验收项 | 实测结果 |
| --- | --- |
| R1-01/02 版本与发布材料 | `AgentKnowledgeVersion` 已统一为 `1.0.0-preview.1`，三个公开包均带 README 与许可文件。首发说明、P1 迁移指南和精确 workflow 引用已对齐。[发布说明](../../releases/overview.md) |
| R1-03 预览标签演练 | 本地演练仅报告 `refs/tags/agent-docs/v1.0.0-preview.1`。单测覆盖同版同提交幂等、远端冲突、稳定版和错提交拒绝，并断言发布分支只提交该精确 ref。生产 workflow 未调度。 |
| R1-04/05 包及 NuGet 无推送 | Release 构建零警告、零错误。打包四个候选，推送清单只有 Annotations、Knowledge、Docs。三包内容及摘要通过校验。从候选源成功安装预览工具，实际 Annotations 包可编译普通产品，未留下声明特性或程序集运行时引用。无参数发布和工作区候选发布请求均被门槛拒绝。 |
| R1-05 NativeAOT 与回归 | macOS arm64 原生程序引用实际打包的 Knowledge，验证清单、bundle 和 Token 快照逐字节往返。305 项 .NET 回归和 11 项 Python 测试通过。安装版 preview 工具重演双产品生成、补发、强制重建及冲突重试，完整/稀疏字节对照通过。 |
| R1-06 至 08 正式发布 | 只读核对时三个 NuGet 目标版本均未发现冲突，预览标签未存在。等待确认正式发布及干净源码候选。 |

本地候选清单 SHA-256 为 `e10c108cc2a8024f3e4a3c145c37734b61de29761c16962c13c3fe2a5a4e770b`。
日志、制品摘要与输入指纹保存在 `.artifacts/verification/r1/`，以 `evidence.log` 为索引。
