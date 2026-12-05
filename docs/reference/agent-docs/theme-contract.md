# 主题知识契约

AtomUI 生态的产品建立在主题体系之上（Semantic Part、Design Token、ControlTheme）。本文定义工具获取主题知识
（[知识模型](knowledge-model.md)中的 K16 主题来源默认值、K24 Semantic Parts、K25 Token）的契约：定义主题体系的产品
如何声明主题角色、这些角色必须满足的形状、Token 数值如何提供。

工具不内置任何生态项目的类型名、命名空间或标记扩展名，只认本契约。定义主题体系的产品改动自己的类型时，
只需同步更新映射声明，不需要工具发布新版本。

## 适用范围

- **定义方**：定义主题体系的程序集（提供 Semantic Part 特性、Token 基类与 Token 引用标记扩展的程序集）声明角色映射。
- **使用方**：使用该主题体系的程序集不重复声明，抽取器从被引用程序集的元数据中读取映射。
- **没有主题体系的产品**：无需任何声明；K16 只含注册值与覆盖值，K24、K25 为空。
- **平台类型**：Avalonia 的 `ControlTheme`、`Setter`、`Style`、`ControlTemplate` 属于平台，抽取器直接识别，不需要映射。

## 角色映射声明

映射用 BCL 的 `System.Reflection.AssemblyMetadataAttribute` 声明在定义方程序集中。键以 `AtomUIAgent.Theme.` 开头，
值为类型的完全限定元数据名（开放泛型写作 ``Ns.Name`1``）。按约定写在定义方程序集的 `Properties/LLMsExports.cs`。

```csharp
// 定义方程序集的 Properties/LLMsExports.cs（以 AtomUI.Core 为例）
using System.Reflection;

