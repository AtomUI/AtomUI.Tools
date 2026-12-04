# LLMs 导出声明规范

本规范定义 AtomUI 生态产品如何**集中声明**向 AI Agent 导出的结构性信息：哪些类型是面向使用者的组件、各自的
分类与种类、items 属性接受的数据契约、哪些数据类型供使用者构造、哪些公开 API 不对外导出。这些信息无法从代码
可靠推断（见 [知识模型](knowledge-model.md) K9、K20、K27），必须由维护者声明。

其余结构性知识（属性、事件、默认值、伪类、Semantic Part、Token 等）一律从代码自动抽取，不在此声明，见
[代码侧约定](code-conventions.md)。

## 原则

1. **零侵入**：控件、数据类型等业务源码中不出现任何导出声明。
2. **集中**：每个程序集的全部导出声明集中在**唯一**一个文件 `Properties/LLMsExports.cs` 中，一处即可审阅本程序集
   对 AI 暴露的全部表面。
3. **类型安全**：声明以 `typeof(T)` 与 `nameof(T.Member)` 引用目标；重命名随 IDE 重构同步，删除即编译失败。
4. **仅编译期**：声明特性全部带 `[Conditional("ATOMUI_AGENT_KNOWLEDGE")]`，不进入发布程序集的元数据；产品对
   `AtomUI.Tools.Agent.Annotations` 无运行时依赖。主题角色映射是唯一例外：它必须随发布程序集被下游产品读到，因此使用 BCL 的
   `AssemblyMetadataAttribute`，同样不引入运行时依赖。
5. **显式导出**：只有被声明导出的类型才进入知识清单；未声明的公开类型不会被 AI 看到。

## 文件约定

| 项 | 规定 |
| --- | --- |
| 路径 | `<项目目录>/Properties/LLMsExports.cs`，与 `AssemblyInfo.cs` 并列 |
| 数量 | 每个程序集最多一个；既不导出组件、也不声明主题角色映射的程序集可以没有该文件 |
| 内容 | 只包含 `using` 指令、本规范定义的程序集级特性，以及定义主题体系的程序集所需的 `AtomUIAgent.Theme.*` 角色映射（`AssemblyMetadataAttribute`，见[主题知识契约](theme-contract.md)）；不含任何类型声明 |
| 命名空间引用 | `using AtomUI.Tools.Agent;` |
| 引用方式 | 产品项目以 `PrivateAssets="all"` 引用 `AtomUI.Tools.Agent.Annotations` |

文件内部按三节组织，节之间空一行，节首用注释标出：

```csharp
// 组件
[assembly: LLMsExport(...)]

// 数据类型
[assembly: LLMsExportDataTypes(...)]

// 排除
[assembly: LLMsExclude(...)]
```

组件节内按分类枚举顺序、分组、类型名排序；数据类型与排除节按类型名排序。排序只为便于审阅，
生成器的输出顺序不依赖声明顺序。

## 声明特性

全部位于命名空间 `AtomUI.Tools.Agent`，`[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]`，
`[Conditional("ATOMUI_AGENT_KNOWLEDGE")]`。

各特性中的 `typeof` 目标（含 `ItemData`）若为闭合泛型（如 `typeof(Gen<int>)`），按其开放定义 `Gen<>` 处理。

### `LLMsExport`：导出组件

```csharp
public sealed class LLMsExportAttribute : Attribute
{
    public LLMsExportAttribute(Type type, LLMsCategory category);

    public Type Type { get; }
    public LLMsCategory Category { get; }
    public string? Group { get; set; }
    public LLMsExportKind Kind { get; set; } = LLMsExportKind.Control;
    public Type[] ItemData { get; set; } = [];
    public string ItemsProperty { get; set; } = "ItemsSource";
}

public enum LLMsExportKind { Control, Item, Service, Helper }
```

| 参数 | 规定 |
| --- | --- |
| `type` | 本程序集内声明的 `public` 类型（外层类型也必须 `public`） |
| `category` | 生态统一分类，见下节「分类」 |
| `Group` | 可选的产品内分组，kebab-case（`^[a-z0-9]+(-[a-z0-9]+)*$`），见下节「分组」 |
| `Kind` | 组件种类，见下表 |
| `ItemData` | items 属性接受的数据接口或 POCO 类型；`Kind = Control` 且派生自 `ItemsControl` 时至少一个 |
| `ItemsProperty` | 接收 `ItemData` 的属性名，沿基类链解析；缺省 `ItemsSource`。每个 `LLMsExport` 只有一个 `ItemsProperty`，多个数据类型共用同一个 items 属性（都写进 `ItemData`） |

