# 代码侧约定

本文规定产品源码必须如何书写，知识抽取器才能准确得到 Agent 需要的硬事实。约定优先复用 Avalonia 与 AtomUI
已有写法；无法从代码推断的导出信息集中声明在 `Properties/LLMsExports.cs`，业务源码不加任何标注。违反约定由工具在抽取时报告
（规范检查不作为 Analyzer 安装到产品中，见 [Agent 知识抽取](../../tools/agent-knowledge/overview.md)）。

## 导出声明

哪些类型是面向使用者的组件、组件的分类与种类、items 数据契约、供使用者构造的数据类型，以及哪些公开 API
不对外导出，无法从代码可靠推断。它们**不写在业务源码中**，而是集中声明在每个程序集的
`Properties/LLMsExports.cs`，规则见 [LLMs 导出声明规范](llms-exports.md)。本文其余部分描述的抽取只作用于
被导出的组件与数据类型。

## 自动识别的事实（无需声明）

| 事实 | 识别依据 |
| --- | --- |
| 属性 | `public static readonly` 的 `StyledProperty<T>`、`DirectProperty<TOwner,T>`、`AttachedProperty<T>` 字段（含 `Register`、`RegisterDirect`、`RegisterAttached`、`AddOwner`），按语义模型追溯到源注册；配对的 CLR 包装属性；以及源码类型中的 `public` 实例属性（非 Avalonia 属性包装、未被 `LLMsExclude` 排除） |
| 属性默认值 | 见下节「默认值」 |
| 绑定模式、继承、只读 | 注册参数 `defaultBindingMode`、`inherits`，DirectProperty 无 setter |
| Content 属性 | `[Content]` |
| 模板配对 | 同时存在 `Xxx` 与 `XxxTemplate`（`IDataTemplate?`）属性 |
| 赋值顺序依赖 | `[DependsOn]` |
| 事件 | `RoutedEvent.Register` 字段 + CLR `add/remove` 包装；`public event`；参数类型是否派生自 `CancelEventArgs` |
| 方法与静态入口 | 组件上的 `public` 实例方法与 `public static` 方法 |
| 伪类 | `[PseudoClasses(...)]`，常量解析为字符串 |
| 模板部件 | `[TemplatePart]`（稳定性固定为 internal-observable，不作为定制契约发布） |
| Semantic Part | 映射为 Semantic Part 角色的特性，读取规则见[主题知识契约](theme-contract.md)（主题体系抽取器） |
| 控件 Token | 标有组件 Token 集角色特性的类的公开属性；引用入口为同名标记扩展的引用枚举（规则见主题知识契约） |
| 全局 Token | 标有全局 Token 集角色特性的类中带 Token 层级角色特性的属性（规则见主题知识契约） |
| 枚举 | 组件成员签名中出现的 `public enum`，含 `[Flags]` |
| 继承成员 | 沿基类链收集全部公共成员（含 Avalonia 程序集），每个成员记录 `declaredBy`；来自外部程序集的继承成员只收 Avalonia 属性与路由事件，不收纯 CLR 成员 |
| 包与命名空间 | MSBuild `PackageId`、类型命名空间、`[assembly: XmlnsDefinition]`、`[assembly: XmlnsPrefix]` |
| 弃用 | `[Obsolete]` |
| 引入版本 | 不声明。合并阶段按 [Agent 文档库布局](../llms/repository-layout.md)的版本比对规则得出 |

## 默认值

属性默认值有三个来源，知识清单全部记录并标注来源：

| 来源 | 识别方式 | 示例 |
| --- | --- | --- |
| `register` | 注册调用的 `defaultValue` 实参；`AddOwner` 追溯到源注册 | `IconPlacement` → `ButtonIconPlacement.Start` |
| `override` | 静态构造函数中的 `OverrideDefaultValue<T>` / `OverrideMetadata<T>` | Space 的 `SizeType` → `Small` |
| `theme` | 组件 ControlTheme 中针对该属性的 `Setter`，含条件选择器与 Token 引用（主题体系抽取器，Token 引用按主题知识契约识别） | Button `IconWidth` 在 `[SizeType=Large]` 下为 `{SharedTokenResource IconSizeLG}` |

## 成员说明

1. 组件与数据类型的每个公共成员、每个公共枚举成员必须有 **英文** XML `<summary>`。
2. 中文（及其他语言）说明不写在代码中，放在产品叙述根下的 `i18n/<culture>.xlf`，见
   [叙述文档契约](narrative-contract.md)。
3. 类型带 `[TypeConverter]` 且支持字符串简写（如 `GridGutter`）时，类型的 `<remarks>` 必须用 `<example>`
   给出字符串格式与示例。
4. 继承自 Avalonia 的成员使用 Avalonia 包自带的英文 XML 文档，不要求产品补写；这些文档来自所引用 Avalonia 包的
   XML 文档文件，由工具加载项目时自动读取（见 [Agent 知识抽取](../../tools/agent-knowledge/overview.md)）。

## 弃用

`[Obsolete]` 消息格式固定为 `Use {替代成员或类型} instead.` 或 `Removed in {版本}; use {替代} instead.`，
抽取器据此生成弃用替代关系。

## 规范检查规则

规则由 `atomui-agent-docs extract` 在抽取时执行。诊断前缀 `ATOMUIAGENT`，默认严重性为警告；产品在 `agent.config.json` 的
`ruleSeverity` 中把需要的规则升级为错误。

| ID | 规则 |
| --- | --- |
| `ATOMUIAGENT001` | 导出组件（含其源码基类链）或导出数据类型的公共成员缺少英文 `<summary>`（未被 `LLMsExclude` 排除者） |
| `ATOMUIAGENT002` | 公共枚举成员缺少 `<summary>` |
| `ATOMUIAGENT003` | 组件中 `PseudoClasses.Set/Add` 使用的伪类未在 `[PseudoClasses]` 中声明 |
| `ATOMUIAGENT006` | `[Obsolete]` 消息不符合弃用格式 |
| `ATOMUIAGENT007` | 带 `[TypeConverter]` 的公共类型缺少含 `<example>` 的 `<remarks>` |

导出声明相关规则（`ATOMUIAGENT004`、`005`、`008`–`012`）由 [LLMs 导出声明规范](llms-exports.md) 定义；主题角色映射与
Token 集相关规则（`ATOMUIAGENT013`–`016`）由[主题知识契约](theme-contract.md)定义。
