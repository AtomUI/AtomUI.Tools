# 源文档树契约

> P1 历史契约。当前工具使用 [AtomUI Agent 文档标准](../agent-docs/overview.md)。

> 本契约是 P1 生成器的现行输入。生态统一的输入标准为 [AtomUI Agent 文档标准](../agent-docs/overview.md)；
> 各产品迁移到该标准后，本契约废止。

源文档树契约是**生态项目**遵循的文档组织约定。生成器只读取这些约定，不从运行时程序集扫描类型，不访问网络。
任何项目按此契约组织文档树即可接入 LLMS 生成；与目标库布局无关。

## 控件目录结构

每个控件目录的文件名是工具读取契约，不可改动：

```text
<sourceRoot>/docs/controls/<platform>/<category>/<control>/
├── overview.md          必需
├── implementation.md    必需
├── semantic-part.md     条件必需，控件公开 Semantic Part 时提供
├── token.md             可选，控件拥有专属 Token 时提供
└── changelog.md         必需
```

分类与控件名即目录名（跳过 `.` 开头目录）。上述文件均属于配置 `defaultLanguage`。`semantic-part.md` 只在控件公开 Semantic Part 时存在；
`token.md` 只在控件存在专属 Token 时存在。没有 `token.md` 的控件必须在 `overview.md` 说明它没有专属 Token、
复用家族 Token，或直接使用 SharedToken / 主题资源。

## 多语言译本

`languages` 中非默认语言的内容由同目录的语言后缀译本提供：

```text
<control>/
├── overview.md            默认语言（必需）
├── overview.en.md         en 译本
├── implementation.md
├── implementation.en.md
├── semantic-part.en.md    存在 semantic-part.md 时可提供
└── token.en.md            存在 token.md 时可提供
```

- 译本文件名为 `<文件名>.<lang>.md`，`<lang>` 取自配置 `languages`；`changelog.md` 只要求默认语言，不读取译本。
- 某控件具备某语言，当且仅当该语言的 `overview.<lang>.md` 与 `implementation.<lang>.md` 同时存在；
  只存在其中之一是源契约错误。不具备的语言不为该控件生成任何文件（见 [Agent 文档库布局](repository-layout.md)）。
- 译本只提供文字章节；结构性元数据（包名、命名空间、Gallery 页面、控件状态、LLMS 可见性）只从默认语言
  `overview.md` 读取。译本中若声明这些元数据且与默认语言不一致，生成失败。
- 源码推导内容（Abstract AXAML Structure、Composition Model、源码索引、Template Parts、Pseudo Classes）与语言无关，
  各语言共用同一份推导结果。
- 译本章节标题与默认语言文件一一对应，按章节顺序匹配；章节数不一致时生成失败。

## 控件摘要

每个控件、每种具备的语言都必须提供一行摘要，写在该语言 `overview` 文件的元数据表中：

| 语言 | 元数据键 |
| --- | --- |
| `cn` | `摘要` |
| `en` | `Summary` |

- 摘要是一句话，说明控件做什么；不含换行与 Markdown 链接，`cn` 不超过 80 字符，`en` 不超过 160 字符。
- 摘要用于 llms.txt 控件链接说明、manifest `summary` 字段与 Cli 控件简介；缺失或超长时源校验失败。
- 生成器不从正文自动截取摘要。

## overview.md

生成器从 `overview.md` 读取：

- 控件定位和典型使用场景。
- 控件摘要（见上节）。
- 包名、.NET 命名空间、AXAML 命名空间、Gallery 页面、控件状态元数据表（五项齐全才算显式元数据）。
- API 与契约模型、行为与状态模型、视觉与主题模型。
- Semantic Part 支持摘要；未迁移到独立 `semantic-part.md` 的旧控件从 `LLMS 语义区域` 表格读取。
- LLMS 导出来源表（含 `controls/<control>/index-<lang>.md` 与 `controls/<control>/semantic-<lang>.md` 字样，
  `<lang>` 为默认语言；路径相对版本目录）。
- 验证策略。

`Abstract AXAML Structure` 不由 `overview.md` 手写维护，也不从 semantic parts 反推；生成器只能从
`implementation.md` 源码索引定位到的 `*Theme.axaml` 中读取真实 `ControlTheme` / `ControlTemplate`。
无法定位模板时只输出说明文字，不输出伪 XML。

