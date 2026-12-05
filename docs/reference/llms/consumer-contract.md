# 消费契约

本文定义 AtomUI.Cli（知识查询命令与 MCP）、官网及其他程序读取 Agent 文档库的规则。消费方只依赖
[manifest schema](manifest-schema.md)、[产品知识包 schema](../agent-docs/bundle-schema.md) 与 [Agent 文档库布局](repository-layout.md)，
不访问源产品仓库。

## 两类输入

| 输入 | 读者 | 用途 |
| --- | --- | --- |
| 产品知识包 `bundle.json` | 程序 | **唯一的结构化输入**：列出组件、查询成员签名与默认值、Token 取值、Semantic Part、规则、示例、版本信息、跨产品引用 |
| 页面（`*.md`、`llms*.txt`） | LLM | 交给模型阅读的上下文；程序只按 manifest 定位与切分，不从中解析事实 |

manifest 负责发现：从它找到知识包与页面，并校验哈希。

## 来源

消费方维护有序的来源列表，文件地址为 `来源 + manifest 中的相对路径`。三种来源可以混用：

| 来源 | 形态 | 说明 |
| --- | --- | --- |
| 远程库 | raw base URL | AtomUI 生态实例的镜像：GitHub `https://raw.githubusercontent.com/AtomUI/AtomUI.AgentDocs/main/`，Gitee `https://gitee.com/AtomUI/AtomUI.AgentDocs/raw/main/` |
| 本地库 | 库根的文件系统路径 | 本地 clone 的库 |
| 包内文档 | `<NuGet 全局包目录>/<承载包 ID 小写>/<version>/agent/` | 与一个版本目录内容相同（页面、版本级 manifest、`bundle.json`），没有库级与产品级 manifest |

- 来源顺序可由消费方配置（如中国大陆网络优先 Gitee）；一次请求失败（网络错误、5xx、超时）时按顺序尝试下一个来源。
- 同一次查询内，读到 manifest 的来源也用于读取该 manifest 引用的文件，避免镜像同步间隙内读到不一致的内容。
- 项目已引用某产品且包内文档存在、版本即目标版本时，优先使用包内文档：它离线可用，且版本天然与项目一致。

## 发现流程

```text
<来源>manifest.json                            库级：产品列表、latest、各产品的包 ID
  └─ <Product>/manifest.json                   产品级：版本列表
       └─ <Product>/<version>/manifest.json    版本级：来源信息、语言、页面列表、bundle
            ├─ bundle.json                     结构化知识
            └─ controls/、services/、guides/、api-<lang>.md、tokens-<lang>.md 等页面
```

- 从项目引用的包出发时，用库级 manifest 的 `packages` 找到产品，再按「版本解析」确定版本。
- 按名称查找产品时，依次匹配库级 manifest 中的产品 `id` 与 `aliases`（序数、忽略大小写）；消费方不维护自己的产品映射表。
- 包内文档直接从版本级 manifest 开始。

## 版本解析

给定产品与目标版本 `T`（通常是项目引用的包版本）：

1. 产品级 `versions` 中存在与 `T` 完全相同的版本 → 使用该版本；
2. 否则取与 `T` 同 `major.minor`、SemVer 优先级不高于 `T` 的最高正式版 → 使用该版本，并在输出中注明
   「请求 `T`，实际使用 `<resolved>`」；
3. 否则失败，诊断列出该产品同 `major` 的可用版本（无则列出 latest）。

未指定目标版本时使用产品级 `latest`。合并阶段解析依赖产品版本时使用同一规则。

文档生成与产品发版互相独立，文档库不保证包含产品的每一个已发布版本。目标版本没有文档属于正常情况，按上述第 2、3 条处理。

## 格式版本

- 版本级 manifest 与知识包各有 `schemaVersion`。消费方遇到不认识的 `schemaVersion` 时拒绝读取该版本，提示升级消费方，
  不尝试猜测兼容。
- 同一库中不同产品版本的格式版本可以不同（例如部分旧版本尚未重新渲染），消费方按每个版本自己的 manifest 处理。
- 知识包的 `provenance.standard` 与 `provenance.conformanceLevel` 说明内容完整度；消费方可据此提示「该版本只有事实，没有叙述与示例」。

## 结构化查询

- 条目以文档注释 ID 标识；按名称查询时在 `components`、`dataTypes`、`enums` 中匹配 `name`，同名时按命名空间区分。
- 成员签名、默认值、Token 取值、Semantic Part 等直接取自知识包，不从页面截取。
- `declaredBy` 或类型引用指向外部类型时，查 `externalTypes`：列出的类型可继续到对应产品版本的知识包查询；未列出的
  （如 Avalonia 类型）只返回名称与版本。
- Token 取值的完整组合在 `tokenVariants` 与各 Token 的 `values` 中；页面只展示 `featured` 组合。
- 从页面跳到结构化知识：manifest `controls[].entry`、`services[].entry` 给出对应条目 ID。

## 语言回退

消费方可以对用户暴露自己的语言参数（如 CLI 的 `zh`），读取时必须映射到 Agent 文档库的语言代码（`zh` → `cn`），再按下述规则回退。

- **页面**：给定页面与请求语言 `L`，`docs` 含 `L` → 使用 `L`；否则使用版本级 `defaultLanguage`，并在输出中注明语言已回退。
- **知识包文本**：本地化文本含 `L` → 使用 `L`；否则使用 `product.defaultLanguage`；成员说明再缺时使用 `en` 原文。
  回退时在输出中注明。

## 缓存

- 版本目录不可变：版本级 manifest 及其引用的文件可按「产品 + 版本 + 路径」长期缓存。
- 读取缓存文件时用 manifest 的 `sha256` 校验；不一致时丢弃该版本全部缓存并重新拉取。
  - 重新渲染：页面与 manifest 变化，`bundle.sha256` 不变，结构化知识的缓存可以保留；
  - 强制重建或缓存损坏：`bundle.sha256` 也变化，全部丢弃。
- 库级与产品级 manifest 会随新版本发布而变化，必须设置有效期或每次查询重新验证（如 HTTP `ETag`）。

## 页面检索

- 按 H2 标题切分页面，按 manifest `sections[].id` 定位章节；`id` 与语言无关，`title` 随语言变化。
- 精简上下文场景优先使用 `llms-small-<lang>.txt`；需要全量上下文时使用 `llms-full-<lang>.txt`。
- 组件简介使用 manifest `docs.<lang>.summary` 或知识包中的 `summary`，不从正文截取。

## 官网

官网以库根为站点路径根静态部署：`/llms.txt` 为库根索引，`/<Product>/llms.txt` 为产品入口。
库内全部链接为相对路径，部署后无需改写。
