# 叙述文档契约

叙述文档是人写的、机器给不出的内容。它们**不得复述**知识清单中的硬事实（成员列表、类型、默认值、伪类、
Token 表），只能通过标识符引用。

## 仓库目录

一个仓库可以发布一个或多个产品。仓库级声明的位置固定；每个产品的叙述根与示例工程由声明给出：

```text
<仓库根>/
├── docs/agent/agent.config.json   仓库级声明（位置固定，见下文）
├── <narrativeRoot>/               每个产品一个叙述根；仓库只有一个产品时默认为 docs/agent/
│   ├── product/
│   │   ├── setup.md               安装与注册
│   │   ├── theming.md             主题定制
│   │   ├── rules.md               Agent 规则（必须 / 禁止）
│   │   └── migration/<version>.md 版本迁移
│   ├── components/
│   │   └── <component>.md         组件叙述，文件名 = 组件名 kebab-case（如 button.md）
│   └── i18n/
│       └── <culture>.xlf          成员说明译文（如 zh-CN.xlf）
└── <samples>/                     每个产品一个示例工程；仓库只有一个产品时默认为 samples/Agent/
```

- 分类由标准统一定义（[LLMs 导出声明规范 · 分类](llms-exports.md)），产品不配置分类；产品使用 `Group` 时，
  在 `agent.config.json` 该产品的 `groups` 中为每个分组 ID 提供各语言标题。
- 叙述文件采用产品默认语言书写；其他语言译本为同目录 `<name>.<lang>.md`。
- 叙述文件不各自声明标准版本，标准版本与合规等级由 `agent.config.json` 声明。
- 一个组件只有一份叙述文件；`kind` 为 `item` 的组件可以并入其所属控件的叙述文件，用 frontmatter
  `components` 列出。

## agent.config.json

仓库级声明：仓库遵守的标准版本、工具要加载的项目，以及仓库发布的全部产品。它是产品向工具提供配置的唯一位置，产品不需要为
Agent 文档设置任何 MSBuild 属性或构建配置。它取代 P1 `llms.config.json` 的源侧职责。

```json
{
  "standard": 1,
  "repository": "AtomUI/AtomUI",
  "projects": ["AtomUI.slnx"],
  "targetFramework": "net10.0",
  "ignoredAssemblies": ["AtomUI.Toolkits.GalleryBase"],
  "ruleSeverity": { "ATOMUIAGENT001": "error", "ATOMUIAGENT003": "error", "ATOMUIAGENT008": "error" },
  "products": [
    {
      "id": "AtomUI.Desktop",
      "aliases": ["desktop"],
      "displayName": "AtomUI Desktop",
      "description": { "cn": "AtomUI 桌面端控件库……", "en": "AtomUI desktop control library……" },
      "level": "L2",
      "visibility": "public",
      "languages": ["cn", "en"],
      "defaultLanguage": "cn",
      "assemblies": ["AtomUI.Controls", "AtomUI.Core", "AtomUI.Desktop.Controls"],
      "carrierPackage": "AtomUI.Desktop.Controls",
      "narrativeRoot": "docs/agent/desktop",
      "samples": "samples/Agent.Desktop",
      "themeFiles": ["src/AtomUI.Desktop.Controls/**/Themes/**/*.axaml"],
      "groups": { "statistical": { "cn": "统计图表", "en": "Statistical" } },
      "relatedDocs": [ ["Ant Design", "https://ant.design/"] ]
    },
    {
      "id": "AtomUI.DesignLanguages.AntDesign",
      "displayName": "AtomUI Design Language: Ant Design",
      "description": { "cn": "……", "en": "……" },
      "level": "L1",
      "visibility": "public",
      "languages": ["cn", "en"],
      "defaultLanguage": "cn",
      "assemblies": ["AtomUI.DesignLanguages.AntDesign", "AtomUI.Desktop.Controls.Themes.AntDesign"],
      "narrativeRoot": "docs/agent/antdesign",
      "samples": "samples/Agent.AntDesign"
    }
  ]
}
```

示例中的产品划分只用于说明格式；如何划分产品由各仓库决定。

| 字段 | 说明 |
| --- | --- |
| `standard` | 必填；仓库遵守的[标准版本](conformance.md)，对仓库内全部产品生效 |
| `repository` | 必填；源仓库标识 `<owner>/<name>`，写入知识包来源信息，并用于产品 ID 归属校验 |
| `projects` | 必填；工具要加载的解决方案或项目文件，相对仓库根。工具自己加载它们做语义分析，不参与产品的编译 |
| `targetFramework` | 项目有多个目标框架时必填；工具按该目标框架加载 |
| `ignoredAssemblies` | 可选；`projects` 中会被加载、但不属于任何产品的程序集（如 Gallery、测试、工具），不抽取 |
| `ruleSeverity` | 可选；规范检查规则 ID 到 `warning` 或 `error` 的映射，默认全部为 `warning` |
| `extractionPlugins` | 可选；产品抽取插件的项目文件路径列表，见 [Agent 知识抽取](../../tools/agent-docs/extraction.md) |
| `products` | 必填，至少一项；按下表声明每个产品 |