`Composition Model` 的第一信息源是控件源码目录下的 `Themes/` 文件夹中的 `*Theme.axaml`（不含只用于聚合的
`*Themes.axaml`），结合源码类型可访问性（`internal`/`public` 声明）识别 public control、internal control、
item container、adorner、presenter、popup host、motion actor、template part 和跨主题组合关系。
`implementation.md`、源码索引、`PART_` 命名用于解释与静态校验；不得仅凭控件分类或名称发明内部协作结构。
若控件没有额外内部组合结构，输出固定说明"该控件主要由 public 控件和 ControlTheme 模板直接表达，没有额外运行时组合层"。

## semantic-part.md

当 `semantic-part.md` 存在时，生成器优先从该文件读取完整 Semantic Parts 表格：

- public owner 与 Part 的完整对应关系。
- Selector、`ContractType`、cardinality、customization、`CrossVisualRoot`、`RuntimeCreated` 和稳定性。
- 每个 Part 的职责、存在条件、状态关系、适合定制的属性和明确排除边界。

Semantic Part 源文档使用按 owner / Part 分组的表格（表头含 `Owner` 与 `Part` 两列，或字段/值两列表含
`Owner`/`Part` 键）。生成器不得把字段表头或普通状态矩阵误识别为 Semantic Part descriptor。
缺少 `semantic-part.md` 的旧控件继续从 `overview.md` 的 `Semantic Parts` 或 `LLMS 语义区域` 读取；
新增或实施 Semantic Part 改造时不得继续使用回退路径。

## implementation.md

生成器从 `implementation.md` 读取：源码文件结构（源码索引）、生命周期与模板接入、资源/性能与 AOT 边界、
维护不变量、测试与验证入口。源码索引中的 `src/**/*Theme.axaml` 与 `src/**/*.cs` 相对路径用于定位
ControlTheme 模板、源码目录与类型可访问性。

生成器只抽取维护者和 AI 编程工具需要理解的稳定结构，不把私有方法说明或局部实现流水账写入 LLMS。

## token.md

当 `token.md` 存在时，生成器读取其第一个章节作为 Token 来源描述：Token 定位、分类、控件专项模型中的 Token 使用、
控件家族影响。Token 表格优先来自 `token.md` 或生成数据；`token.md` 解释语义边界。

## Gallery 源码示例

LLMS 使用示例复用 Gallery 源码查看的数据契约（`ShowCasePanel` + `ShowCaseItem`），不维护第二套示例源码。
Gallery 根目录（`galleryRoot`）下的示例定位规则：

- 控件元数据 `Gallery 页面` 直接声明示例路径（目录或单个 `*ShowCase.axaml` 文件）；
- 未声明时按 `galleryRoot/PascalCase(类别名)/<控件目录名>` 自动查找，目录名匹配 PascalCase(控件名)、
  displayName、去横线名三者之一；
- 目录形态下递归查找路径含 `/Views/` 的 `*ShowCase.axaml` 文件。

示例内容契约：

- `ShowCasePanel` 必须有 `Name` 属性；snippet 从 `ShowCaseItem` 的直接子元素或
  `ShowCaseItem.DeferredContentTemplate`/`DataTemplate` 内容截取，按行号取原文并去公共缩进。
- 示例标题 `Title` 可写 `{gallery:XXXLangResource Key}` 本地化资源表达，按输出语言由
  `<galleryControlPath>/Localization/<culture>.xlf` 解析（`<unit id>` + `<target>`；`cn` → `zh-CN`，`en` → `en-US`）；
  无法解析时保留原表达。示例 AXAML 与语言无关，各语言共用。
- 文档级示例必须有稳定 `SourceKey`；示例只输出 public 可见内容，不输出 Gallery shell、ShowCase 容器、
  internal/private 内容。
- 示例过滤：非空、长度与行数上限（6000 字符 / 80 行）、标题或 AXAML 命中配置 `forbiddenPatterns`
  的整例丢弃；AXAML 不含 `ShowCase` 或 `gallery:` 字面量；每控件最多 4 例。
- 无合规示例时输出 `/Views/` 下文件清单（最多 12 个）；再无则输出说明文字。

Gallery 示例元数据、源码 public surface、Token 数据和控件文档冲突时，生成器不得静默选择一方，必须报告差异。
