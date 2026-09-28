# llms.config.json 配置 schema

生态项目在自己的源码树内提供 LLMS 配置文件，默认位置：

```text
<sourceRoot>/docs/AI/generated/llms.config.json
```

配置描述**源项目自身**（文档根、Gallery 根、源码根、语言、可见性）。输出位置由生成命令的目标库根与
`projectId` 决定，配置不声明输出路径。生成器通过显式传入的源项目根选择目标项目，不隐式扫描。

配置示例（schemaVersion 2）：

```json
{
  "schemaVersion": 2,
  "projectId": "AtomUI.Desktop",
  "displayName": "AtomUI Desktop Controls",
  "defaultLanguage": "cn",
  "languages": ["cn"],
  "visibility": {
    "default": "public",
    "included": ["public"],
    "excluded": ["internal", "private"]
  },
  "defaultPackage": "AtomUI.Desktop.Controls",
  "defaultNamespace": "AtomUI.Desktop.Controls",
  "defaultAxamlNamespace": "https://atomui.net",
  "controlSets": [
    {
      "id": "desktop",
      "platform": "desktop",
      "docsRoot": "docs/controls/desktop",
      "galleryRoot": "controlgallery/AtomUIGallery/ShowCases",
      "sourceRoots": [
        "src/AtomUI.Desktop.Controls",
        "src/AtomUI.Desktop.Controls.DataGrid",
        "src/AtomUI.Desktop.Controls.ColorPicker",
        "src/AtomUI.Desktop.Controls.Extras"
      ],
      "categoryOrder": ["general", "layout", "navigation", "data-entry", "data-display", "feedback", "window", "other"]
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
| `schemaVersion` | 配置格式版本；当前为 2，其他版本一律拒绝 |
| `projectId` | 项目稳定 ID：诊断、聚合标题、目标库子目录名（sanitize 为文件系统安全名） |
| `displayName` | 输出文档中展示的项目名称 |
| `defaultLanguage` | 当前默认输出语言；生成文件名后缀由它驱动（`index-cn.md` 等） |
| `languages` | 要生成的语言列表；当前只按 `defaultLanguage` 生成 |
| `visibility` | 输出可见性策略，控制公开与内部内容的边界 |
| `defaultPackage` | 包名推断兜底；控件 `overview.md` 元数据未声明 `NuGet 包` 时使用 |
| `defaultNamespace` | .NET 命名空间推断兜底 |
| `defaultAxamlNamespace` | AXAML 命名空间推断兜底 |
| `relatedDocs` | 可选；LLMS 索引 Navigation links 外链，`[标题, URL]` 二元组列表 |
| `controlSets` | 项目内控件集合；每集合有独立文档根、Gallery 根、源码根 |
| `docsRoot` | 控件源文档目录，形如 `docs/controls/<platform>` |
| `galleryRoot` | Gallery 示例与源码片段根目录 |
| `sourceRoots` | 控件源码根目录，用于源码索引、ControlTheme 与组合模型定位 |
| `categoryOrder` | 聚合输出中的分类顺序 |

## schemaVersion 演进

| 版本 | 语义 |
| --- | --- |
| 2 | 当前格式：输出位置由命令行目标库根决定（配置不声明输出路径）；`defaultPackage`、`defaultNamespace`、`defaultAxamlNamespace` 必填，`relatedDocs` 可选 |

版本 1（含 `outputRoot` 的历史格式）不受支持，读取即失败。不兼容变化必须递增 `schemaVersion` 并在本表登记。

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

当配置 `visibility.included` 不包含某个控件的可见性时，生成器跳过该控件。若被跳过控件仍出现在聚合输出或链接中，
校验必须失败。公开输出不得包含 internal/private 控件名称、源码路径、示例、API 或 Token 信息。
内部输出必须使用单独的 `projectId`（独立目标子目录）或单独的目标库，避免与公开输出混合。
