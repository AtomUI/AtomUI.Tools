# 三方分工与交互规范

本文规定 AtomUI Agent 文档体系中三个角色的分工、依赖方向与交互方式：

- **AtomUI.Tools**：制定标准，提供生产工具；
- **生态项目**（AtomUI、AtomUI.Mobile、AtomUI.Charts、AtomUI.DockSystem 等）：提供知识；
- **AtomUI.Cli**：消费知识，面向开发者与 AI Agent 提供查询、校验与接入能力。

三者之间不直接传递数据，统一经 **Agent 文档库**（AtomUI 生态实例为 `AtomUI/AtomUI.AgentDocs`）交换。

本文只规定「谁负责什么、彼此怎样交互」。每种交互的格式与规则由对应契约文档拥有，本文链接不复述；管线内部的阶段与分层见
[Agent 文档工具链架构](../../tools/architecture.md)。

## 角色

| 角色 | 定位 | 拥有 | 不做 |
| --- | --- | --- | --- |
| **AtomUI.Tools** | 标准与生产工具 | Agent 文档标准与全部契约；导出声明特性包；工具 `atomui-agent-docs`；可复用发布 workflow | 不包含任何产品的知识、类型名或路径；不干扰生态项目的编译；不直接面向最终开发者提供查询 |
| **生态项目** | 知识提供方 | 源码与 XML 注释；导出声明；主题角色映射与 Token 快照入口（定义主题体系的产品）；叙述、示例工程、译文；`agent.config.json`；是否以及何时生成文档（文档生成 workflow 可选，不必接入发版流程） | 不编写抽取、合并或渲染逻辑；不手工修改生成物；不把知识直接交给 CLI |
| **AtomUI.Cli** | 消费与执行 | 命令契约、错误码、输出 DTO、MCP 协议；知识查询、项目分析、`setup` 写入 | 不解析任何产品的源码；不内置任何产品版本的知识；不生成或修改 Agent 文档库 |
| **Agent 文档库** | 交换介质 | 按「产品 / 版本」存放的页面、`manifest.json` 与 `bundle.json` | 不接受手工修改；内容只来自工具的生成结果，经 CI workflow 或维护者在本地运行工具后推送 |

最终使用者有两类：**AI 编码 Agent**（按 URL 阅读页面，或经 CLI 的 MCP server 查询）与**开发者**（使用 CLI 命令）。

## 总体架构图

![AtomUI Agent 文档体系：三方分工与交互](images/collaboration-architecture.svg)

图中编号与下表一一对应。

## 交互清单

| # | 方向 | 内容 | 载体 | 时机 | 契约 |
| --- | --- | --- | --- | --- | --- |
| ① | AtomUI.Tools → 生态项目 | 标准：产品必须提供什么、以什么形态提供；标准版本与合规等级 | 文档（本目录） | 持续；产品声明遵守的版本 | [标准版本与合规等级](conformance.md)、[知识模型](knowledge-model.md) |
| ② | AtomUI.Tools → 生态项目 | 导出声明特性包 `AtomUI.Tools.Agent.Annotations`：只含特性，只在编译期存在，不带任何生成器、分析器或构建目标 | NuGet | 产品构建 | [LLMs 导出声明规范](llms-exports.md) |
| ③ | 生态项目 → 工具 | 输入：源码与导出声明、主题角色映射与 Token 快照入口、叙述、示例工程、译文、`agent.config.json`。工具自己加载产品项目做语义分析，不参与产品的编译 | 产品仓库内的文件，只经标准定义的入口读取 | 文档生成时 | [LLMs 导出声明规范](llms-exports.md)、[主题知识契约](theme-contract.md)、[叙述文档契约](narrative-contract.md)、[代码侧约定](code-conventions.md) |
| ④ | 生态项目 → AtomUI.Tools | 调用可复用 workflow，锁定 workflow 标签与工具版本。触发方式由项目选择，全部可选：手动、随发版、发版之后，或在本地直接运行工具 | GitHub Actions `uses:`，或命令行 | 由生态项目决定，与发版互相独立 | [发布流水线](../../tools/llms-generator/publishing.md) |
| ⑤ | 工具 → Agent 文档库 | 一个产品版本的页面、`bundle.json`、`manifest.json`，以及重建后的产品入口与库根索引 | git 推送（发布机器人） | 文档生成时 | [Agent 文档库布局](../llms/repository-layout.md)、[产品知识包 schema](bundle-schema.md)、[manifest schema](../llms/manifest-schema.md) |
| ⑥ | Agent 文档库 → AtomUI.Cli | 知识包与 manifest；来源依次为包内文档、显式数据根、本地缓存、远程库 | 文件 / HTTP | CLI 运行时 | [消费契约](../llms/consumer-contract.md) |
| ⑦ | AtomUI.Tools → AtomUI.Cli | 知识包读取器 `AtomUI.Tools.Agent.Knowledge`（AOT 与裁剪兼容） | NuGet | CLI 构建 | [产品知识包 schema](bundle-schema.md) |
| ⑧ | AtomUI.Cli → 开发者 / Agent | 查询结果、诊断；MCP tools 与查询命令一一对应 | stdout（文本 / JSON）、MCP stdio | CLI 运行时 | AtomUI.Cli 仓库的命令契约与错误码标准 |
| ⑨ | AtomUI.Cli → 用户项目 | 只读的项目分析；`setup` 写入入口提示词与 MCP 配置 | 用户项目中的文件 | 用户显式执行 | AtomUI.Cli 仓库 `docs/architecture/agent-docs-integration-design.md` |
| ⑩ | Agent 文档库 → Agent | `llms.txt` 索引与 Markdown 页面 | URL（GitHub / Gitee raw，或官网） | Agent 运行时 | [生成页面模板](page-template.md)、[Agent 文档库布局](../llms/repository-layout.md) |

