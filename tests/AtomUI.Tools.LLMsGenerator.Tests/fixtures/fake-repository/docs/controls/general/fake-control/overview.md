# FakeControl 桌面版架构设计

## 1. 控件定位

| 项 | 值 |
| --- | --- |
| NuGet 包 | `AtomUI.Desktop.Controls` |
| .NET 命名空间 | `AtomUI.Desktop.Controls` |
| AXAML 命名空间 | `https://atomui.net` |
| Gallery 页面 | `gallery/General/FakeControl` |
| 控件状态 | `Stable` |
| 摘要 | 触发动作并展示状态的合成控件。 |

FakeControl 是合成 fixture 控件，覆盖主题模板、内部组合层与 Gallery 示例。典型使用场景：动作触发、状态展示与内容承载。

## 2. 设计语言

FakeControl 遵循动作优先的设计语言：根视觉表达状态，内容区域承载用户输入，装饰层提供即时反馈。

## 3. API 与契约模型

| API | 类型 | 说明 |
| --- | --- | --- |
| `Content` | object | 承载用户内容。 |
| `Click` | event | 用户动作事件。 |

## 4. 行为与状态模型

FakeControl 在 pointer、press 与 disable 之间做状态归一。

伪类状态契约：

| 伪类 | 含义 |
| --- | --- |
| `:pointerover` | 悬停状态 |
| `:pressed` | 按压状态 |
| `:disabled` | 禁用状态 |

## 5. 视觉与主题模型

FakeControl 的根视觉由 ControlTheme 模板提供，徽标装饰层由内部组合节点表达。

稳定 template part 声明：

| Template Part | 类型 | 职责 |
| --- | --- | --- |
| `PART_Root` | Border | 根容器 |
| `PART_Content` | ContentPresenter | 内容承载 |

## 7. 兼容性不变量

FakeControl 的 public 契约只暴露 Content 与 Click；内部装饰层不承诺稳定。

## 9. 文档导航、LLMS 导出与验证策略

LLMS 导出来源：

| 生成文件 | 来源 |
| --- | --- |
| `controls/fake-control/index-cn.md` | overview.md + implementation.md |
| `controls/fake-control/semantic-cn.md` | semantic-part.md + Themes 源码 |
