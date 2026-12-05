# 生成页面模板

渲染器按[产品知识包](bundle-schema.md)生成 Agent 阅读的页面。本文拥有各类页面的章节契约；页面在 Agent 文档库中的位置见
[Agent 文档库布局](../llms/repository-layout.md)。

| 页面 | 生成条件 | 位置 |
| --- | --- | --- |
| 组件页、语义页 | 每个 `kind` 为 `control` 的组件；`item` 并入所属控件 | `controls/<component>/` |
| 服务页 | 每个 `kind` 为 `service` 的组件 | `services/<service>/` |
| 产品 API 页 | 存在 `kind` 为 `helper` 的组件 | `api-<lang>.md` |
| Token 页 | 存在全局 Token、未关联组件的 Token 集，或 `externalTokenValues` | `tokens-<lang>.md` |
| 产品指南页 | 知识包中的每个 `guides[]` 与 `rules[]`（规则合为一页） | `guides/` |

下文 `来源` 列中，F 为知识包中的事实（条目、成员、Token），N 为叙述，E 为示例。合规等级为 L1 的产品没有 N 与 E，
对应章节不输出；摘要取类型的英文 `<summary>` 及其译文（见[标准版本与合规等级](conformance.md)）。

## 组件页 `controls/<component>/index-<lang>.md`

章节顺序固定；`来源` 列说明内容出处（F = 知识清单，N = 叙述文档，E = 示例工程）。

| ID | `cn` 标题 | `en` 标题 | 来源 | 内容 |
| --- | --- | --- | --- | --- |
| — | `# <Name>` + `> <summary>` + 生成标记 | 同左 | N | 标题、一句话摘要 |
| `usage` | 何时使用 | When to use | N | 叙述 `## 何时使用` |
| `not-usage` | 何时不用 | When not to use | N | 叙述 `## 何时不用` + `alternatives` 列表 |
| `import` | 引入 | Import | F | 包、C# 命名空间、xmlns 与前缀、同名冲突警示、需要的注册方法（链接 setup 指南） |
| `examples` | 示例 | Examples | E | 每个示例一个 `###`（示例标题）+ 完整代码块 |
| `api` | API | API | F+N | `### 属性`、`### 事件`、`### 方法`、`### 数据契约`、`### 继承成员` |
| `enums` | 枚举 | Enums | F | 成员签名用到的枚举，每个一张成员表 |
| `styling` | 主题与样式 | Theming and Styling | F | `### 伪类`、`### Semantic Parts`、`### 组件 Token`、`### 定制边界` |
| `composition` | 组合方式 | Composition | N | 叙述存在时输出 |
| `pitfalls` | 注意事项 | Pitfalls | N | 叙述 `## 注意事项` + 适用于本组件的产品规则 ID |
| `versions` | 版本 | Versions | F | 新增于、弃用与替代、本组件相关的迁移条目链接 |
| `ext-<namespace>` | 扩展描述的 `titles.cn` | 扩展描述的 `titles.en` | F | 每个扩展命名空间一节，命名空间中的 `.` 换为 `-`；字段渲染为两列表（字段、值），标题取字段 `titles`，`id` 值渲染为指向对应条目的链接；按命名空间序数排序（见[知识清单 schema](knowledge-schema.md) 的 extensions） |

表格规则：

- 属性表列：`属性 | 类型 | 默认值 | 说明 | 版本`。默认值按 `defaults[]` 渲染：`register`/`override` 写值；
  `theme` 写 `主题：<条件> → <Token>`；多个来源换行列出。弃用属性在说明列以 **已弃用，改用 X** 开头。
- 事件表列：`事件 | 参数 | 可取消 | 说明`；方法表列：`签名 | 说明`。
- 继承成员按声明者分组，每组一行：`` 继承自 `Avalonia.Controls.Button`（12.1.4）：`Command`、`CommandParameter`… ``，
  完整签名在语义页之外不展开，避免页面膨胀；Agent 需要时按 ID 查询 CLI/MCP。
- 组件 Token 表列：`Token | 类型 | 说明 | <取值组合…>`。取值组合列为 Token 快照中 `featured` 的组合，按快照顺序排列，
  列标题由组合的 `dimensions` 值以 ` · ` 连接；全部组合的数值只进入产品知识包，供 CLI/MCP 查询（见[主题知识契约](theme-contract.md)）。
- 所有 API 名称以反引号包住，类型写短名，首次出现时在 `引入` 章节给出命名空间。

## 语义页 `controls/<component>/semantic-<lang>.md`

面向主题定制的深入信息：Semantic Parts 完整字段表与用法示例、抽象模板结构（K28，来自知识包的 `abstractTemplate`）、
模板部件（标注 internal-observable，不得作为定制依据）。章节 ID：`semantic-parts`、`abstract-template`、
`template-parts`。