生态项目与 AtomUI.Cli 之间**没有直接交互**：产品的知识只经 ⑤ 进入文档库，CLI 只经 ⑥ 读取。

## 责任矩阵

● 负责；○ 提供输入或配合；— 不参与。

| 事项 | AtomUI.Tools | 生态项目 | AtomUI.Cli |
| --- | --- | --- | --- |
| 制定与演进标准、契约 | ● | ○（反馈） | ○（反馈） |
| 事实抽取（加载产品项目、语义分析）、合并、渲染、校验规则 | ● | — | — |
| 决定导出哪些组件、如何分类与分组 | — | ● | — |
| 英文 XML 注释、叙述、示例、译文的内容 | — | ● | — |
| 声明主题角色映射、提供 Token 快照入口 | ○（定义契约） | ●（定义主题体系的产品） | — |
| 计算 Token 取值、生成知识包与页面 | ●（工具执行） | ○（提供入口与输入） | — |
| 决定产品划分、产品 ID、别名、合规等级、可见性 | — | ● | — |
| 决定是否生成文档、何时生成、为哪些版本生成（可随发版，也可独立进行） | — | ● | — |
| 发布流水线的实现（workflow、action） | ● | ○（调用） | — |
| Agent 文档库的布局与写入规则 | ● | — | — |
| 知识查询、MCP server | ○（提供读取器包） | — | ● |
| 校验用户项目的用法（lint、usage、migrate） | — | — | ● |
| 向用户项目写入入口提示词与 MCP 配置 | — | — | ● |
| 修正知识错误 | ○（抽取或渲染缺陷） | ●（注释、叙述、示例错误） | ○（查询或呈现缺陷） |

## 关键流程

### 文档生成与发布

本流程由生态项目按自己选择的方式触发，不是产品发版的必经步骤；它失败不影响产品发版。下图是 CI 路径；在本地开发机上，
维护者直接运行 `atomui-agent-docs run`（可一次处理多个生态项目），再把文档库的本地 clone 提交并推送，步骤与图中 2 至 10 相同。

```mermaid
sequenceDiagram
    autonumber
    participant P as 生态项目仓库
    participant W as publish-agent-docs<br/>（AtomUI.Tools 提供）
    participant T as atomui-agent-docs
    participant D as AtomUI.AgentDocs
    participant G as Gitee 镜像

    P->>W: 触发（手动、随发版或发版之后，均可选）：指定源码 ref，锁定工具版本
    W->>T: extract：在工具进程中加载产品项目，抽取各程序集的知识清单
    W->>T: tokens：调用产品声明的 Token 快照入口
    T-->>W: token-values.json
    W->>D: 只读检出 manifest
    W->>T: plan：列出需要的历史版本与依赖产品的知识包
    W->>D: 按需追加检出
    W->>T: generate：合并 → 渲染 → 写入版本目录，重建入口
    T-->>W: 诊断（任一阶段失败则不写入任何目标）
    W->>T: verify
    W->>D: 一次提交推送（多个产品同一提交；冲突时重跑）
    D->>G: 镜像同步
```

