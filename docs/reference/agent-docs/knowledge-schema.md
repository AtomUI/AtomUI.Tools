# 知识清单 schema

知识清单是编译期从产品源码抽取的硬事实，每个程序集一份：`<AssemblyName>.knowledge.json`。它是生成器、
AtomUI.Cli 与 MCP 的共同输入，程序读取它而不解析源码或 Markdown。

## 通用规则

- UTF-8 无 BOM、LF、两空格缩进、以换行结尾；属性顺序与本文示例一致；值未知时省略属性，不写 `null`。
- 数组一律展开为多行（每个元素独占一行），空数组写为 `[]`。
- 确定性：不含生成时间、绝对路径或机器相关信息；同一源码与参数产出逐字节相同的结果。
- 标识符采用 .NET 文档注释 ID：类型 `T:AtomUI.Desktop.Controls.Button`、属性 `P:…Button.ButtonType`、
  事件 `E:…`、方法 `M:…`、字段（枚举成员）`F:…`。译文资源、叙述引用与 CLI 查询都用此 ID。
- 类型引用写完全限定名；泛型用 `List<T>` 形式；可空写 `?` 后缀。
- 来自 Avalonia 等外部程序集的声明者写为 `<类型ID>@<程序集版本>`。
- 说明字段 `summary` 为英文原文；其他语言由生成器从译文资源合并，不进入知识清单。

## 顶层

```json
{
  "schemaVersion": 1,
  "assembly": { "name": "AtomUI.Desktop.Controls", "packageId": "AtomUI.Desktop.Controls", "version": "6.2.10" },
  "extractor": { "name": "AtomUI.Tools.Agent.SourceGeneration", "version": "1.0.0" },
  "dependencies": [ { "packageId": "AtomUI.Controls", "version": "6.2.10" } ],
  "xmlns": [
    { "uri": "https://atomui.net", "prefix": "atom", "clrNamespaces": ["AtomUI.Desktop.Controls"] }
  ],
  "components": [],
  "dataTypes": [],
  "enums": [],
  "globalTokens": [],
  "tokenAlgorithms": ["default", "dark", "compact"]
}
```

`globalTokens` 只出现在声明全局 Token 的程序集（AtomUI.Core）；`tokenAlgorithms` 列出 Token 值所覆盖的算法。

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
| `templateOf` | 本属性是另一属性的模板时，写被模板化属性的 ID |
| `since` | 引入版本，生成器比对历史知识清单得出；首个收录版本写该版本 |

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
  "customization": "style",
  "crossVisualRoot": false,
  "runtimeCreated": false,
  "since": "6.2.0"
}
```

字段与 AtomUI `[SemanticPart]` 一一对应；`styleType` 为生成的语义部件 Style 类型，是使用者定制该部件的唯一入口。

### templateParts[]

`{ "name": "PART_ContentPresenter", "type": "T:…", "stability": "internal-observable" }`。仅用于理解结构，
生成页面中明确标注不得作为定制依据。

### controlTokens

```json
{
  "identity": "Button",
  "kindType": "T:AtomUI.Desktop.Controls.ButtonTokenKind",
  "tokens": [
    {
      "name": "ContentPadding",
      "type": "Avalonia.Thickness",
      "summary": "Padding of the button content.",
      "expression": "EffectiveGlobalToken.PaddingContentHorizontal",
      "values": { "default": "15,4", "dark": "15,4", "compact": "7,0" }
    }
  ]
}
```

`expression` 为源码中的符号表达式（静态抽取）；`values` 由构建后的 Token 计算步骤写入，键为
`tokenAlgorithms` 中的算法名。未运行计算步骤时 `values` 省略。

## dataTypes[] 与 enums[]

- `dataTypes[]`：`{ "id", "name", "kind": "class|record|interface", "namespace", "summary", "properties": [], "implements": [] }`，
  `properties` 结构同组件属性（`kind` 为 `clr`）；`implements` 只列出该类型实现的、同为本程序集导出数据类型的接口 ID
  （数据类型都是本程序集内的类型），其他程序集的契约接口只经组件的 `itemData[]` 出现。
- `enums[]`：`{ "id", "name", "namespace", "flags": bool, "summary", "members": [ { "id", "name", "value", "summary" } ] }`。

## globalTokens[]

`{ "name": "ColorPrimary", "layer": "seed|map|alias", "type", "summary", "expression", "values": {} }`，
`values` 规则同控件 Token。
