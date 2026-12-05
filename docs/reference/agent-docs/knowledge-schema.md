# 知识清单 schema

知识清单是工具从产品源码抽取的硬事实，每个程序集一份：`<AssemblyName>.knowledge.json`。它是合并阶段的输入，
程序读取它而不解析源码或 Markdown；AtomUI.Cli、MCP 等程序消费方读取由它合并而成的产品知识包（见
[Agent 文档工具链架构](../../tools/architecture.md)）。

## 通用规则

- UTF-8 无 BOM、LF、两空格缩进、以换行结尾；属性顺序与本文示例一致；值未知时省略属性，不写 `null`。
- 数组一律展开为多行（每个元素独占一行），空数组写为 `[]`。
- 确定性：不含生成时间、绝对路径或机器相关信息；同一源码与参数产出逐字节相同的结果。
- 标识符采用 .NET 文档注释 ID：类型 `T:AtomUI.Desktop.Controls.Button`、属性 `P:…Button.ButtonType`、
  事件 `E:…`、方法 `M:…`、字段（枚举成员）`F:…`。译文资源、叙述引用与 CLI 查询都用此 ID。
- 类型引用写完全限定名；泛型用 `List<T>` 形式；可空写 `?` 后缀。
- 来自 Avalonia 等外部程序集的声明者写为 `<类型ID>@<程序集版本>`。
- 说明字段 `summary` 为英文原文；其他语言由合并阶段从译文资源合并，不进入知识清单。

## 顶层

```json
{
  "schemaVersion": 1,
  "standard": 1,
  "assembly": { "name": "AtomUI.Desktop.Controls", "packageId": "AtomUI.Desktop.Controls", "version": "6.2.10" },
  "extractor": { "name": "AtomUI.Tools.Agent.Extraction", "version": "1.0.0" },
  "dependencies": [ { "packageId": "AtomUI.Controls", "version": "6.2.10" } ],
  "xmlns": [
    { "uri": "https://atomui.net", "prefix": "atom", "clrNamespaces": ["AtomUI.Desktop.Controls"] }
  ],
  "components": [],
  "dataTypes": [],
  "enums": [],
  "globalTokens": []
}
```

- `standard`：抽取器实现的[标准版本](conformance.md)；`extractor`：抽取算法程序集的名称与版本。二者与 `assembly.version` 一起记录这份清单的来源。
- `xmlns` 取自产品的完整语义编译。产品生成代码声明的公开 AXAML 映射也写入同一 URI 的 `clrNamespaces`。例如 AtomUI 为公开的 Semantic Part Style 声明 `https://atomui.net` 到 `AtomUI.Theme.Styling` 的映射，样式入口通过对应部件的 `styleType` 表达。
- `globalTokens` 描述程序集声明的全局 Token。
- `standaloneControlTokens` 是可选数组，保留未关联到本程序集组件的组件 Token 集，按文档注释 ID 排序。它与组件内的 `controlTokens` 共用静态结构，独立条目省略 `identity`，无法确认引用枚举时省略 `kindType`。空数组省略。
- 知识清单只含源码可确定的事实。Token 数值由构建后的 Token 计算写入 `token-values.json`（格式见[主题知识契约](theme-contract.md)），`since` 由合并阶段比对历史版本得出，二者都不写回知识清单。

## 组件

```json
{
  "id": "T:AtomUI.Desktop.Controls.Button",
  "name": "Button",
  "kind": "control",
  "category": "general",
  "group": "statistical",
  "namespace": "AtomUI.Desktop.Controls",
  "summary": "A button triggers an immediate operation.",
  "baseTypes": ["T:Avalonia.Controls.Button@12.1.4", "T:Avalonia.Controls.ContentControl@12.1.4"],
  "nameConflicts": ["T:Avalonia.Controls.Button"],
  "contentProperty": "P:Avalonia.Controls.ContentControl.Content",
  "properties": [],
  "events": [],
  "methods": [],
  "itemData": [],
  "pseudoClasses": [],
  "semanticParts": [],
  "templateParts": [],
  "abstractTemplate": {},
  "controlTokens": {},
  "obsolete": {}
}
```