### 开发时查询与校验

```mermaid
sequenceDiagram
    autonumber
    participant A as AI Agent / 开发者
    participant C as AtomUI.Cli<br/>（命令或 MCP server）
    participant U as 用户项目
    participant N as NuGet 包内 agent/ 目录
    participant D as AtomUI.AgentDocs

    A->>C: 查询组件 API，或校验当前项目
    C->>U: 读取包引用，确定产品与版本
    C->>N: 包内文档存在且版本一致？
    alt 包内文档可用
        N-->>C: bundle.json
    else 不可用
        C->>D: manifest → 版本解析 → bundle.json
        D-->>C: bundle.json（按 sha256 校验并缓存）
    end
    C-->>A: 结构化结果或诊断
```

## 依赖方向与边界

```mermaid
flowchart TB
    PRODUCT["生态项目"] -- "特性包 · workflow · 标准" --> TOOLS["AtomUI.Tools"]
    CLI["AtomUI.Cli"] -- "读取器包 · 契约" --> TOOLS
    PRODUCT -- "写入（经工具）" --> DOCS["Agent 文档库"]
    CLI -- "读取" --> DOCS
```

- **AtomUI.Tools 不依赖任何一方**：不引用任何生态项目与 AtomUI.Cli，代码中不出现它们的类型名、命名空间或路径。
- **生态项目只依赖 AtomUI.Tools**：引用导出声明特性包、调用 workflow、遵守标准；不依赖 AtomUI.Cli。
- **AtomUI.Cli 依赖 AtomUI.Tools 的契约与读取器包，以及 Agent 文档库中的数据**；不依赖任何生态项目的源码或构建产物。
- **不干扰生态项目的编译**：AtomUI.Tools 交给生态项目的包只含编译期特性；抽取、校验、合并、渲染全部在工具进程中进行，
  不向产品的编译过程注入任何生成器、分析器、MSBuild 属性或构建目标。
- **事实只抽取一次**：只有 AtomUI.Tools 的工具从产品源码抽取事实；AtomUI.Cli 与官网不得另行解析源码或页面获取事实。
- **生成物只来自工具**：Agent 文档库中的内容只能是 `atomui-agent-docs` 的生成结果，经 CI workflow 推送，或由维护者在本地开发机上
  运行工具后推送；任何一方都不手工修改。
- **产品的专属概念经标准进入**：由标准定义角色、产品声明映射，或写入知识清单的 `extensions`；不在工具或 CLI 中为单个产品写特例。

## 版本与变更传播

| 变更 | 发起方 | 其他角色需要做什么 |
| --- | --- | --- |
| 标准的不兼容变化（标准版本递增） | AtomUI.Tools | 生态项目按新版本修改声明或叙述，并更新 `agent.config.json` 的 `standard`；工具声明支持范围；CLI 无需变化，除非知识包 schema 同时变化 |
| 知识包或 manifest 的 `schemaVersion` 变化 | AtomUI.Tools | 同步发布读取器包新版本；AtomUI.Cli 升级读取器包。已发布版本可由新渲染器重新渲染，知识包本身不变 |
| 工具或 workflow 新版本 | AtomUI.Tools | 生态项目自行决定何时更新锁定的 `tool-version` 与 workflow 标签 |
| 产品发布新版本 | 生态项目 | 无。是否为该版本生成文档由项目决定：生成后文档库新增一个版本目录，CLI 按项目引用的版本自动选用；未生成时，CLI 按消费契约使用同一 `major.minor` 中已有的较低版本并注明 |
| 产品新增别名、调整合规等级或产品划分 | 生态项目 | 无：随下一次发布进入知识包与 manifest |
| CLI 新版本 | AtomUI.Cli | 无：只要仍支持库中已有的 schema 版本 |

各方各自发版，彼此之间只锁定契约版本：生态项目锁定标准版本、工具版本与 workflow 标签；AtomUI.Cli 锁定读取器包版本。

## 反馈回路

| 问题 | 去向 |
| --- | --- |
| 文档内容错误：成员说明、叙述、示例、规则 | 对应生态项目仓库；修正随该产品下一个版本发布 |
| 抽取、合并或渲染的结果不符合标准 | AtomUI.Tools |
| 标准缺少某类知识或某种页面 | AtomUI.Tools（修订标准，必要时递增标准版本） |
| 查询结果的呈现、项目校验规则、MCP 行为 | AtomUI.Cli |
