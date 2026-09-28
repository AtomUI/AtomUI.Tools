# 源文档树契约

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

分类与控件名即目录名（跳过 `.` 开头目录）。`semantic-part.md` 只在控件公开 Semantic Part 时存在；
`token.md` 只在控件存在专属 Token 时存在。没有 `token.md` 的控件必须在 `overview.md` 说明它没有专属 Token、
复用家族 Token，或直接使用 SharedToken / 主题资源。

## overview.md

生成器从 `overview.md` 读取：

- 控件定位和典型使用场景。
- 包名、.NET 命名空间、AXAML 命名空间、Gallery 页面、控件状态元数据表（五项齐全才算显式元数据）。
- API 与契约模型、行为与状态模型、视觉与主题模型。
- Semantic Part 支持摘要；未迁移到独立 `semantic-part.md` 的旧控件从 `LLMS 语义区域` 表格读取。
- LLMS 导出来源表（含 `controls/<control>/index-cn.md` 与 `controls/<control>/semantic-cn.md` 字样）。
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
- 未声明时按 `galleryRoot/<CategoryGalleryName>/<控件目录名>` 自动查找，目录名匹配 PascalCase(控件名)、
  displayName、去横线名三者之一；
- 目录形态下递归查找路径含 `/Views/` 的 `*ShowCase.axaml` 文件。

示例内容契约：

- `ShowCasePanel` 必须有 `Name` 属性；snippet 从 `ShowCaseItem` 的直接子元素或
  `ShowCaseItem.DeferredContentTemplate`/`DataTemplate` 内容截取，按行号取原文并去公共缩进。
- 示例标题 `Title` 可写 `{gallery:XXXLangResource Key}` 本地化资源表达，由
  `<galleryControlPath>/Localization/zh-CN.xlf` 解析（`<unit id>` + `<target>`）；无法解析时保留原表达。
- 文档级示例必须有稳定 `SourceKey`；示例只输出 public 可见内容，不输出 Gallery shell、ShowCase 容器、
  internal/private 内容。
- 示例过滤：非空、长度与行数上限（6000 字符 / 80 行）、AXAML 与标题不含外部项目名（含则标题替换为
  `AtomUI`、AXAML 整例丢弃）、AXAML 不含 `ShowCase` 或 `gallery:` 字面量；每控件最多 4 例。
- 无合规示例时输出 `/Views/` 下文件清单（最多 12 个）；再无则输出说明文字。

Gallery 示例元数据、源码 public surface、Token 数据和控件文档冲突时，生成器不得静默选择一方，必须报告差异。