| `LLMsExportKind` | 含义 | 示例 |
| --- | --- | --- |
| `Control` | 可在 AXAML 中直接使用的控件 | Button、Select、DataGrid |
| `Item` | 只作为某个控件的子项使用 | MenuItem、TabItem、CollapseItem |
| `Service` | 以代码调用为主的入口 | WindowMessageManager、Dialog 静态 API |
| `Helper` | 只提供附加属性或静态辅助方法 | ToolTip 附加属性、CompactSpace |

同一类型只能被 `LLMsExport` 声明一次。为 `ItemData` 或 `LLMsExportDataTypes` 传入 `null` 数组时按空数组处理。

## 分类

分类是**生态级封闭集合**，由 `AtomUI.Tools.Agent.Annotations` 中的枚举 `LLMsCategory` 定义。所有产品使用同一套
分类，llms.txt 的分类结构在生态内完全一致，Agent 可以跨产品按分类筛选组件。产品不得自造分类；新增分类必须修改
本规范并随 Annotations 包发布。

```csharp
public enum LLMsCategory
{
    General,
    Layout,
    Navigation,
    DataEntry,
    DataDisplay,
    Feedback,
    Window,
    Visualization,
    Code,
    AI,
    Other
}
```

| 枚举值 | 输出 ID | `cn` | `en` | 判定标准 | 示例 |
| --- | --- | --- | --- | --- | --- |
| `General` | `general` | 通用 | General | 不依附特定业务场景的基础元素 | Button、Icon、Separator |
| `Layout` | `layout` | 布局 | Layout | 决定子元素的排列与空间分配 | Space、Grid、FlexPanel、Splitter、Dock |
| `Navigation` | `navigation` | 导航 | Navigation | 在页面、视图或层级之间切换 | Menu、TabControl、Breadcrumb、Pagination、Steps |
| `DataEntry` | `data-entry` | 数据录入 | Data Entry | 采集用户输入并产生值 | LineEdit、Select、DatePicker、Form、Upload |
| `DataDisplay` | `data-display` | 数据展示 | Data Display | 只读展示结构化数据或内容 | Card、Tag、TreeView、DataGrid、Timeline |
| `Feedback` | `feedback` | 反馈 | Feedback | 告知操作结果、状态或需要用户确认的事项 | Alert、Message、Modal、Drawer、Spin |
| `Window` | `window` | 窗口 | Window | 顶层窗口与窗口装饰 | Window、WindowTitleBar |
| `Visualization` | `visualization` | 数据可视化 | Visualization | 把数据映射为图形 | 各类 Chart、Tiny 图 |
| `Code` | `code` | 代码 | Code | 源代码的编辑、查看与对比 | LuminEditor、SyntaxViewer |
| `AI` | `ai` | AI 交互 | AI | 与 AI 对话、提示与生成内容展示 | AI 对话组件 |
| `Other` | `other` | 其他 | Other | 以上均不适用；应尽量少用 | Popup、BorderBeam |

- **顺序**即上表顺序，llms.txt 与知识清单按此顺序组织分类。
- **标题**由标准内置（本表 `cn`、`en` 列），产品不再配置分类标题与排序。
- **判定原则**：按组件的**主要用途**归类，不按实现方式。可编辑的 DataGrid 主要用途是展示，归 `DataDisplay`；
  弹出面板的 ColorPicker 产生值，归 `DataEntry`；下拉菜单 DropdownButton 用于切换视图或触发导航，归 `Navigation`。
- `Kind = Item` 的组件与其所属控件使用同一分类。

### AtomUI 分类对照

以下为 AtomUI 桌面控件的分类先例，其他产品遇到同类组件时按此归类：

