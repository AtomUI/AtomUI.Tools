# 发布流水线

本文定义生态产品把 LLMS 文档发布到 AtomUI.LLMs 的流水线。生成器本身不执行 git 操作；提交、推送、重试与镜像同步
全部由本文的 workflow 负责。库布局与不可变规则见 [LLMS 库布局](../../reference/llms/repository-layout.md)。

```text
产品仓库 push tag v<version>
  └─ 调用 AtomUI.Tools 的可复用 workflow  publish-llms.yml
       → 生成 → 校验 → 提交 → 推送到 AtomUI.LLMs main
AtomUI.LLMs main 收到 push
  ├─ mirror-gitee.yml：git push --mirror 到 Gitee
  └─ 官网部署（由官网仓库自行拉取）
```

## 可复用 workflow：`publish-llms.yml`

位于本仓库 `.github/workflows/publish-llms.yml`，以 `workflow_call` 暴露。

| 输入 | 必填 | 说明 |
| --- | --- | --- |
| `product-version` | 是 | 产品版本；调用方通常从 tag 去掉 `v` 前缀得到 |
| `generator-version` | 是 | `AtomUI.Tools.LLMsGenerator` 包版本，锁定生成器，保证可复现 |
| `config` | 否 | 配置相对路径，缺省使用生成器默认值 |
| `library-repository` | 否 | 目标库，默认 `AtomUI/AtomUI.LLMs` |
| `force` | 否 | 默认 `false`；为 `true` 时传 `--force` 重刷已存在版本 |

| Secret | 说明 |
| --- | --- |
| `LLMS_PUSH_TOKEN` | 对目标库有 `contents: write` 权限的 token，由调用方仓库配置 |

步骤：

1. checkout 产品仓库（调用方 ref）。
2. 安装 `generator-version` 指定的 `atomui-llms-gen`。
3. checkout 目标库，`git fetch` 后 `reset --hard origin/main`。
4. `atomui-llms-gen generate <product> <library> --product-version <v> --source-commit $GITHUB_SHA [--force]`。
5. `atomui-llms-gen verify` 同参数。
6. 提交：作者为发布机器人，消息 `<Product> <version>`（重刷为 `<Product> <version> (regenerated)`）。
7. `git push origin HEAD:main`。

### 并发与重试

多个产品可能同时发布。GitHub `concurrency` 只在单仓库内生效，不能跨产品仓库互斥，因此采用重跑而非合并：

- push 被拒绝时回到步骤 3，以最新 `origin/main` 为基础重跑步骤 4 至 7，最多 3 次；
- 冲突只可能发生在产品入口、库根索引与 manifest，它们都由扫描重建；版本目录的生成是确定性的，重跑结果不变；
- 重跑时若发现目标版本目录已被其他运行写入（同一版本被重复触发），步骤 4 以 `Version <v> already published`
  失败，workflow 视为失败并提示人工确认。

### 调用示例

```yaml
on:
  push:
    tags: ['v*']

jobs:
  llms:
    uses: AtomUI/AtomUI.Tools/.github/workflows/publish-llms.yml@main
    with:
      product-version: ${{ github.ref_name }}   # workflow 内部去掉 v 前缀
      generator-version: 1.0.0
    secrets:
      LLMS_PUSH_TOKEN: ${{ secrets.LLMS_PUSH_TOKEN }}
```

## 产品仓库 PR 校验

产品仓库可在 PR CI 中提前发现源契约问题：向临时目录执行 `generate --product-version 0.0.0-ci`，
不推送。该检查不依赖目标库，也不需要 secret。

## Gitee 镜像：`mirror-gitee.yml`

位于 AtomUI.LLMs 仓库，`on: push: branches: [main]`：

1. checkout 完整历史（`fetch-depth: 0`）；
2. `git push --mirror` 到 `gitee.com/AtomUI/AtomUI.LLMs`，凭据为 AtomUI.LLMs 仓库 secret `GITEE_TOKEN`。

镜像有短暂同步间隙，消费方按 [消费契约 · 镜像](../../reference/llms/consumer-contract.md) 处理。

## 权限与安全

- workflow 只引用 secret 名称，不在日志中输出 token；`permissions` 只声明所需最小权限。
- 目标库 main 只接受机器人推送与维护者手工修复；库内非生成文件（`README.md`、`LICENSE`、`.github/`）由维护者手工维护，
  生成器不触碰。
