# llms.config.json 配置 schema

> P1 历史契约。当前工具使用 [AtomUI Agent 文档标准](../agent-docs/overview.md)。

生态产品在自己的源码树内提供 LLMS 配置文件，默认位置：

```text
<sourceRoot>/docs/AI/generated/llms.config.json
```

配置描述**源产品自身**（产品身份、文档根、Gallery 根、源码根、语言、可见性）。输出位置由生成命令的目标库根、
`projectId` 与命令行传入的产品版本决定，配置不声明输出路径与版本号。生成器通过显式传入的源项目根选择目标产品，
不隐式扫描。

配置示例（schemaVersion 1）：

```json
{
  "schemaVersion": 1,
  "projectId": "AtomUI.Desktop",
  "displayName": "AtomUI Desktop",
  "description": {
    "cn": "AtomUI 桌面端控件库，基于 Avalonia 实现企业级设计语言。",
    "en": "AtomUI desktop control library implementing an enterprise design language on Avalonia."
  },
  "defaultLanguage": "cn",
  "languages": ["cn", "en"],
  "visibility": {
    "default": "public",
    "included": ["public"],
    "excluded": ["internal", "private"]
  },
  "defaultPackage": "AtomUI.Desktop.Controls",
  "defaultNamespace": "AtomUI.Desktop.Controls",
  "defaultAxamlNamespace": "https://atomui.net",
  "forbiddenPatterns": [
    ["外部项目名", "Ant\\s+Design|ant\\.design|antd"],
    ["旧组件路径", "components/"]
  ],
  "controlSets": [
    {
      "id": "desktop",
      "platform": "desktop",
      "docsRoot": "docs/controls/desktop",
      "galleryRoot": "controlgallery/AtomUIGallery/ShowCases",
      "sourceRoots": [
        "src/AtomUI.Desktop.Controls",
        "src/AtomUI.Desktop.Controls.DataGrid"
      ],
      "categories": [
        ["general", { "cn": "通用", "en": "General" }],
        ["layout", { "cn": "布局", "en": "Layout" }],
        ["data-entry", { "cn": "数据录入", "en": "Data Entry" }]
      ]
    }
  ],
  "relatedDocs": [
    ["控件文档规范", "https://github.com/AtomUI/AtomUI/blob/main/docs/engineering/contributing/control-documentation-guidelines.md"]
  ]
}
```

## 字段语义

| 字段 | 说明 |
| --- | --- |
| `schemaVersion` | 配置格式版本；当前为 1，其他版本一律拒绝 |
| `projectId` | 产品稳定 ID：诊断、标题、AtomUI.AgentDocs 中的产品目录名（sanitize 为文件系统安全名）；生态内必须唯一；只允许字母、数字、`.`、`_`、`-`，且以字母或数字开头（`^[A-Za-z0-9][A-Za-z0-9._-]*$`） |
| `displayName` | 输出文档中展示的产品名称 |
| `description` | 必填；按语言的产品一句话描述，键为 `languages` 中的语言，每种语言都必须提供；用于各层 llms.txt 的 blockquote 摘要与 manifest |
| `defaultLanguage` | 默认语言；决定产品入口 `llms.txt` 的语言，以及源文档中不带语言后缀的文件所属语言 |
| `languages` | 要生成的语言列表，必须包含 `defaultLanguage`；每种语言必须是生成器内置支持的语言（当前 `cn`、`en`），否则配置错误 |
| `visibility` | 输出可见性策略，控制公开与内部内容的边界 |
| `defaultPackage` | 包名推断兜底；控件 `overview.md` 元数据未声明 `NuGet 包` 时使用 |
| `defaultNamespace` | .NET 命名空间推断兜底 |
| `defaultAxamlNamespace` | AXAML 命名空间推断兜底 |
| `relatedDocs` | 可选；产品 llms.txt `## Optional` 节中的外链，`[标题, URL]` 二元组列表，URL 必须是绝对 `http://` 或 `https://` 地址 |
| `forbiddenPatterns` | 可选；`[标签, 正则]` 二元组列表，生成内容与 Gallery 示例的禁匹规则（IgnoreCase 正则）；缺省为空即不做禁匹检查 |
| `controlSets` | 产品内控件集合；每集合有独立文档根、Gallery 根、源码根 |
| `docsRoot` | 控件源文档目录，形如 `docs/controls/<platform>` |
| `galleryRoot` | Gallery 示例与源码片段根目录 |
| `sourceRoots` | 控件源码根目录，用于源码索引、ControlTheme 与组合模型定位 |
| `categories` | 分类声明：`[分类 ID, {语言: 标题}]` 二元组列表；顺序即输出顺序；标题须覆盖 `languages` 全部语言。**P1 过渡字段**：迁移到 [AtomUI Agent 文档标准](../agent-docs/overview.md) 后，分类改由标准统一定义（[LLMs 导出声明规范 · 分类](../agent-docs/llms-exports.md)），本字段废止 |

分类规则：

- 分类 ID 即源文档树中的分类目录名。
- 文档树中出现但未在 `categories` 声明的分类，排在已声明分类之后（按目录名序数排序），各语言标题均使用分类 ID。
- `categories` 声明但文档树中不存在的分类被忽略。

## schemaVersion 演进

| 版本 | 语义 |
| --- | --- |
| 1 | 当前格式（工具发布前起点）：输出位置由命令行目标库根与产品版本决定（配置不声明输出路径与版本）；`description`、`defaultPackage`、`defaultNamespace`、`defaultAxamlNamespace` 必填；`categories` 承担分类排序与多语言标题；`relatedDocs`、`forbiddenPatterns` 可选 |

工具未发布前 schemaVersion 1 为唯一支持版本，其他版本读取即失败。发布后不兼容变化必须递增
`schemaVersion` 并在本表登记；可选字段的新增若不改变既有配置语义，在当前版本行内登记。

## 可见性模型

可见性是商业控件接入的强制边界。控件级可见性按以下优先级解析：

```text
overview.md 元数据中的 LLMS 可见性
> 配置文件 visibility.default
```

| 取值 | 说明 |
| --- | --- |
| `public` | 可以进入公开 LLMS 输出 |
| `internal` | 只允许进入内部输出 |
| `private` | 不进入 LLMS 输出 |

当配置 `visibility.included` 不包含某个控件的可见性时，生成器跳过该控件。若被跳过控件仍出现在聚合输出、
manifest 或链接中，校验必须失败。公开输出不得包含 internal/private 控件名称、源码路径、示例、API 或 Token 信息。
AtomUI.AgentDocs 是公开库，只接收公开输出；内部输出必须使用单独的 `projectId` 与单独的目标库。