| 分类 | 控件 |
| --- | --- |
| `General` | Button、FloatButton、Icon、Separator、SplitButton |
| `Layout` | FlexPanel、Grid、Masonry、Space、Splitter |
| `Navigation` | Breadcrumb、ButtonSpinner、DropdownButton、Menu、NavMenu、Pagination、Steps、TabControl、TabStrip |
| `DataEntry` | AutoComplete、Cascader、CheckBox、ColorPicker、ComboBox、DatePicker、DateViewer、Form、LineEdit、Mentions、NumericUpDown、OtpLineEdit、RadioButton、Rate、SearchEdit、Select、Slider、TimePicker、ToggleSwitch、Transfer、TreeSelect、Upload |
| `DataDisplay` | Avatar、Badge、Calendar、Card、Carousel、Collapse、DataGrid、Descriptions、Empty、Expander、GroupBox、ImagePreviewer、InfoFlyout、ListBox、ListView、QRCode、Segmented、Statistic、Tag、Timeline、ToolTip、Tour、TreeView |
| `Feedback` | Alert、Drawer、Message、Modal、Notification、PopupConfirm、ProgressBar、Result、Skeleton、Spin、Watermark |
| `Window` | Window、WindowTitleBar |
| `Other` | BorderBeam、Popup |

与 AtomUI 现有文档目录相比，唯一调整是 ComboBox：它采集用户选择并产生值，由「导航」改归 `DataEntry`。

## 分组

`Group` 是可选的**产品内**二级分组，用于组件数量多的产品在一个分类下再细分，例如 AtomUI.Charts 在
`Visualization` 下按 `statistical`、`flow`、`hierarchy`、`relation`、`tiny` 分组。

- 分组 ID 由产品自定义，kebab-case；同一产品内同一分组 ID 只能出现在一个分类下。
- 分组标题在产品叙述配置 `docs/agent/agent.config.json` 的 `groups` 中按语言提供，见
  [叙述文档契约](narrative-contract.md)；缺失标题时生成失败。
- 未设置 `Group` 的组件排在该分类内所有分组之前。
- `Group` 为空串或空白时报告 `ATOMUIAGENT004`，并按未设置处理（不写出 `group`）。

### `LLMsExportDataTypes`：导出数据类型

```csharp
public sealed class LLMsExportDataTypesAttribute : Attribute
{
    public LLMsExportDataTypesAttribute(params Type[] types);
    public Type[] Types { get; }
}
```

声明使用者需要构造或实现的数据类型（类、record、接口），如 `DialogOptions`、`Message`。

以下类型**自动导出**为数据类型，无需在此重复声明：

- 任一 `LLMsExport` 的 `ItemData` 中列出的、本程序集内声明的 `public` 类型（其他程序集的类型不导出为数据类型，只出现在组件的 `itemData[]` 中）；
- 本程序集内实现上述接口（或派生自上述类）的 `public` 非抽象类与 record。

被导出为组件的类型永远不是数据类型：既不会被自动导出，也不会通过 `LLMsExportDataTypes` 导出，且不产生诊断。

### `LLMsExclude`：排除

```csharp
public sealed class LLMsExcludeAttribute : Attribute
{
    public LLMsExcludeAttribute(Type type);
    public LLMsExcludeAttribute(Type type, string member);

    public Type Type { get; }
    public string? Member { get; }
}
```

| 形式 | 作用 |
| --- | --- |
| `LLMsExclude(typeof(T))` | 确认 `public` 类型 `T` 有意不导出（用于满足 `ATOMUIAGENT008`）；也可排除自动导出的数据类型 |
| `LLMsExclude(typeof(T), nameof(T.Member))` | 从 `T` 的导出成员中排除一个 `public` 成员（属性、Avalonia 属性字段、事件、方法、枚举成员）；排除的成员名在 `T` 的基类链上被占用，基类同名成员同样不导出 |

成员排除按**逻辑名**匹配：`member` 同时排除 `T` 基类链上具有该逻辑名的所有成员种类：

- 属性：CLR 属性名；Avalonia 属性：字段名、去掉 `Property` 后缀的名称、注册名；
- 事件：事件名；路由事件：字段名、去掉 `Event` 后缀的名称、注册名；
- 方法：方法名（所有重载）；枚举成员：成员名。

排除声明在基类型上时，同样作用于其派生组件。排除只在声明它的程序集内生效：引用程序集中的 `LLMsExclude` 不作用于
本程序集，派生自引用程序集类型的组件须在本程序集对自身（`typeof(派生类型)`）重新声明排除；`LLMsExclude` 的目标为其他
程序集的类型时报告 `ATOMUIAGENT010` 且该声明被忽略。

不需要为 `internal`、`private` 成员写排除：它们从不导出。

## 约定排除（无需声明）

命名空间以 `.Primitives` 或 `.Internal` 结尾（或包含 `.Primitives.`、`.Internal.`）的类型视为基础设施，
`ATOMUIAGENT008` 不要求为其声明 `LLMsExclude`。它们仍可被 `LLMsExport` 显式导出。

