# 发布流水线

本文定义 AtomUI 生态项目把 Agent 文档发布到 Agent 文档库（AtomUI 生态实例为 `AtomUI/AtomUI.AgentDocs`）的流水线。
每个生态项目在自己的仓库中用一个 workflow 调用本仓库提供的 workflow 与工具，生成结果统一发布到该库。工具本身不执行
git 操作；检出、提交、推送、重试与镜像同步全部由本文的 workflow 负责。库布局与不可变规则见
[Agent 文档库布局](../../reference/llms/repository-layout.md)。

```text
生态项目仓库 push tag v<version>
  └─ 调用 AtomUI.Tools 的可复用 workflow  publish-agent-docs.yml@agent-docs/v1
       → 知识构建 → Token 计算 → 按产品依赖顺序生成 → 校验 → 一次提交 → 推送到 AtomUI.AgentDocs main
AtomUI.AgentDocs main 收到 push
  ├─ mirror-gitee.yml：git push --mirror 到 Gitee
  └─ 官网部署（由官网仓库自行拉取）
```

## 设计约束

- **通用**：workflow 与 action 中不出现任何生态项目的名称、路径或构建细节；项目差异只通过输入表达（架构原则 1）。
- **可复现**：调用方同时锁定 workflow 版本（引用发布标签）与工具版本（`tool-version`）；同一标签与同一提交重跑，结果逐字节相同。
- **一次运行，一次提交**：一个仓库声明多个产品时，本次运行生成的全部产品版本在同一个提交中推送。

## 两层复用

| 层 | 位置 | 适用 |
| --- | --- | --- |
| 可复用 workflow | `.github/workflows/publish-agent-docs.yml`（`workflow_call`） | 能用一条 `dotnet build` 命令完成知识构建的项目，直接调用 |
| composite action | `.github/actions/agent-docs-build`：安装工具、知识构建、Token 计算<br>`.github/actions/agent-docs-publish`：检出库、生成、校验、提交、推送、重试 | 构建需要额外步骤（特定 SDK、workload、预处理）的项目，在自己的 job 中先完成准备步骤，再依次使用两个 action |

可复用 workflow 只是按顺序调用这两个 action，二者行为一致。

### 版本与引用

- workflow 与 action 随本仓库以标签发布：精确版本 `agent-docs/v<major>.<minor>.<patch>`，以及指向当前最新兼容版本的
  主版本标签 `agent-docs/v<major>`。
- 调用方引用标签，不引用分支：`publish-agent-docs.yml@agent-docs/v1`。不兼容的输入变化只在新的主版本中出现。
- 工具版本由 `tool-version` 单独锁定。workflow 主版本在发布说明中写明它支持的工具版本范围。

## 输入

| 输入 | 必填 | 说明 |
| --- | --- | --- |
| `tool-version` | 是 | `AtomUI.Tools.Agent.Docs` 包版本 |
| `build-command` | 否 | 知识构建命令，默认 `dotnet build -c Release`；workflow 在其后追加 `-p:AtomUIAgentKnowledge=true` |
| `dotnet-global-json` | 否 | 用于安装 SDK 的 `global.json` 路径，默认仓库根的 `global.json` |
| `products` | 否 | 只发布其中列出的产品 ID（逗号分隔）；缺省发布 `agent.config.json` 中的全部产品 |
| `product-version` | 否 | 期望的产品版本，调用方通常从 tag 去掉 `v` 前缀得到；产品版本以知识清单为准，传入时校验每个待发布产品都等于该版本 |
| `library-repository` | 否 | 目标库，默认 `AtomUI/AtomUI.AgentDocs` |
| `force` | 否 | 默认 `false`；为 `true` 时强制重建已存在版本（规则见 [Agent 文档库布局 · 版本目录](../../reference/llms/repository-layout.md)） |

## 凭据

推送凭据在 AtomUI 组织级配置，生态项目仓库不需要各自配置 secret：

| 凭据 | 说明 |
| --- | --- |
| GitHub App（推荐） | 只安装在 Agent 文档库上、只授予 `contents: write` 的组织 App；组织级 secret `AGENT_DOCS_APP_ID`、`AGENT_DOCS_APP_PRIVATE_KEY`，workflow 运行时换取短期 token |
| 组织级 secret `AGENT_DOCS_PUSH_TOKEN` | 不便使用 App 时的替代：对目标库有 `contents: write` 权限的 fine-grained token |

调用方以 `secrets: inherit` 传入组织级 secret。私有仓库（如商业产品）同样可以调用；只有声明为 `public` 的产品才会发布到公开库。

## 步骤

`agent-docs-build`：