## 产品指南页 `guides/<guide>-<lang>.md`

由知识包的 `guides[]` 与 `rules[]` 生成：`setup`、`theming`、`rules`、`migration-<version>`。规则页每条规则保留
其 ID 作为 `##` 标题，下列等级、规则、反例与正例，供组件页 `pitfalls` 引用。

## 服务页 `services/<service>/index-<lang>.md`

`service` 是以代码调用为主的入口（如消息、通知、对话框服务）。`<service>` 为类型名的 kebab-case。章节顺序固定：

| ID | `cn` 标题 | `en` 标题 | 来源 | 内容 |
| --- | --- | --- | --- | --- |
| — | `# <Name>` + `> <summary>` + 生成标记 | 同左 | N | 标题、一句话摘要 |
| `usage` | 何时使用 | When to use | N | 叙述 `## 何时使用` |
| `not-usage` | 何时不用 | When not to use | N | 叙述 `## 何时不用` + `alternatives` 列表 |
| `import` | 引入 | Import | F | 包、C# 命名空间、获取入口的方式与需要的注册方法（链接 setup 指南） |
| `examples` | 示例 | Examples | E | 每个示例一个 `###` + 完整代码块 |
| `api` | API | API | F+N | `### 静态成员`、`### 方法`、`### 属性`、`### 事件`；表格规则同组件页 |
| `enums` | 枚举 | Enums | F | 成员签名用到的枚举 |
| `composition` | 组合方式 | Composition | N | 叙述存在时输出 |
| `pitfalls` | 注意事项 | Pitfalls | N | 叙述 `## 注意事项` + 适用的产品规则 ID |
| `versions` | 版本 | Versions | F | 新增于、弃用与替代、相关迁移条目链接 |
| `ext-<namespace>` | 同组件页 | 同组件页 | F | 同组件页 |

服务没有语义页，也不输出 `styling` 章节。

## 产品 API 页 `api-<lang>.md`

汇集全部 `helper` 组件（只提供附加属性或静态辅助方法的类型）。文件以 `# <displayName> API`（`en` 同）、
生成标记开头；每个 helper 一个 `##` 章节，按类型名序数排序：

- 章节 ID 为 `helper-<类型名 kebab-case>`，标题为类型名，下接一句话摘要（N）与 `引入` 信息（F）。
- `### 何时使用`（N）、`### 附加属性`（F，列 `属性 | 类型 | 默认值 | 适用于 | 说明 | 版本`；`适用于` 为附加属性的目标类型）、
  `### 静态方法`（F，列 `签名 | 说明`）、`### 示例`（E）、`### 注意事项`（N）；没有内容的小节不输出。

## Token 页 `tokens-<lang>.md`

面向主题定制的产品级 Token 参考。文件以 `# <displayName> Design Tokens`、生成标记开头，章节按下表顺序，没有内容的章节不输出：

| ID | `cn` 标题 | `en` 标题 | 内容 |
| --- | --- | --- | --- |
| `global-tokens` | 全局 Token | Global Tokens | `### Seed`、`### Map`、`### Alias` 三个小节；表列依次为 Token、类型、说明、各取值组合、版本 |
| `token-sets` | 独立 Token 集 | Standalone Token Sets | 未关联到组件的组件 Token 集，每个一个 `###`，表列同组件页 Token 表 |
| `external-token-values` | 为依赖产品提供的取值 | Values for Dependency Products | 每个 Token 集一个 `###`，有明确的可移植 URL 时链接到所在产品版本的页面，否则显示名称和已解析版本；表列依次为 Token、各取值组合 |

取值组合列的选取规则同组件页 Token 表。只导出 Token、几乎不导出组件的产品（如设计语言类产品）主要内容就是本页与
产品指南页；它们的版本索引照常生成，只是没有组件链接。

## 示例：Button 组件页（cn）

以下为按本模板生成的 Button 页面节选，用于说明结构。枚举、属性、伪类与 Semantic Part 取自 AtomUI 源码；
说明文字、版本号、`ButtonContentStyle` 名称与 Token 数值为示意，实际值由知识抽取与 Token 计算步骤产出。

````md
# Button

> 触发一个即时操作。

生成产物：由源文档生成，不要手工编辑。……

## 何时使用

- 标记一个操作命令，响应用户点击后触发相应的业务逻辑。
- 表单底部的提交、重置等动作。

## 何时不用

- 跳转到其他页面：改用 `HyperLinkButton`。
- 两种状态之间切换：改用 `ToggleSwitch`。

## 引入

| 项 | 值 |
| --- | --- |
| NuGet 包 | `AtomUI.Desktop.Controls` |
| C# 命名空间 | `AtomUI.Desktop.Controls` |
| AXAML | `xmlns:atom="https://atomui.net"`，写作 `<atom:Button>` |
| 注册 | `UseDesktopControls()`，见 [安装与注册](../../guides/setup-cn.md) |

