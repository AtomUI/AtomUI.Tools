# FakeToggle 桌面版架构设计

## 1. 控件定位

| 项 | 值 |
| --- | --- |
| NuGet 包 | `AtomUI.FakeMobile.Controls` |
| .NET 命名空间 | `AtomUI.FakeMobile.Controls` |
| AXAML 命名空间 | `https://fake-mobile.atomui.net` |
| Gallery 页面 |  |
| 控件状态 | `Stable` |
| Summary | Synthetic toggle control for English output. |

FakeToggle 是英文项目合成 fixture 控件，覆盖 defaultLanguage=en 的语言参数化路径。典型使用场景：开关状态切换。

## 2. 设计语言

FakeToggle 采用轻量开关视觉：根容器表达开与关两态。

## 3. API 与契约模型

| API | 类型 | 说明 |
| --- | --- | --- |
| `IsChecked` | bool | 开关状态。 |

## 4. 行为与状态模型

FakeToggle 在开与关之间做状态归一。

## 5. 视觉与主题模型

FakeToggle 复用 SharedToken 与主题资源，没有专属 Token。

LLMS 语义区域：

| Owner | Part | Selector | ContractType | Cardinality | Customization | CrossVisualRoot | RuntimeCreated | AtomUI 节点 | 职责 | 相关 API | 相关 Token | 稳定性 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| FakeToggle | `root` | `:root` | template-stable | 1..1 | theme | false | false | `Border` | 控件根语义区域 | `IsChecked` | SharedToken | stable |
| FakeToggle | `content` | `:content` | template-stable | 1..1 | theme | false | false | `ContentPresenter` | 内容承载 | `IsChecked` | SharedToken | stable |

## 7. 兼容性不变量

FakeToggle 的 public 契约只有 IsChecked。

## 9. 文档导航、LLMS 导出与验证策略

LLMS 导出来源：

| 生成文件 | 来源 |
| --- | --- |
| `controls/fake-toggle/index-en.md` | overview.md + implementation.md |
| `controls/fake-toggle/semantic-en.md` | overview.md + Themes 源码 |