1. 安装 `dotnet-global-json` 指定的 SDK，安装 `tool-version` 指定的 `atomui-agent-docs`。
2. 知识构建：执行 `build-command` 并追加 `-p:AtomUIAgentKnowledge=true`，导出任务把各程序集知识清单写入知识汇集目录。
3. 有程序集声明了 Token 集时执行 `atomui-agent-docs tokens`，写入 `token-values.json`。

`agent-docs-publish`：

4. 以 `--filter=blob:none --sparse` 检出目标库，第一阶段只检出 manifest：库根文件、`*/manifest.json`、各待发布产品的
   `<Product>/*/manifest.json`。
5. `atomui-agent-docs plan <仓库根> <库根>`：只读 manifest，输出本次需要的库内路径（基准版本与依赖产品版本的
   `bundle.json`、待发布版本目录），workflow 追加检出这些路径。
6. `atomui-agent-docs generate <仓库根> <库根> --source-commit $GITHUB_SHA [--product <id>]... [--product-version <v>] [--force]`：
   按产品依赖顺序合并、渲染并写入每个产品的版本目录，重建各产品入口与库根入口。
7. `atomui-agent-docs verify` 同参数。
8. 提交：作者为发布机器人；只有一个产品时消息为 `<Product> <version>`，多个产品时为 `<repository> <tag>` 并在正文中逐行列出
   `<Product> <version>`；强制重建时追加 `(rebuilt)`。
9. `git push origin HEAD:main`。

### 并发与重试

多个生态项目可能同时发布。GitHub `concurrency` 只在单仓库内生效，不能跨仓库互斥，因此采用重跑而非合并：

- push 被拒绝时回到步骤 4，以最新 `origin/main` 为基础重跑步骤 4 至 9，最多 3 次；知识构建与 Token 计算（步骤 1 至 3）不重跑；
- 冲突只可能发生在产品入口、库根索引与 manifest，它们都由扫描重建；版本目录的生成是确定性的，重跑结果不变；
- 重跑时若发现目标版本目录已被其他运行写入（同一版本被重复触发），步骤 6 以 `Version <v> already published`
  失败，workflow 视为失败并提示人工确认；
- 产品 ID 已被其他仓库发布时，步骤 6 失败（规则见[叙述文档契约 · agent.config.json](../../reference/agent-docs/narrative-contract.md)）。

### 调用示例

标准项目：

```yaml
on:
  push:
    tags: ['v*']

jobs:
  agent-docs:
    uses: AtomUI/AtomUI.Tools/.github/workflows/publish-agent-docs.yml@agent-docs/v1
    with:
      tool-version: 1.0.0
      product-version: ${{ github.ref_name }}   # workflow 内部去掉 v 前缀
    secrets: inherit
```

构建需要额外步骤的项目：

```yaml
jobs:
  agent-docs:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - run: ./build/prepare.sh                  # 项目自己的准备步骤
      - uses: AtomUI/AtomUI.Tools/.github/actions/agent-docs-build@agent-docs/v1
        with:
          tool-version: 1.0.0
          build-command: dotnet build AtomUI.slnx -c Release
      - uses: AtomUI/AtomUI.Tools/.github/actions/agent-docs-publish@agent-docs/v1
        with:
          product-version: ${{ github.ref_name }}
          app-id: ${{ secrets.AGENT_DOCS_APP_ID }}
          app-private-key: ${{ secrets.AGENT_DOCS_APP_PRIVATE_KEY }}
```

## 产品仓库 PR 校验

生态项目可在 PR CI 中提前发现问题：使用 `agent-docs-build`，再执行 `atomui-agent-docs generate` 输出到临时目录，不推送。
目标库是公开仓库，PR 校验可以只读检出它（按步骤 4、5），以便计算 `since` 与解析依赖产品；不检出时视为没有基准版本，
依赖解析只输出警告。PR 校验不需要任何 secret。

## Gitee 镜像：`mirror-gitee.yml`

位于 Agent 文档库仓库，`on: push: branches: [main]`：

1. checkout 完整历史（`fetch-depth: 0`）；
2. `git push --mirror` 到 `gitee.com/AtomUI/AtomUI.AgentDocs`，凭据为该仓库 secret `GITEE_TOKEN`。

镜像有短暂同步间隙，消费方按[消费契约 · 来源](../../reference/llms/consumer-contract.md)处理。

## 权限与安全

- workflow 只引用 secret 名称，不在日志中输出 token；`permissions` 只声明所需最小权限。
- 目标库 main 只接受机器人推送与维护者手工修复；库内非生成文件（`README.md`、`LICENSE`、`.github/`）由维护者手工维护，
  工具不触碰。
- 不删除任何已发布版本。库的体积在发布时报告；是否需要保留策略待体积达到阈值时再评估（见
  [Agent 文档工具链架构 · 风险](../architecture.md)）。
