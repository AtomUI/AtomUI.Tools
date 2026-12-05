# 产品知识包 schema

产品知识包是一个产品版本的全部 Agent 知识：各程序集的知识清单、Token 数值、叙述、产品指南、规则、示例与译文，
在合并阶段合为一份，并解析好版本信息与跨产品引用。它位于 Agent 文档库 `<Product>/<version>/bundle.json`，登记在版本级
manifest 的 `bundle` 字段中，与版本目录一起不可变（例外见 [Agent 文档库布局 · 版本目录](../llms/repository-layout.md)）。

知识包是渲染页面的唯一输入，也是 AtomUI.Cli、MCP 等程序消费方唯一的结构化输入；程序不解析页面获取事实。
它在管线中的位置见 [Agent 文档工具链架构](../../tools/architecture.md)。

本文只定义合并阶段**新增或改变**的内容。条目内部与知识清单相同的结构（属性、事件、方法、伪类、Semantic Part、
模板部件、数据契约、枚举成员等）以[知识清单 schema](knowledge-schema.md) 为准，不在此复述。

## 通用规则

- **编码**：UTF-8 无 BOM；紧凑 JSON（不含无意义空白），文件以单个 LF 结尾；属性顺序与本文示例一致。本文示例为便于阅读做了缩进。
- **省略**：值未知或不适用时省略属性，不写 `null`；空数组省略。
- **确定性**：同一组输入（知识清单、`token-values.json`、叙述目录、示例工程、译文，以及读取到的库内其他知识包）产出逐字节
  相同的知识包；不含生成时间、绝对路径或机器相关信息。
- **标识符**：沿用知识清单的 .NET 文档注释 ID；外部程序集的类型写作 `<类型ID>@<程序集版本>`。
- **排序**：条目数组按 `id` 序数排序；`examples`、`guides`、`rules` 按 `id` 序数排序；成员数组保持知识清单中的顺序。
- **兼容**：消费方必须拒绝不认识的 `schemaVersion`；同一 `schemaVersion` 内只允许新增可选属性，消费方必须忽略未知属性。

## 语言与本地化文本

- 语言代码使用 Agent 文档库的语言代码（当前 `cn`、`en`），产品在 `agent.config.json` 中声明语言及默认语言。
- **本地化文本**是以语言代码为键的对象，如 `{ "cn": "触发一个即时操作。", "en": "Triggers an immediate operation." }`。
  键按「默认语言在前，其余按声明顺序」排列；缺少某语言时省略该键，渲染时回退到默认语言并注明。
- **成员说明**（来自 XML `<summary>`）的本地化文本**总是**包含 `en` 键，值为英文原文；其他键来自
  产品叙述根下 `i18n/<culture>.xlf` 中 `<source>` 与当前原文一致的译文，过期译文不并入。语言代码与 xlf 文化名的对应：
  `cn` ↔ `zh-CN`，`en` ↔ `en-US`。
- **叙述片段**以 CommonMark 存储，不含叙述文件中的 `##` 章节标题（标题由[生成页面模板](page-template.md)提供）。
  正文中反引号内的 API 标识符原样保留，解析得到的条目 ID 另行列在 `references` 中。

## 顶层

```json
{
  "schemaVersion": 1,
  "provenance": {},
  "product": {},
  "assemblies": [],
  "dependencies": [],
  "components": [],
  "dataTypes": [],
  "enums": [],
  "globalTokens": [],
  "standaloneControlTokens": [],
  "tokenVariants": [],
  "externalTokenValues": [],
  "externalTypes": [],
  "guides": [],
  "rules": [],
  "examples": [],
  "extensionDescriptors": [],
  "extensions": {}
}
```

## provenance

```json
{
  "standard": 1,
  "conformanceLevel": "L2",
  "product": "AtomUI.Desktop",
  "version": "6.3.2",
  "repository": "AtomUI/AtomUI",
  "sourceCommit": "a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6e7f8a9b0",
  "extractor": { "name": "AtomUI.Tools.Agent.Extraction", "version": "1.1.0" },
  "tool": { "name": "atomui-agent-docs", "version": "1.1.0" },
  "themeContract": 1,
  "sinceBase": "6.3.1"
}
```

