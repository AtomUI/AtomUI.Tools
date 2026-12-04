# 校验与验收

标准是否被遵守由机器判定，不依赖评审。校验分三层：编译期（Analyzer）、生成期（`atomui-agent-docs`）、
验收期（任务评测）。

## 编译期

`AtomUIAgentKnowledge=true` 时启用 [代码侧约定](code-conventions.md) 中的 `ATOMUIAGENT*` 规则。产品 CI 应把
`ATOMUIAGENT001`、`ATOMUIAGENT003`、`ATOMUIAGENT008` 设为错误；其余规则在达标后逐步升级。

## 生成期

生成器在合并事实与叙述时执行以下检查，任一失败即生成失败，不写入 LLMS 库：

| 检查 | 失败条件 |
| --- | --- |
| 覆盖 | 每个 `kind` 为 `control`/`service`/`helper` 的组件都必须有叙述文件；叙述文件 frontmatter 引用的组件 ID 必须存在于知识清单 |
| 必填 | 叙述缺少 `summary`、`examples` 或必填章节；摘要超长或含链接 |
| 引用 | 叙述与产品指南中反引号内形如 `Type`、`Type.Member`、`<前缀>:Type`（前缀取自知识清单 `xmlns`）、`<引用枚举>.<成员>`（Token 引用入口，见[主题知识契约](theme-contract.md)）的标识符在知识清单中不存在 |
| 示例 | `examples` 中的示例 ID 在示例工程中不存在；示例使用了 `gallery:` 前缀或非公开类型 |
| 译文 | 语言列表中的语言缺少某个自有成员的译文；译文 `<source>` 与当前英文 `<summary>` 不一致（原文已变更，译文过期） |
| 规则 | 组件页引用的规则 ID 不存在于 `rules.md` |
| 弃用 | 叙述或示例中使用了已弃用成员 |

## CI 门禁

生成期检查按产品在 `agent.config.json` 中声明的合规等级启用，见[标准版本与合规等级](conformance.md)。

产品仓库的 PR 流水线执行：

1. `dotnet build -p:AtomUIAgentKnowledge=true`（含 Analyzer 与知识抽取）；
2. 编译 `samples/Agent`；
3. 运行 Token 计算步骤；
4. `atomui-agent-docs generate` 到临时目录（不发布），触发全部生成期检查。

日常开发构建不执行以上任何步骤。

## 任务评测（验收）

评测证明文档真正提升了 Agent 写出正确代码的能力，而不只是格式合规。

- **任务集**：位于 AtomUI.Tools `eval/agent-docs/tasks/`，每个任务包含一句自然语言需求、目标产品与版本、
  判定方式（生成的工程能编译，以及可选的断言脚本）。初版覆盖三类任务各至少 10 个：写业务 UI、主题定制、接入与升级。
- **度量**：同一模型在「无文档」与「提供 llms 文档」两种条件下的编译通过率与断言通过率。
- **基线与门槛**：首次评测结果记为基线；之后每次标准或生成器变更，提供文档条件下的通过率不得低于基线，
  下降即视为回归。
- 评测在发布前手动或定时运行，不进入 PR 门禁（成本与波动性较高）。
