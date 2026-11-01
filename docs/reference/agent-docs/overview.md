# AtomUI Agent 文档标准

本标准回答一个问题：**AI 编码 Agent 拿到 AtomUI 的文档后，能否写出正确的代码**。它从 Agent 的需求出发，
规定 AtomUI 生态所有产品（AtomUIV6、AtomUI.Mobile、AtomUI.Charts、AtomUI.DockSystem、DataGrid 商业版等）
必须提供什么、以什么形态提供；生成器、AtomUI.Cli、MCP 与官网都只消费符合本标准的产物。

## 服务的任务

| 任务 | Agent 需要的信息 |
| --- | --- |
| 用控件写业务 UI | 选对组件、正确的包与命名空间、准确的属性/事件/方法签名与默认值、可编译的示例、组合方式、常见坑 |
| 定制主题和样式 | Design Token（名称、类型、三种算法下的默认值）、伪类、Semantic Part、定制边界 |
| 接入与升级 | 安装与注册步骤、硬性规则、版本迁移与弃用替代 |

库本身的内部维护（实现结构、贡献流程）**不在**本标准范围内，由各仓库的工程文档负责。

## 依据

Agent 的主要失败类型有实证研究支持：编造不存在的 API、参数错误、使用旧 API 或新旧混用、遗漏必要步骤；
在上下文中提供文档能显著提升生成代码的可执行率，但不足以消除错误。Ant Design、PrimeNG、MUI 的 llms 实践
共同表明：示例在前、API 表显式给出类型/默认值/版本、主题定制为一等章节，并配套结构化元数据驱动 CLI/MCP。
AtomUIV6 源码调研表明：公共 API 大量经 `AddOwner`、跨程序集基类与 partial 类声明，默认值分散在注册处、
静态构造覆盖与 ControlTheme Setter 三处，XML 注释覆盖率约 3.5%，Gallery 示例不可独立编译。

## 设计原则

1. **硬事实来自代码**：类型、成员、签名、默认值、伪类、Semantic Part、Token、包与命名空间、版本，全部由
   编译期抽取，任何人写文档不得复述这些事实。
2. **人只写机器给不出的内容**：何时用/不用、组合方式、注意事项、迁移说明、定制边界。
3. **一切可验证**：人写内容中引用的 API 标识符对照事实校验；示例必须能编译；成员说明缺失与缺译都是失败。
4. **一套算法**：抽取逻辑只在 AtomUI.Tools 的通用基础包中维护，各产品只补专属概念。
5. **不影响日常开发**：所有 Agent 文档相关的抽取、校验与计算默认关闭，只在 CI 与发布流水线开启。

## 组成

| 文档 | 所有权 |
| --- | --- |
| [知识模型](knowledge-model.md) | **核心**：向 Agent 提供的全部知识 K1–K27、各自来源、载体与实现方、完备性要求 |
| [LLMs 导出声明规范](llms-exports.md) | 每个程序集 `Properties/LLMsExports.cs` 的集中导出声明：组件、种类、分类、数据契约、数据类型、排除，及相关诊断 |
| [代码侧约定](code-conventions.md) | 产品源码中可被自动抽取的写法、成员说明、弃用格式、Analyzer 规则 |
| [知识清单 schema](knowledge-schema.md) | 编译期抽取产物 `*.knowledge.json` 的结构、标识符与版本化 |
| [叙述文档契约](narrative-contract.md) | 人写内容的目录结构、章节、多语言、示例工程 |
| [生成页面模板](page-template.md) | 事实与叙述合并后的组件页、产品页结构（含 Button 完整示例） |
| [校验与验收](validation.md) | 生成期校验规则、CI 门禁、任务评测 |

## 标准的实现

本标准由 AtomUI.Tools 下的 `AtomUI.Tools.Agent.*` 基础包实现：知识模型、导出声明特性、Source Generator 框架、
Avalonia 通用抽取器、AtomUI 主题体系抽取器（Semantic Part、Token、ControlTheme）、规范检查与导出工具都只在
基础包中维护一份。各产品默认只引用基础包；存在 AtomUI 公共体系之外的专属概念时，才基于基础包编写自己的
AI 知识 Source Generator。分层、职责边界与接入方式见 [Agent 知识抽取工具](../../tools/agent-knowledge/overview.md)；
生成产物的库布局见 [LLMS 文档协议](../llms/overview.md)。

## 数据流

```text
产品源码 ──(编译期, AtomUIAgentKnowledge=true)──> 知识清单 <Assembly>.knowledge.json
  │                                              └─(构建后)─ Token 计算 ─> Token 默认值并入知识清单
  ├─ docs/agent/** 叙述文档（按产品默认语言 + 译本）
  ├─ docs/agent/i18n/<culture>.xlf 成员说明译文
  └─ samples/Agent 示例工程（CI 编译）
                         │
            atomui-llms-gen（合并、校验） ──> AtomUI.LLMs（llms.txt + .md + manifest）
                         │
            AtomUI.Cli / MCP / 官网 读取知识清单与生成页
```

## 版本化

| 契约 | 版本标记 | 当前 |
| --- | --- | --- |
| 知识清单 | `schemaVersion` | 1 |
| 叙述文档 | frontmatter `standard` | 1 |
| 导出声明特性与 Analyzer 规则 | 包 `AtomUI.Tools.Agent.Annotations` 版本 | 随包发布 |

不兼容变更必须递增对应版本并在本节登记。本标准为 v1 目标契约，各产品按迁移计划逐步达标。