| 字段 | 说明 |
| --- | --- |
| `standard` / `conformanceLevel` | 产品在 `agent.config.json` 中声明并已通过校验的标准版本与合规等级（见[标准版本与合规等级](conformance.md)） |
| `product` / `version` | 产品 ID 与产品版本；版本取自各程序集知识清单的 `assembly.version`，必须一致 |
| `repository` | 源仓库标识，取自 `agent.config.json` 的 `repository`；用于产品 ID 归属校验（见[叙述文档契约 · agent.config.json](narrative-contract.md)） |
| `sourceCommit` | 可选；源仓库提交 |
| `extractor` | 产出知识清单的抽取算法程序集；各程序集清单的 `extractor` 必须相同 |
| `tool` | 执行合并的工具名称与版本。重新渲染不改变知识包，因此这里记录的是合并时的版本，渲染所用版本见 manifest `generator` |
| `themeContract` | 可选；`token-values.json` 的主题知识契约版本，没有 Token 数值时省略 |
| `sinceBase` | 可选；计算 `since` 时使用的基准版本，没有基准（首个收录版本）时省略。基准规则见 [Agent 文档库布局 · 版本比对](../llms/repository-layout.md) |

## product

```json
{
  "id": "AtomUI.Desktop",
  "aliases": ["desktop"],
  "displayName": "AtomUI Desktop",
  "description": { "cn": "AtomUI 桌面端控件库……", "en": "AtomUI desktop control library……" },
  "defaultLanguage": "cn",
  "languages": ["cn", "en"],
  "visibility": "public",
  "carrierPackage": "AtomUI.Desktop.Controls",
  "groups": [ { "id": "statistical", "titles": { "cn": "统计图表", "en": "Statistical" } } ],
  "relatedDocs": [ { "title": "Ant Design", "url": "https://ant.design/" } ]
}
```

- 全部取自 `agent.config.json` 中该产品的条目；`groups` 只列出本版本实际使用的分组。
- 程序集只包含该产品 `assemblies` 中声明的程序集；同一仓库的其他产品是本知识包的依赖产品，按 `dependencies[]` 解析。
- `visibility` 为本知识包的输出类别（`public`、`internal`）。知识包只包含可见性允许的条目；公开的 Agent 文档库只接收 `public` 知识包。
- `carrierPackage` 可选，是承载包内文档的 NuGet 包。

## assemblies[]

```json
{
  "name": "AtomUI.Desktop.Controls",
  "packageId": "AtomUI.Desktop.Controls",
  "xmlns": [ { "uri": "https://atomui.net", "prefix": "atom", "clrNamespaces": ["AtomUI.Desktop.Controls"] } ]
}
```

来自各程序集知识清单的 `assembly` 与 `xmlns`，按 `name` 序数排序。各程序集版本已在 `provenance.version` 统一，不再重复。

## dependencies[]

```json
{ "packageId": "AtomUI.Controls", "version": "6.3.2", "product": "AtomUI.Desktop", "productVersion": "6.3.2" }
```

- 各程序集知识清单 `dependencies` 的并集；同一包出现不同版本时合并失败。
- `product` / `productVersion` 可选：按库级 manifest 的 `packages` 把包解析到生态产品，再按[消费契约](../llms/consumer-contract.md)的
  版本解析规则确定库内版本。无法解析时省略，并输出警告。依赖属于本产品自身的包时不出现在此。

## 条目：components[]、dataTypes[]、enums[]、globalTokens[]

条目结构以知识清单为准，合并阶段做以下改变：

| 改变 | 适用范围 | 规则 |
| --- | --- | --- |
| 新增 `assembly` | 全部条目 | 声明该条目的程序集名，引用 `assemblies[].name` |
| `summary` 改为本地化文本 | 条目与其全部成员、枚举成员、Token | 成员说明规则见「语言与本地化文本」。组件的 `summary` 在 L2 及以上取叙述 frontmatter 的 `summary`，L1 取类型 `<summary>` |
| 新增 `since` | 条目与其全部成员、枚举成员、Semantic Part、Token | 按版本比对规则计算；源码显式声明的版本优先 |
| Token 新增 `values` | `controlTokens.tokens[]`、`standaloneControlTokens[].tokens[]`、`globalTokens[]` | 来自取值产品的 `token-values.json`，键为 `tokenVariants[].id`；没有 Token 数值时省略 |
| 新增 `narrative` | `components[]` | 见下文 |
| `extensions` 保留 | 条目 | 原样并入，描述合并到顶层 `extensionDescriptors` |