## 规则与诊断

以下规则由 `AtomUI.Tools.Agent.SourceGeneration` 中的 Analyzer 在 `AtomUIAgentKnowledge=true` 时检查：

| ID | 规则 |
| --- | --- |
| `ATOMUIAGENT004` | `LLMsExport` 的 `Group` 不是 kebab-case，或同一分组 ID 出现在多个分类下 |
| `ATOMUIAGENT005` | `Kind = Control` 且派生自 `ItemsControl` 的导出组件未声明 `ItemData` |
| `ATOMUIAGENT008` | `public`、非抽象、派生自 `Avalonia.Controls.Control` 的类，既未被 `LLMsExport` 导出，也未被 `LLMsExclude` 排除，且不在约定排除的命名空间中 |
| `ATOMUIAGENT009` | 本规范的特性出现在 `Properties/LLMsExports.cs` 以外的文件中 |
| `ATOMUIAGENT010` | 导出、数据类型或排除的目标类型不在本程序集内，或不是 `public` |
| `ATOMUIAGENT011` | 同一类型被多次 `LLMsExport`，或同时被导出与整体排除；多次导出时生成器只输出一项，按以下全序选取，与声明顺序无关：`LLMsCategory` 枚举值最小；其次 `Group` 序数最小（未设置者优先）；其次 `Kind` 枚举值最小；其次 `ItemsProperty`（按声明值）序数最小（未设置者优先）；其次 `ItemData` 类型 ID 按声明顺序连接后序数最小；最后源位置（文件路径序数、再文本位置）最前。其余各项均报告本诊断 |
| `ATOMUIAGENT012` | `ItemsProperty`（显式设置或声明了 `ItemData` 时检查）在组件及基类链上不是 `public` 实例属性，也没有对应的 `public static` `<名称>Property` 字段；或 `LLMsExclude` 的成员名在目标类型及其基类链上不存在或不是 `public` |

产品 CI 应把 `ATOMUIAGENT009`–`ATOMUIAGENT012` 设为错误（它们只可能是声明写错）。

## 与知识清单的对应

| 声明 | 知识清单 |
| --- | --- |
| `LLMsExport(typeof(T), category, Kind, Group)` | `components[]` 中一项：`id`、`kind`（小写）、`category`（分类输出 ID）、`group`（设置时） |
| `ItemData` + `ItemsProperty` | 该组件的 `itemData[]`：`itemsProperty`、`dataType`、`implementations` |
| `LLMsExportDataTypes` 与自动导出的数据类型 | `dataTypes[]` |
| `LLMsExclude(typeof(T), member)` | 对应成员不出现在 `T` 及其派生组件中 |
| 未导出的类型 | 不出现在知识清单中（K27） |

## 示例

```csharp
// src/AtomUI.Desktop.Controls/Properties/LLMsExports.cs
using AtomUI.Tools.Agent;

// 组件
[assembly: LLMsExport(typeof(Button), LLMsCategory.General)]
[assembly: LLMsExport(typeof(FloatButton), LLMsCategory.General)]
[assembly: LLMsExport(typeof(Space), LLMsCategory.Layout)]
[assembly: LLMsExport(typeof(TabControl), LLMsCategory.Navigation, ItemData = new[] { typeof(ITabItemData) })]
[assembly: LLMsExport(typeof(TabItem), LLMsCategory.Navigation, Kind = LLMsExportKind.Item)]
[assembly: LLMsExport(typeof(Select), LLMsCategory.DataEntry, ItemData = new[] { typeof(ISelectOption) }, ItemsProperty = nameof(Select.OptionsSource))]
[assembly: LLMsExport(typeof(WindowMessageManager), LLMsCategory.Feedback, Kind = LLMsExportKind.Service)]

// 数据类型
[assembly: LLMsExportDataTypes(typeof(DialogOptions), typeof(Message), typeof(Notification))]

// 排除
[assembly: LLMsExclude(typeof(Button), nameof(Button.IsUsedInCompactSpace))]
[assembly: LLMsExclude(typeof(SearchEditDecoratedBox))]
```

## 版本化

本规范属于 AtomUI Agent 文档标准 v1。特性的增删或语义变化随 `AtomUI.Tools.Agent.Annotations` 包版本发布，
不兼容变化必须在 [标准入口](overview.md) 的「版本化」中登记。