| 字段 | 说明 |
| --- | --- |
| `kind` | `control`、`item`、`service`、`helper`（见 [LLMs 导出声明规范](llms-exports.md)） |
| `category` | 生态统一分类的输出 ID：`general`、`layout`、`navigation`、`data-entry`、`data-display`、`feedback`、`window`、`visualization`、`code`、`ai`、`other`（见 [LLMs 导出声明规范 · 分类](llms-exports.md)） |
| `group` | 可选；产品内分组 ID（kebab-case），未设置时省略 |
| `nameConflicts` | 与本组件同名的 Avalonia 类型，提示 Agent 必须用命名空间或前缀区分 |
| `obsolete` | 组件整体弃用时出现：`{ "message": "...", "replacement": "T:..." }` |

### properties[]

```json
{
  "id": "P:AtomUI.Desktop.Controls.Button.IconPlacement",
  "name": "IconPlacement",
  "kind": "styled",
  "type": "AtomUI.Desktop.Controls.ButtonIconPlacement",
  "declaredBy": "T:AtomUI.Desktop.Controls.Button",
  "access": "read-write",
  "bindingMode": "OneWay",
  "inherits": false,
  "defaults": [
    { "source": "register", "value": "ButtonIconPlacement.Start" }
  ],
  "templateOf": null,
  "dependsOn": [],
  "summary": "Where the icon is placed relative to the content.",
  "since": "6.0.0",
  "obsolete": {}
}
```

| 字段 | 取值 |
| --- | --- |
| `kind` | `styled`、`direct`、`attached`、`clr` |
| `access` | `read-write`、`read-only`、`init-only` |
| `defaults[]` | 按 `register` → `override` → `theme` 顺序；`theme` 项带 `condition`（选择器，如 `[SizeType=Large]`）与 `tokenRef`（如 `SharedToken.IconSizeLG`）；无任何默认值时为空数组，表示类型默认值 |
| `attachedTargetType` | 可选，用注册调用中可证的附加属性目标类型，供产品 API 页的「适用于」列使用 |
| `templateOf` | 本属性是另一属性的模板时，写被模板化属性的 ID |
| `since` | 引入版本。抽取器不产出；合并阶段按 [Agent 文档库布局](../llms/repository-layout.md)的版本比对规则写入产品知识包。源码显式声明的版本（如 Semantic Part 的 `Since`）由抽取器直接写入 |

### events[]

```json
{
  "id": "E:Avalonia.Controls.Button.Click",
  "name": "Click",
  "kind": "routed",
  "argsType": "Avalonia.Interactivity.RoutedEventArgs",
  "cancelable": false,
  "declaredBy": "T:Avalonia.Controls.Button@12.1.4",
  "summary": "Raised when the user clicks the button."
}
```

`kind` 取 `routed`、`clr`。

### methods[]

`{ "id", "name", "static": bool, "signature": "Task<bool> ValidateAsync()", "declaredBy", "summary" }`。
泛型约束写入 `signature`（如 `where TView : Control, new()`）。

### itemData[]

`{ "itemsProperty": "P:…ItemsSource", "dataType": "T:AtomUI.Desktop.Controls.ITabItemData", "implementations": ["T:…TabItemData"] }`，
来自 `LLMsExport` 的 `ItemData` 与 `ItemsProperty`；`implementations` 为同程序集内实现该接口（或派生自该类）的已导出数据类型。

### pseudoClasses[]

`{ "name": ":loading", "summary": "..." }`；`summary` 取伪类常量的 `<summary>`。

### semanticParts[]

```json
{
  "name": "icon",
  "selectorClass": "semantic-icon",
  "styleType": "T:AtomUI.Theme.Styling.ButtonIconStyle",
  "contractType": "T:Avalonia.Controls.Control@12.1.4",
  "cardinality": "multiple",
  "customization": "selector",
  "crossVisualRoot": false,
  "runtimeCreated": false,
  "since": "6.2.0"
}
```

字段由[主题知识契约](theme-contract.md)的 Semantic Part 角色映射而来；`styleType` 为该部件的定制入口类型，是使用者定制该部件的唯一入口。

### templateParts[]

`{ "name": "PART_ContentPresenter", "type": "T:…", "stability": "internal-observable" }`。仅用于理解结构，
生成页面中明确标注不得作为定制依据。

### abstractTemplate

K28 抽象模板结构，来自组件 ControlTheme 的 `Template`（识别规则见[主题知识契约](theme-contract.md)）：