### standaloneControlTokens[]

v1 可选字段，空数组省略。条目沿用清单的 Token 集文档注释 ID，增加所属声明程序集 `assembly`，按 `id` 序数排序。
`kindType` 有声明时保留。成员沿用静态名称和类型，说明按知识包语言规则合并，并计算 `since`。独立集合省略
`identity`，其 ID 在独立集合和组件内集合之间唯一。

```json
{
  "id": "T:AtomUI.Theme.IndependentToken",
  "assembly": "AtomUI.Theme",
  "tokens": [
    {
      "name": "Padding",
      "type": "Avalonia.Thickness",
      "summary": { "en": "The content padding." },
      "since": "6.1.0",
      "values": { "light": "4,2" }
    }
  ]
}
```

### components[].narrative

```json
{
  "source": "docs/agent/components/button.md",
  "usage": { "cn": "- 标记一个操作命令……", "en": "- Marks an operation command……" },
  "notUsage": { "cn": "……", "en": "……" },
  "composition": { "cn": "……", "en": "……" },
  "pitfalls": { "cn": "- **必须** 在 AXAML 中写 `atom:Button`……", "en": "……" },
  "alternatives": [ { "component": "T:AtomUI.Desktop.Controls.HyperLinkButton", "when": { "cn": "跳转到其他页面或外部链接", "en": "Navigating to another page or an external link" } } ],
  "examples": ["button-basic", "button-loading"],
  "rules": ["R-NAMESPACE-CONFLICT"],
  "references": ["P:AtomUI.Desktop.Controls.Button.IsLoading", "T:AtomUI.Desktop.Controls.Space"]
}
```

- 字段与[叙述文档契约](narrative-contract.md)的组件叙述一一对应：`usage`、`notUsage`、`composition`、`pitfalls` 分别是
  「何时使用」「何时不用」「组合方式」「注意事项」章节；`source` 是默认语言叙述文件相对仓库根的路径，只用于追溯。
- `rules` 是注意事项中引用的规则 ID；`references` 是叙述中全部反引号标识符解析得到的条目 ID，按序数排序。
- 一份叙述文件以 frontmatter `components` 覆盖多个组件时，`narrative` 只挂在列表中的第一个组件上，其余组件写
  `"narrativeOf": "<第一个组件的 ID>"`。
- L1 产品的组件没有 `narrative`。

## tokenVariants[]

