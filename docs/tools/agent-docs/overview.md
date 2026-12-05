# Agent 文档工具

`atomui-agent-docs` 消费 [AtomUI Agent 文档标准](../../reference/agent-docs/overview.md) 的仓库声明，
抽取和合并知识，并将同一份知识包渲染发布到本地 Agent 文档库。

| 入口 | 操作 |
| --- | --- |
| `extract <repo>` | 抽取程序集清单。参见 [知识抽取](extraction.md) |
| `tokens capture <repo>` / `tokens <repo>` | 从当前抽取上下文捕获常规构建凭据，再独立执行逐产品快照。参见 [Token 快照](#token-快照) |
| `bundle <repo> [<library>]` | 合并产品知识包，写入工作目录 |
| `plan <repo> <library> [--publish]` | 只读规划。加 `--publish` 时，从产品与所选历史版本的 manifest 列出入口重建和校验所需的 `publishReadPaths` |
| `generate <repo> <library>` | 渲染、校验并一次提交本批版本及索引。可用 `--plan <file>` 校验发布前输入 |
| `verify <repo> <library>` | 只读比对指定版本和三级 manifest，检查生成文件、路径与链接 |
| `generate --rerender <library> --product <id> --product-version <v>` | 用已发布知识包重绘页面，保持原 bundle 字节 |
| `generate <repo> <library> --force` | 从目标版本原源提交复抽取并重建，含 Token 的版本重新执行快照 |
| `run <library> <repo>...` | 抽取多个仓库并按产品依赖组包，全批通过后一次写库。含 Token 的产品使用各仓库已捕获的构建凭据 |
| `i18n sync/check` | [维护成员译文](extraction.md) |

源仓发布默认读取并核验 Git HEAD 及工作区状态。显式 `--allow-dirty` 用于本地演练，省略源提交。
普通发布拒绝已有版本目录。重新渲染或强制重建需检出完整目标版本目录，保证清理范围可见。
单产品可加 `--package-output <directory>` 导出版本级文件集，该目录在文档库之外且尚不存在。
真实库 Git 提交、推送与重试由 [发布流程](publishing.md) 编排。


## Token 快照

恢复产品项目后，以同一份源码选择执行下列命令。多目标项目按仓库配置或给出显式目标框架，非默认配置应在抽取时明确指定。

```text
atomui-agent-docs extract <repo> [--target-framework <tfm>] [--configuration <name>]
atomui-agent-docs tokens capture <repo> [--product <id>]...
atomui-agent-docs tokens <repo> [--product <id>]...
```

`tokens capture` 读本次抽取凭据，在干净的实际 HEAD 上以该项目的 TFM 与配置启动常规 MSBuild 构建。
只有成功 Csc 事件和实际编译产物核对通过才写 `<work-dir>/token-build.json`。相同来源和仍然匹配的运行时文件可复用有效凭据。
`--build-receipt <path>` 可显式选择凭据，`run` 和 `generate --force` 从各仓库的默认工作目录读取它。
实际计算由逐产品的子进程完成，输出固定为 `<work-dir>/tokens/<Product>/token-values.json` 及外置 `receipt.json`。
一个产品失败时整批保留已有文件。正式 `generate`、`verify` 比对当前抽取身份和快照凭据；已发布版本重渲染直接使用包内的取值。