[assembly: AssemblyMetadata("AtomUIAgent.Theme.ContractVersion", "1")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.SemanticPartAttribute", "AtomUI.Theme.SemanticPartAttribute")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.ControlTokenAttribute", "AtomUI.Theme.DesignTokens.ControlDesignTokenAttribute")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.GlobalTokenAttribute", "AtomUI.Theme.DesignTokens.GlobalDesignTokenAttribute")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.TokenLayerAttribute", "AtomUI.Theme.DesignTokens.DesignTokenKindAttribute")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.TokenRootType", "AtomUI.Theme.DesignTokens.AbstractDesignToken")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.TokenResourceExtension", "AtomUI.Theme.TokenResourceExtension`1")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.GlobalTokenKindType", "AtomUI.Theme.SharedTokenKind")]
[assembly: AssemblyMetadata("AtomUIAgent.Theme.TokenSnapshotProvider", "AtomUI.Theme.DesignTokens.TokenSnapshotExporter::Export")]
```

示例中的类型名只用于说明，以定义方源码为准。

不用 `AtomUI.Tools.Agent.Annotations` 的特性，是因为 Annotations 特性只在编译期存在（`[Conditional]` 加 `PrivateAssets`），
不进入发布程序集，下游产品通过 NuGet 引用时读不到。`AssemblyMetadataAttribute` 是 BCL 类型，始终保留在元数据中，
也不给产品增加运行时依赖。

| 键（省略前缀 `AtomUIAgent.Theme.`） | 角色 | 何时必填 |
| --- | --- | --- |
| `ContractVersion` | 本契约版本，当前 `1` | 声明任何其他键时 |
| `SemanticPartAttribute` | Semantic Part 特性 | 提供 K24 时 |
| `ControlTokenAttribute` | 标记组件 Token 集的类特性 | 提供 K25 时 |
| `GlobalTokenAttribute` | 标记全局 Token 集的类特性 | 提供 K25 时 |
| `TokenLayerAttribute` | 标记全局 Token 层级的属性特性 | 提供 K25 时 |
| `TokenRootType` | Token 集的根基类；收集 Token 时沿基类链止于此类型（不含） | 提供 K25 时 |
| `TokenResourceExtension` | Token 引用标记扩展的开放泛型基类 | 提供 K16 主题来源或 Token 引用入口时 |
| `GlobalTokenKindType` | 全局 Token 的引用枚举 | 提供 K16 主题来源或 Token 引用入口时 |
| `TokenSnapshotProvider` | Token 快照入口，`<类型完全限定名>::<公开静态方法名>` | 提供 Token 数值时 |

## 角色形状

### Semantic Part 特性

- 用于类，允许多次，标在组件类型上。
- 部件名取构造函数第一个 `string` 参数，或 `Name` 属性。
- 抽取器读取下列同名属性（存在即读取，类型必须匹配），其他属性忽略：

| 属性 | 类型 | 写入 `semanticParts[]` |
| --- | --- | --- |
| `ContractType` | `Type` | `contractType` |
| `Cardinality` | 枚举，成员名为 `Single`、`Optional`、`Multiple` | `cardinality`：`single`、`optional`、`multiple` |
| `Customization` | 枚举，成员名为 `Root`、`Selector`、`SelectorAndTheme` | `customization`：`root`、`selector`、`selector-and-theme` |
| `SelectorClass` | `string` | `selectorClass` |
| `CrossVisualRoot` | `bool` | `crossVisualRoot` |
| `RuntimeCreated` | `bool` | `runtimeCreated` |
| `Since` | `string`（SemVer） | `since` |

- **定制入口类型**：与组件同程序集、名为 `<组件名><部件名 PascalCase>Style`、派生自 Avalonia `Style` 的公开类型。
  不存在时 `styleType` 省略。

### Token 集

- **组件 Token 集**：标有 `ControlTokenAttribute` 的类。Token 是该类及其基类链（止于 `TokenRootType`，不含）上的
  公开实例属性，抽取名称、类型与 `<summary>`。
- **关联组件**：组件 Token 集的类型名为 `<组件名>Token`，与组件同程序集。找不到同名组件时，该 Token 集作为独立条目写入知识清单的
  `standaloneControlTokens`，并由规范检查告警。
- **全局 Token 集**：标有 `GlobalTokenAttribute` 的类。只有带 `TokenLayerAttribute` 的属性才是全局 Token；层级取该特性的
  第一个构造参数，它是枚举，成员名必须为 `Seed`、`Map`、`Alias`，写入 `layer`：`seed`、`map`、`alias`。
- **不抽取计算表达式**：Token 的取值规则属于各设计语言的内部实现，本契约只要求名称、类型、说明与层级；数值由
  Token 快照入口提供。

### Token 引用入口

- `TokenResourceExtension` 的每个封闭派生类型是一个 Token 引用标记扩展，它的泛型实参是**引用枚举**：枚举成员名就是可以
  经该标记扩展引用的 Token 名。一个引用枚举可以同时包含全局 Token 与某个组件 Token 集的 Token。
- 组件 Token 集 `<X>Token` 的引用标记扩展是同程序集中名为 `<X>TokenResourceExtension` 的封闭派生类型；它的引用枚举写入
  知识清单的 `kindType`，并且必须包含该 Token 集的全部 Token 名。引用枚举的类型名不做约定。
- 泛型实参为 `GlobalTokenKindType` 的标记扩展引用全局 Token。
- 主题 AXAML 中经 xmlns 解析到这些派生类型的标记扩展即为 Token 引用；`tokenRef` 写作 `<引用枚举短名>.<成员名>`。
- 这些标记扩展与引用枚举可以由产品自己的 Source Generator 生成；工具加载的是包含生成代码的完整项目，因此同样可见。

### 主题来源默认值与模板结构

- 输入是 `agent.config.json` 中该产品 `themeFiles` 声明的主题 AXAML，由工具直接读取。
- 识别目标类型为导出组件的 Avalonia `ControlTheme`：
  - 直接 `Setter` 记为 `theme` 默认值；
  - `^[Property=Value]` 形式的嵌套样式记为带 `condition` 的默认值；
  - 值是 Token 引用时记 `tokenRef`；
  - 其他嵌套选择器只标注「主题设置」，不给值。
- `ControlTheme` 的 `Template` 按元素类型与 `Name` 输出 K28 抽象模板结构（知识清单 `abstractTemplate`）；有名称的节点
  标注 `internal-observable`。树的深度与节点上限由工具文档定义。

## Token 快照入口

```csharp
public static string Export(IReadOnlyList<System.Reflection.Assembly> assemblies);
```

- `assemblies` 是产品构建输出中的全部程序集，由工具加载后传入；入口自行决定计算哪些取值组合。
- 入口必须是确定性的纯计算，不访问网络，不依赖机器环境。
- 返回 UTF-8 JSON 文本：

```json
{
  "contractVersion": 1,
  "variants": [
    { "id": "antdesign-light", "dimensions": { "language": "AntDesign", "appearance": "Light", "density": "Default" }, "featured": true },
    { "id": "antdesign-dark", "dimensions": { "language": "AntDesign", "appearance": "Dark", "density": "Default" }, "featured": true },
    { "id": "antdesign-light-compact", "dimensions": { "language": "AntDesign", "appearance": "Light", "density": "Compact" }, "featured": false }
  ],
  "globalTokens": {
    "ColorPrimary": { "antdesign-light": "#FF1677FF", "antdesign-dark": "#FF1668DC", "antdesign-light-compact": "#FF1677FF" }
  },
  "controlTokens": {
    "T:AtomUI.Desktop.Controls.ButtonToken": {
      "ContentPadding": { "antdesign-light": "15,4", "antdesign-dark": "15,4", "antdesign-light-compact": "7,0" }
    }
  }
}
```

- `variants` 的顺序即展示顺序，第一个是默认取值组合。`id` 在本次输出内唯一，符合 kebab-case。
- `dimensions` 的键与值由入口定义（如设计语言、明暗、密度、形态）。工具不解释它们，只用于展示与查询，因此新增
  设计语言或新轴不需要修改工具。
- `featured` 为 `true` 的组合出现在组件页 Token 表的列中，建议不超过 4 个；全部组合都进入产品知识包。
- 值使用不变文化字符串；无法表示的值省略。
- Token 集的键为其文档注释 ID，可以是被引用程序集中声明的 Token 集。例如设计语言类产品为依赖产品的组件 Token
  提供取值时，这些取值随设计语言产品发布。
- 工具（`tokens` 子命令）在独立进程中加载产品的常规构建输出并调用入口。校验后将每份快照写到
  `<work-dir>/tokens/<Product>/token-values.json`。`<Product>` 是提供取值的产品 ID。合并时只有单产品仓库在缺少产品路径时
  会读取 `<work-dir>/token-values.json`。多产品仓库筛选单个产品时仍使用该产品路径。
- 各产品独立解释快照的全局 Token 名称和取值组合。为依赖产品声明的集合提供的取值写入本产品知识包的
  `externalTokenValues`，并记录解析到的依赖产品和知识版本。

## 版本

- 本契约有独立版本：映射键 `ContractVersion` 与快照字段 `contractVersion`，当前均为 `1`。它与标准版本的对应关系见
  [标准版本与合规等级](conformance.md)。
- 不兼容变化递增契约版本，并在本文登记。工具拒绝消费不受支持的角色映射，发出 `ATOMUIAGENT013`，命令是否失败由 `ruleSeverity` 决定。

## 校验

由 `atomui-agent-docs extract` 在抽取时校验，不进入产品的编译。诊断前缀与默认严重性沿用[代码侧约定](code-conventions.md)。

| ID | 规则 | 报告位置 |
| --- | --- | --- |
| `ATOMUIAGENT013` | 存在 `AtomUIAgent.Theme.*` 映射，但缺少 `ContractVersion`、版本不受支持，或映射值无法解析为类型或方法 | 声明映射的程序集 |
| `ATOMUIAGENT014` | 映射到角色的类型形状不符合本文要求（特性用途、构造参数、同名属性类型、层级枚举成员名等） | 声明映射的程序集 |
| `ATOMUIAGENT015` | 组件 Token 集在本程序集内找不到同名组件 | 声明 Token 集的程序集 |
| `ATOMUIAGENT016` | 组件 Token 集缺少名为 `<X>TokenResourceExtension` 的引用标记扩展，或其引用枚举不包含该 Token 集的全部 Token 名 | 声明 Token 集的程序集 |

`ATOMUIAGENT013`、`ATOMUIAGENT014` 只可能是映射写错，定义方应在 `ruleSeverity` 中设为错误。

`tokens` 子命令校验快照结构：`contractVersion` 受支持、`variants` 非空且 `id` 唯一、取值键只引用已声明的 `variants`。