`token-values.json` 中 `variants` 原样并入：`{ "id", "dimensions": {}, "featured": bool }`，顺序即展示顺序，第一个为默认取值组合
（格式见[主题知识契约 · Token 快照入口](theme-contract.md#token-快照入口)）。

## externalTokenValues[]

```json
{
  "tokenSet": "T:AtomUI.Desktop.Controls.ButtonToken",
  "product": "AtomUI.Desktop",
  "productVersion": "6.3.2",
  "values": { "ContentPadding": { "arc-light": "16,6" } }
}
```

本产品为**依赖产品**声明的 Token 集提供的取值（例如设计语言类产品为 AtomUI 组件 Token 提供取值）。`product` /
`productVersion` 是 Token 集所在的产品版本，按 `dependencies[]` 解析；取值的键引用本知识包的 `tokenVariants[].id`。可选的 `url` 只在有明确可移植的该版本页面地址时填写。

## externalTypes[]

```json
{ "id": "T:AtomUI.Controls.AbstractButton", "product": "AtomUI.Desktop", "productVersion": "6.3.2" }
```

本知识包引用的外部类型（`baseTypes`、`declaredBy`、成员类型等）中，能在依赖产品知识包里找到条目的类型。渲染器据此生成
指向该产品版本页面的链接时，使用明确给出的可选 `url`。没有可移植 URL 时显示名称与已解析版本。未列出的外部类型沿用知识清单中的原名称和程序集版本。

## guides[]

```json
{
  "id": "migration-6.2.0",
  "kind": "migration",
  "version": "6.2.0",
  "source": "docs/agent/product/migration/6.2.0.md",
  "content": { "cn": "……", "en": "……" },
  "examples": [],
  "references": ["T:AtomUI.Desktop.Controls.Button"]
}
```

- `kind` 取 `setup`、`theming`、`migration`；`id` 为 `setup`、`theming`、`migration-<version>`；只有 `migration` 带 `version`。
- `content` 是整篇指南（去掉 H1），可含 `##` 小节；`examples` 是正文引用的示例 ID（如 `setup` 引用 `setup-program`）。
- 页面标题由页面模板按 `kind` 提供。`rules.md` 不进入 `guides`，见 `rules[]`。

## rules[]

```json
{
  "id": "R-NAMESPACE-CONFLICT",
  "level": "must",
  "statement": { "cn": "在 AXAML 中使用 AtomUI 控件时必须带 `atom:` 前缀……", "en": "……" },
  "badExample": "<Button Content=\"OK\"/>",
  "goodExample": "<atom:Button Content=\"OK\"/>",
  "references": ["T:AtomUI.Desktop.Controls.Button"]
}
```

- 来自 `rules.md` 及其译本；`level` 取 `must`（必须）、`must-not`（禁止）。
- 反例与正例是代码，与语言无关，取自默认语言文件；译本中的反例、正例必须与之相同，否则合并失败。

## examples[]

```json
{
  "id": "button-loading",
  "titles": { "cn": "加载状态", "en": "Loading state" },
  "files": [
    { "path": "Examples/Button/ButtonLoading.axaml", "language": "axaml", "content": "<UserControl ……" },
    { "path": "Examples/Button/ButtonLoading.axaml.cs", "language": "csharp", "content": "……" }
  ]
}
```

- 来自产品示例工程；`titles` 取示例根元素注释中的各语言标题，`path` 相对示例工程目录。
- `files` 按 `.axaml`、`.axaml.cs` 顺序；`content` 是去掉示例标记注释后的源码，换行统一为 LF。
- `setup-program` 示例取自 `Program.cs`，只有一个 `csharp` 文件。
- 只收录被组件叙述或指南引用的示例；未被引用的示例不进入知识包。

## extensionDescriptors 与 extensions

结构与规则见[知识清单 schema · extensions](knowledge-schema.md)。合并时各程序集的描述合并到顶层，同一命名空间在多个程序集中
出现时描述必须完全相同；顶层 `extensions` 为文档级扩展的合并结果，同一命名空间同一字段的值冲突时合并失败。

## 合规等级与内容

| 内容 | L1 | L2 | L3 |
| --- | --- | --- | --- |
| 条目、成员、Token 数值、`since` | 有 | 有 | 有 |
| 成员说明译文 | 已提供且未过期的 | 已提供且未过期的 | 声明的全部语言 |
| `components[].narrative` | — | 有（`examples` 可为空） | 有 |
| `guides`：`setup`、`theming` | — | 有（`theming` 仅在有主题体系时） | 有 |
| `guides`：`migration-<version>` | — | 有则收录 | 含破坏性变更的版本必须有 |
| `rules` | — | 有 | 有 |
| `examples` | — | 指南引用的（如 `setup-program`） | 有 |

各等级的完整要求与校验见[标准版本与合规等级](conformance.md)。

## 结构校验

除[校验与验收](validation.md)的生成期规则外，合并阶段写出知识包前检查以下结构不变量，任一不满足即失败：

- 同一数组内 `id` 唯一；条目 ID 在 `components`、`dataTypes`、`enums` 之间唯一。
- `assembly`、`narrativeOf`、`alternatives[].component`、`references`、`rules`、`examples` 引用的目标都存在于本知识包。
- 本地化文本的键都属于 `product.languages`，成员说明额外允许 `en`。
- 独立 Token 集的 `assembly` 必须存在，集合 ID 与组件的 Token 集 ID 唯一。
- `values` 与 `externalTokenValues[].values` 的取值组合键都存在于 `tokenVariants`。
- `provenance` 中的产品、版本与 `product.id`、各程序集版本一致。