> 注意：`Avalonia.Controls.Button` 与本组件同名。AXAML 中必须写 `atom:Button`；C# 中使用完全限定名或别名。

## 示例

### 基本用法

```xml
<atom:Space>
    <atom:Button ButtonType="Primary">Primary</atom:Button>
    <atom:Button>Default</atom:Button>
    <atom:Button ButtonType="Dashed">Dashed</atom:Button>
    <atom:Button ButtonType="Text">Text</atom:Button>
    <atom:Button ButtonType="Link">Link</atom:Button>
</atom:Space>
```

### 加载状态

```xml
<atom:Button ButtonType="Primary" IsLoading="True">Loading</atom:Button>
```

## API

### 属性

| 属性 | 类型 | 默认值 | 说明 | 版本 |
| --- | --- | --- | --- | --- |
| `ButtonType` | `ButtonType` | `Default` | 按钮类型（兼容入口）；新代码优先使用 `Color` + `Variant` | 6.0.0 |
| `Color` | `ButtonColor?` | `null` | 按钮颜色；为空时由 `ButtonType` 推导 | 6.2.0 |
| `Variant` | `ButtonVariant?` | `null` | 按钮形态；为空时由 `ButtonType` 推导 | 6.2.0 |
| `Shape` | `ButtonShape` | `Default` | 按钮形状 | 6.0.0 |
| `SizeType` | `CustomizableSizeType` | `Middle` | 尺寸 | 6.0.0 |
| `IsDanger` | `bool` | `false` | 危险按钮 | 6.0.0 |
| `IsGhost` | `bool` | `false` | 幽灵按钮，背景透明 | 6.0.0 |
| `IsLoading` | `bool` | `false` | 是否显示加载状态；加载中不响应点击 | 6.0.0 |
| `Icon` | `PathIcon?` | `null` | 图标 | 6.0.0 |
| `IconPlacement` | `ButtonIconPlacement` | `Start` | 图标相对内容的位置 | 6.0.0 |
| `IconWidth` | `double` | 主题：`[SizeType=Large]` → `SharedToken.IconSizeLG`<br>主题：`[SizeType=Middle]` → `SharedToken.IconSize` | 图标宽度 | 6.0.0 |
| `IsMotionEnabled` | `bool` | 主题 → `SharedToken.EnableMotion` | 是否启用动效 | 6.0.0 |

### 事件

| 事件 | 参数 | 可取消 | 说明 |
| --- | --- | --- | --- |
| `Click` | `RoutedEventArgs` | 否 | 用户点击时触发（继承自 `Avalonia.Controls.Button`） |

### 继承成员

- 继承自 `Avalonia.Controls.Button`（12.1.4）：`Command`、`CommandParameter`、`ClickMode`、`IsDefault`、`IsCancel`、`Flyout`
- 继承自 `Avalonia.Controls.ContentControl`（12.1.4）：`Content`、`ContentTemplate`

## 枚举

### ButtonType

| 成员 | 说明 |
| --- | --- |
| `Default` | 默认按钮 |
| `Dashed` | 虚线按钮 |
| `Primary` | 主按钮 |
| `Link` | 链接按钮 |
| `Text` | 文本按钮 |

## 主题与样式

### 伪类

`:icononly`、`:loading`、`:danger`、`:default`、`:dashed`、`:primary`、`:link`、`:text`

### Semantic Parts

| Part | 定制入口 | 契约类型 | 数量 | 版本 |
| --- | --- | --- | --- | --- |
| `icon` | `atom:ButtonIconStyle` | `Control` | 多个 | 6.2.0 |
| `content` | `atom:ButtonContentStyle` | `ContentPresenter` | 1 | 6.2.0 |

### 组件 Token

| Token | 类型 | 说明 | AntDesign · Light · Default | AntDesign · Dark · Default |
| --- | --- | --- | --- | --- |
| `ContentPadding` | `Thickness` | 按钮内容内边距 | `15,4` | `15,4` |
| `FontWeight` | `double` | 文字字重 | `400` | `400` |

### 定制边界

- 外观定制使用组件 Token（经 `ButtonTokenResource` 引用）与 Semantic Part Style。
- `PART_*` 等模板节点名属于内部实现，不得作为样式选择器依据。

## 注意事项

- **必须** 在 AXAML 中写 `atom:Button`，见规则 `R-NAMESPACE-CONFLICT`。
- **注意** `Color`/`Variant` 一旦设置即优先于 `ButtonType`，不要同时依赖两者表达同一语义。

## 版本

- 新增于 6.0.0；`Color`、`Variant` 新增于 6.2.0。
- 迁移：[6.2.0 迁移指南](../../guides/migration-6.2.0-cn.md)
````
