# PlainControl 桌面版架构设计

## 1. 控件定位

| 项 | 值 |
| --- | --- |
| NuGet 包 | `AtomUI.Desktop.Controls` |
| .NET 命名空间 | `AtomUI.Desktop.Controls` |
| AXAML 命名空间 | `https://atomui.net` |
| Gallery 页面 | `gallery/General/PlainControl` |
| 控件状态 | `Stable` |
| 摘要 | 没有内部组合层的最简合成控件。 |

PlainControl 是合成 fixture 控件，覆盖无 token.md、无 semantic-part.md 的文档回退路径。典型使用场景：静态内容展示。

## 2. 设计语言

PlainControl 采用中性视觉：根容器承载内容，不引入装饰层。

## 3. API 与契约模型

| API | 类型 | 说明 |
| --- | --- | --- |
| `Content` | object | 承载用户内容。 |

## 4. 行为与状态模型

PlainControl 无自定义状态模型。

## 5. 视觉与主题模型

PlainControl 复用 SharedToken 与主题资源，没有专属 Token。

LLMS 语义区域：

| Owner | Part | Selector | ContractType | Cardinality | Customization | CrossVisualRoot | RuntimeCreated | AtomUI 节点 | 职责 | 相关 API | 相关 Token | 稳定性 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| PlainControl | `root` | `:root` | template-stable | 1..1 | theme | false | false | `PlainControl` | 控件根语义区域 | `Content` | SharedToken | stable |

## 7. 兼容性不变量

PlainControl 的 public 契约只有 Content。

## 9. 文档导航、LLMS 导出与验证策略

LLMS 导出来源：

| 生成文件 | 来源 |
| --- | --- |
| `controls/plain-control/index-cn.md` | overview.md + implementation.md |
| `controls/plain-control/semantic-cn.md` | overview.md + Themes 源码 |