| 产品字段 | 说明 |
| --- | --- |
| `id` | 必填；产品 ID，即 Agent 文档库中的产品目录名。生态内唯一，匹配 `^[A-Za-z0-9][A-Za-z0-9._-]*$`；发布后不得改名，改名等同于新产品 |
| `aliases` | 可选；产品的短名称，供 CLI、MCP 等消费方按短名查找产品（如 `desktop`）。小写 kebab-case，生态内与全部产品 ID、别名都不重复；发布后只可新增，不可移除 |
| `displayName` | 必填；页面中展示的产品名 |
| `description` | 必填；本地化文本，覆盖 `languages` 中的全部语言，用于各层 llms.txt 与 manifest |
| `level` | 必填；合规等级 `L1`、`L2`、`L3`（见[标准版本与合规等级](conformance.md)） |
| `visibility` | 必填；`public` 或 `internal`。公开的 Agent 文档库只接收 `public` 产品 |
| `languages` / `defaultLanguage` | 必填；语言代码限于工具内置的语言表（当前 `cn`、`en`），`languages` 必须包含 `defaultLanguage` |
| `assemblies` | 必填；属于本产品的程序集名。一个程序集只能属于一个产品；这些程序集的版本必须一致，该版本即产品版本 |
| `carrierPackage` | 可选；承载包内文档的 NuGet 包，必须是本产品某个程序集的包 ID |
| `narrativeRoot` | 叙述根目录，相对仓库根。仓库只有一个产品时可省略（默认 `docs/agent`）；多个产品时必填，且互不相同、互不嵌套 |
| `samples` | 示例工程目录，相对仓库根。仓库只有一个产品时可省略（默认 `samples/Agent`）；多个产品时，需要示例的产品必填，且互不相同 |
| `themeFiles` | 可选；本产品主题 AXAML 的 glob 列表，相对仓库根，用于抽取主题来源默认值与抽象模板结构；缺省为本产品各项目目录下的 `**/Themes/**/*.axaml`。显式空数组表示本轮没有主题文件输入 |
| `groups` | 可选；分组 ID 到各语言标题的映射，只能包含本产品程序集中 `LLMsExport` 使用的分组 |
| `relatedDocs` | 可选；产品 llms.txt `## Optional` 节中的外链，`[标题, 绝对 http(s) URL]` 二元组列表 |

规则：

- **程序集归属**：`projects` 加载到的每个带导出声明的程序集必须恰好属于一个产品，或列在 `ignoredAssemblies` 中，否则失败，
  不静默丢弃。
- **同仓库多产品的顺序**：一次运行按产品间依赖排序（产品 A 的程序集引用了产品 B 的程序集，则先生成 B），先生成的
  产品知识包对后生成的产品可见，就像它已在 Agent 文档库中一样；存在循环依赖时失败。
- **产品 ID 归属**：发布时，若 Agent 文档库中已存在同 ID 产品，且其最新版本知识包的 `provenance.repository` 与本仓库不同，
  发布失败。一个产品 ID 只能由一个仓库发布。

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
`` `ButtonTokenKey.ContentPadding` ``。工具对照知识清单校验这些引用（见 [校验与验收](validation.md)）。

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

叙述根下的 `i18n/<culture>.xlf` 使用 XLIFF 2.1，`<unit id>` 为知识清单中的文档注释 ID，`<source>` 为英文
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

每个产品的示例工程（`samples` 声明的目录，单产品默认 `samples/Agent/`）是一个只引用本产品公开 NuGet 包的
Avalonia 应用工程，不引用 Gallery、测试或内部项目。

```text
<samples>/
├── <示例工程名>.csproj
├── Program.cs                     最小启动代码，同时作为示例 setup-program
└── Examples/<Component>/<ExampleId>.axaml(.cs)
```

- 每个示例是一个 `UserControl`，根元素带注释 `<!-- example: button-loading | 加载状态 | Loading state -->`，
  依次为示例 ID、各语言标题。
- 示例只使用公开 API、内联数据或示例自身 code-behind 中的简单数据；禁止 `gallery:` 资源、
  ViewModel 框架与外部服务。
- 单个示例不超过 60 行，聚焦一个用法。
- 工程在发布流水线与 PR 校验中编译，编译失败即标准校验失败。
