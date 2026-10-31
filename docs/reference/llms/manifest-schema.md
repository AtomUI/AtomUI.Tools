# manifest schema

`manifest.json` 是 LLMS 库面向程序的契约：Cli、MCP 与官网构建只通过 manifest 发现产品、版本、语言、控件与文件，
不解析 llms.txt。库内有三级 manifest，共用同一个 `schemaVersion`。

| 级别 | 位置 | 何时重写 |
| --- | --- | --- |
| 库级 | `<libraryRoot>/manifest.json` | 每次生成后按各产品 manifest 整体重建 |
| 产品级 | `<Product>/manifest.json` | 每次生成该产品后按产品目录下实际版本整体重建 |
| 版本级 | `<Product>/<version>/manifest.json` | 随版本目录生成；版本发布后不可变 |

## 通用规则

- **编码**：UTF-8（无 BOM），LF 换行，两空格缩进，文件以换行结尾；属性顺序与本文示例一致。
- **路径**：相对于该 manifest 所在目录，使用 `/` 分隔，不含 `./` 前缀，不含镜像地址或绝对路径。
- **哈希**：`sha256` 为文件内容统一为 LF 换行后 UTF-8 字节的 SHA-256，小写十六进制；`bytes` 为同一字节序列的长度。
- **确定性**：manifest 不包含生成时间或其他与输入无关的易变信息。
- **排序**：产品按 `id` 序数排序；版本按 SemVer 优先级降序；控件按版本索引中的出现顺序（分类顺序，分类内目录名序数）；
  `languages` 以 `defaultLanguage` 开头，其余按配置顺序。
- **可选字段**：值未知时省略该属性，不写 `null`。
- **兼容**：消费方必须拒绝不认识的 `schemaVersion`；同一 `schemaVersion` 内只允许新增可选属性，消费方必须忽略未知属性。

## 库级

```json
{
  "schemaVersion": 1,
  "products": [
    {
      "id": "AtomUI.Desktop",
      "displayName": "AtomUI Desktop",
      "description": { "cn": "AtomUI 桌面端控件库……", "en": "AtomUI desktop control library……" },
      "defaultLanguage": "cn",
      "latest": "6.1.4",
      "manifest": "AtomUI.Desktop/manifest.json"
    }
  ]
}
```

`displayName`、`description`、`defaultLanguage` 取自该产品 latest 版本的版本级 manifest。

## 产品级

```json
{
  "schemaVersion": 1,
  "product": "AtomUI.Desktop",
  "latest": "6.1.4",
  "versions": [
    { "version": "6.2.0-beta.1", "prerelease": true, "manifest": "6.2.0-beta.1/manifest.json" },
    { "version": "6.1.4", "prerelease": false, "manifest": "6.1.4/manifest.json" },
    { "version": "6.1.3", "prerelease": false, "manifest": "6.1.3/manifest.json" }
  ]
}
```

`latest` 规则见 [LLMS 库布局 · 版本目录](repository-layout.md)。

## 版本级

```json
{
  "schemaVersion": 1,
  "product": "AtomUI.Desktop",
  "displayName": "AtomUI Desktop",
  "version": "6.1.4",
  "sourceCommit": "a1b2c3d4e5f6a7b8c9d0e1f2a3b4c5d6e7f8a9b0",
  "generator": { "name": "atomui-llms-gen", "version": "1.0.0" },
  "description": { "cn": "AtomUI 桌面端控件库……", "en": "AtomUI desktop control library……" },
  "defaultLanguage": "cn",
  "languages": ["cn", "en"],
  "indexes": [
    { "language": "cn", "path": "llms.txt", "bytes": 18234, "sha256": "…" },
    { "language": "en", "path": "llms-en.txt", "bytes": 17012, "sha256": "…" }
  ],
  "aggregates": [
    { "kind": "full", "language": "cn", "path": "llms-full-cn.txt", "bytes": 839201, "sha256": "…" },
    { "kind": "small", "language": "cn", "path": "llms-small-cn.txt", "bytes": 91022, "sha256": "…" },
    { "kind": "semantic", "language": "cn", "path": "llms-semantic-cn.md", "bytes": 402113, "sha256": "…" }
  ],
  "categories": [
    { "id": "general", "titles": { "cn": "通用", "en": "General" } }
  ],
  "controls": [
    {
      "id": "button",
      "displayName": "Button",
      "category": "general",
      "package": "AtomUI.Desktop.Controls",
      "namespace": "AtomUI.Desktop.Controls",
      "axamlNamespace": "https://atomui.net",
      "sourcePath": "docs/controls/desktop/general/button/overview.md",
      "docs": {
        "cn": {
          "summary": "触发一个即时操作。",
          "index": {
            "path": "controls/button/index-cn.md", "bytes": 12034, "sha256": "…",
            "sections": [ { "id": "overview", "title": "概述" }, { "id": "package", "title": "包与命名空间" } ]
          },
          "semantic": {
            "path": "controls/button/semantic-cn.md", "bytes": 8120, "sha256": "…",
            "sections": [ { "id": "semantic-parts", "title": "Semantic Parts" } ]
          }
        }
      }
    }
  ]
}
```

| 字段 | 说明 |
| --- | --- |
| `product` | 产品 ID（sanitize 后的 `projectId`），与产品目录名一致 |
| `version` | 与版本目录名一致 |
| `sourceCommit` | 可选；生成所用源仓库提交 |
| `generator` | 生成器名称与版本 |
| `description` | 配置 `description` 原样 |
| `languages` | 本版本实际生成的语言 |
| `indexes` | 各语言版本索引文件 |
| `aggregates` | 各语言聚合文件；`kind` 取 `full`、`small`、`semantic` |
| `categories` | 本版本实际出现的分类，按输出顺序；`titles` 覆盖 `languages` |
| `controls[].id` | 控件目录名，产品版本内唯一 |
| `controls[].category` | 引用 `categories[].id` |
| `controls[].package` / `namespace` / `axamlNamespace` | 控件元数据或配置兜底值 |
| `controls[].sourcePath` | 源产品仓库内默认语言 `overview.md` 的相对路径，只用于追溯，不保证可访问 |
| `controls[].docs` | 键为该控件具备的语言；不具备的语言不出现 |
| `docs.<lang>.summary` | 该语言控件摘要 |
| `docs.<lang>.index` / `semantic` | 文件路径、字节数、哈希与 H2 章节列表 |
| `sections[]` | 文件实际 H2 章节，按出现顺序；`id` 取自 [LLMS 库布局](repository-layout.md) 的章节 ID 表，`title` 为实际标题文本 |