```json
{
  "theme": "ButtonTheme",
  "root": {
    "type": "T:Avalonia.Controls.Border@12.1.4",
    "children": [
      { "type": "T:Avalonia.Controls.Presenters.ContentPresenter@12.1.4", "name": "PART_ContentPresenter", "stability": "internal-observable" }
    ]
  }
}
```

- `theme` 为 ControlTheme 的资源键；组件有多个 ControlTheme 时只取目标类型恰为该组件的默认主题。
- 节点：`type` 为元素类型，`name` 为 `Name`（有则写），`stability` 只在有名称的节点上出现，值固定为 `internal-observable`，
  `children` 按模板中的出现顺序。深度与节点数超过工具文档规定的上限时截断，被截断的节点写 `"truncated": true`。
- 仅用于理解结构，生成页面中明确标注不得作为定制依据（K27）。

### controlTokens

```json
{
  "id": "T:AtomUI.Desktop.Controls.ButtonToken",
  "identity": "Button",
  "kindType": "T:AtomUI.Desktop.Controls.ButtonTokenKey",
  "tokens": [
    {
      "name": "ContentPadding",
      "type": "Avalonia.Thickness",
      "summary": "Padding of the button content."
    }
  ]
}
```

`id` 为 Token 集的文档注释 ID，`identity` 为关联组件名，`kindType` 为引用枚举，识别规则见[主题知识契约](theme-contract.md)。
不抽取 Token 的计算表达式；数值由合并阶段从 `token-values.json` 按 `id` 取出，并入产品知识包。

## dataTypes[] 与 enums[]

- `dataTypes[]`：`{ "id", "name", "kind": "class|record|interface", "namespace", "summary", "properties": [], "implements": [] }`，
  `properties` 结构同组件属性（`kind` 为 `clr`）；`implements` 只列出该类型实现的、同为本程序集导出数据类型的接口 ID
  （数据类型都是本程序集内的类型），其他程序集的契约接口只经组件的 `itemData[]` 出现。
- `enums[]`：`{ "id", "name", "namespace", "flags": bool, "summary", "members": [ { "id", "name", "value", "summary" } ] }`。

## globalTokens[]

`{ "name": "ColorPrimary", "layer": "seed|map|alias", "type", "summary" }`；数值规则同组件 Token。

## extensions 与 extensionDescriptors

产品抽取插件写入产品专属概念的唯一位置；内置抽取器从不写入。哪些概念可以用扩展、哪些必须进入知识模型，见
[Agent 文档工具链架构 · 扩展点](../../tools/architecture.md)。

顶层的扩展描述：

```json
"extensionDescriptors": [
  {
    "namespace": "atomui.charts",
    "scope": "component",
    "titles": { "cn": "图表扩展", "en": "Chart extensions" },
    "fields": [
      { "name": "seriesKinds", "type": "string[]", "titles": { "cn": "支持的系列类型", "en": "Supported series kinds" } },
      { "name": "defaultSeries", "type": "id", "titles": { "cn": "默认系列", "en": "Default series" } }
    ]
  }
]
```

组件条目中的扩展值：

```json
"extensions": {
  "atomui.charts": { "seriesKinds": ["line", "bar"], "defaultSeries": "T:AtomUI.Charts.LineSeries" }
}
```

- **位置**：`extensionDescriptors` 只在顶层；`extensions` 出现在顶层（`scope` 为 `document`）或 `components[]` 条目中
  （`scope` 为 `component`）。没有内容时两者都省略。
- **命名空间**：小写点分标识，如 `atomui.charts`，由声明它的产品独占；同一命名空间只有一份描述。`atomui.tools.` 前缀保留给标准。
- **字段类型**：只允许 `string`、`number`、`boolean`、`id`（文档注释 ID）及数组形式 `string[]`、`number[]`、`id[]`，不允许嵌套对象。
- **标题**：命名空间与每个字段都必须提供标题，语言覆盖产品在 `agent.config.json` 中声明的全部语言。
- **校验**：描述与值必须写在同一份知识清单中。合并阶段检查扩展值的命名空间有描述、字段已声明、类型匹配，`id` 值能在
  产品知识包中解析；任一不满足即失败。
- **渲染**：每个命名空间渲染为条目页末尾的一个通用章节，规则见[生成页面模板](page-template.md)。
