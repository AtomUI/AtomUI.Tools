# 叙述文档契约

叙述文档是人写的、机器给不出的内容。它们**不得复述**知识清单中的硬事实（成员列表、类型、默认值、伪类、
Token 表），只能通过标识符引用。

## 产品仓库目录

```text
<productRoot>/
├── docs/agent/
│   ├── agent.config.json          标准版本与合规等级、产品身份、语言、分组标题、可见性（取代 llms.config.json 的源侧职责）
│   ├── product/
│   │   ├── setup.md               安装与注册
│   │   ├── theming.md             主题定制
│   │   ├── rules.md               Agent 规则（必须 / 禁止）
│   │   └── migration/<version>.md 版本迁移
│   ├── components/
│   │   └── <component>.md         组件叙述，文件名 = 组件名 kebab-case（如 button.md）
│   └── i18n/
│       └── <culture>.xlf          成员说明译文（如 zh-CN.xlf）
└── samples/Agent/                 示例工程
```

- 分类由标准统一定义（[LLMs 导出声明规范 · 分类](llms-exports.md)），产品不配置分类；产品使用 `Group` 时，
  在 `agent.config.json` 的 `groups` 中为每个分组 ID 提供各语言标题，形如
  `"groups": { "statistical": { "cn": "统计图表", "en": "Statistical" } }`。
- 叙述文件采用产品默认语言书写；其他语言译本为同目录 `<name>.<lang>.md`。
- `agent.config.json` 的 `standard` 与 `level` 声明产品遵守的标准版本与合规等级，见[标准版本与合规等级](conformance.md)；
  叙述文件不各自声明标准版本。
- 一个组件只有一份叙述文件；`kind` 为 `item` 的组件可以并入其所属控件的叙述文件，用 frontmatter
  `components` 列出。

## 组件叙述

```md
---
components: [T:AtomUI.Desktop.Controls.Button]
summary: 触发一个即时操作。
examples: [button-basic, button-color-variant, button-icon, button-loading]
alternatives:
  - component: T:AtomUI.Desktop.Controls.HyperLinkButton
    when: 跳转到其他页面或外部链接
---

## 何时使用
## 何时不用
## 组合方式
## 注意事项
```

| 部分 | 要求 |
| --- | --- |
| `summary` | 必填；一句话，cn ≤ 80 字符、en ≤ 160 字符，不含链接与换行 |
| `examples` | 必填，至少 1 个；为示例工程中的示例 ID，按出现顺序进入生成页 |
| `alternatives` | 可选；指向相似组件并说明何时改用它，用于避免 Agent 选错组件 |
| `## 何时使用` | 必填；面向任务的使用场景 |
| `## 何时不用` | 必填；明确不适用的场景与替代方案 |
| `## 组合方式` | 可选；与其他组件组合的模式（如 Button 放在 Space、Form 中） |
| `## 注意事项` | 必填；每条为一个列表项，以 **必须** / **禁止** / **注意** 开头，写 Agent 容易犯的错 |

英文译本的章节标题为 `## When to use`、`## When not to use`、`## Composition`、`## Pitfalls`。

正文中引用 API 一律用反引号包住标识符：`` `Button.IsLoading` ``、`` `atom:Space` ``、
`` `ButtonTokenKind.ContentPadding` ``。生成器对照知识清单校验这些引用（见 [校验与验收](validation.md)）。

## 产品级叙述

| 文件 | 必含内容 |
| --- | --- |
| `setup.md` | 需要引用的包及何时需要；`Program.cs` 最小启动代码（引用示例 ID）；`App` 类要求（如必须 `partial`）；AXAML 命名空间与推荐前缀；可选能力的注册方法 |
| `theming.md` | 全局 Token 覆盖、算法组合、子树主题（如 `ThemeConfigProvider`）、Semantic Part 定制入口、自定义 ControlTheme 的边界 |
| `rules.md` | Agent 规则列表；每条规则有稳定 ID（如 `R-NAMESPACE-CONFLICT`）、等级（必须 / 禁止）、一句话规则、反例与正例 |
| `migration/<version>.md` | 该版本的破坏性变更：旧写法 → 新写法表格，以及无法自动迁移的说明 |

`rules.md` 示例：

```md
## R-NAMESPACE-CONFLICT
- 等级：必须
- 规则：在 AXAML 中使用 AtomUI 控件时必须带 `atom:` 前缀；Button、Window 等与 Avalonia 同名。
- 反例：`<Button Content="OK"/>`
- 正例：`<atom:Button Content="OK"/>`
```

## 成员说明译文

`docs/agent/i18n/<culture>.xlf` 使用 XLIFF 2.1，`<unit id>` 为知识清单中的文档注释 ID，`<source>` 为英文
`<summary>` 原文（用于检测原文变更后译文过期），`<target>` 为译文：

```xml
<unit id="P:AtomUI.Desktop.Controls.Button.IsLoading">
  <segment>
    <source>Whether the button shows a loading indicator and ignores clicks.</source>
    <target>是否显示加载状态；加载中不响应点击。</target>
  </segment>
</unit>
```

继承自 Avalonia 的成员可以不提供译文，生成页回退为英文说明。

xlf 由 `atomui-agent-docs i18n sync` 维护（把首行为 `id<TAB>en<TAB>zh` 的 tsv 译文底稿合并进 xlf，同一 ID
以后出现者为准），`atomui-agent-docs i18n check` 对照知识清单报告原文已变更（`stale`）或缺少译文（`missing`）的
本程序集成员。

## 示例工程

`samples/Agent/` 是一个只引用产品公开 NuGet 包的 Avalonia 应用工程，不引用 Gallery、测试或内部项目。

```text
samples/Agent/
├── AtomUI.Agent.Samples.csproj
├── Program.cs                     最小启动代码，同时作为示例 setup-program
└── Examples/<Component>/<ExampleId>.axaml(.cs)
```

- 每个示例是一个 `UserControl`，根元素带注释 `<!-- example: button-loading | 加载状态 | Loading state -->`，
  依次为示例 ID、各语言标题。
- 示例只使用公开 API、内联数据或示例自身 code-behind 中的简单数据；禁止 `gallery:` 资源、
  ViewModel 框架与外部服务。
- 单个示例不超过 60 行，聚焦一个用法。
- 工程在 CI 中编译（`AtomUIAgentKnowledge=true` 流水线），编译失败即标准校验失败。
