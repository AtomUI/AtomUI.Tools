# LLMS 库布局

LLMS 库（AtomUI.LLMs）是存放生成物的专门仓库，与源产品分离，是 LLM 与消费程序的稳定契约。
所有生态产品共用一个库；库在 GitHub 维护主仓，在 Gitee 维护镜像，两者内容一致。
生成器只负责写入库的工作区；提交、推送与镜像同步由发布流水线负责，见
[发布流水线](../../tools/llms-generator/publishing.md)。

## 目录结构

```text
<libraryRoot>/
├── llms.txt                         # 库根索引
├── manifest.json                    # 库级 manifest
└── <Product>/                       # = sanitize(projectId)，如 AtomUI.Desktop
    ├── llms.txt                     # 产品入口（默认语言，指向 latest）
    ├── llms-<lang>.txt              # 产品入口（每种非默认语言一份）
    ├── manifest.json                # 产品级 manifest
    └── <version>/                   # 精确产品版本，如 6.1.4
        ├── llms.txt                 # 版本索引（默认语言）
        ├── llms-<lang>.txt          # 版本索引（每种非默认语言一份）
        ├── llms-full-<lang>.txt     # 全量聚合（每种语言一份）
        ├── llms-small-<lang>.txt    # 精简聚合（每种语言一份）
        ├── llms-semantic-<lang>.md  # 语义聚合（每种语言一份）
        ├── manifest.json            # 版本级 manifest
        └── controls/
            └── <control>/
                ├── index-<lang>.md
                └── semantic-<lang>.md
```

- `<Product>` 由配置 `projectId` sanitize 为文件系统安全名。
- `<lang>` 取自配置 `languages`；控件目录名不含语言后缀。
- manifest 字段见 [manifest schema](manifest-schema.md)。

## 版本目录

- `<version>` 是 SemVer 2.0 版本号原文，如 `6.1.4`、`6.2.0-beta.1`；不带 `v` 前缀，不允许 build metadata（`+...`）。
- 版本由生成命令参数传入，不从配置读取。
- 每个版本目录是完整、自包含的快照：版本目录内的链接只指向本目录内文件。
- **不可变**：版本目录一经发布不再修改。生成器默认拒绝写入已存在的版本目录；只有显式强制重刷
  （如修复生成器缺陷）才允许整目录重写。文档内容修正进入下一个产品版本。
- **latest**：产品所有版本中 SemVer 优先级最高的正式版（不含预发布标识）；只有预发布版本时取最高的预发布版本。

## llms.txt 格式

库内所有 `llms.txt` 与 `llms-<lang>.txt` 严格遵循 [llms.txt 标准](https://llmstxt.org/)：

1. 首行是唯一的 H1；
2. 紧接一段 blockquote 摘要；
3. 若干正文段落（不含标题）；
4. 若干 H2 节，H2 节内只有 `- [标题](相对路径): 说明` 形式的链接列表，不使用 H3 及更深标题；
5. `## Optional` 节放可跳过的次要内容，必须是最后一个 H2。

生成标记在 llms.txt 中写为正文段落（不占用 blockquote）。所有链接都是相对路径。

### 版本索引（`<Product>/<version>/llms.txt`）

```md
# AtomUI Desktop 6.1.4

> AtomUI 桌面端控件库，基于 Avalonia 实现企业级设计语言。

生成产物：由源文档生成，不要手工编辑。修改内容请回到控件文档、源码 public surface、Token 类型或生成数据、Gallery ShowCase 或源码结构。

其他语言：[English](./llms-en.txt)

## Docs

- [全量文档](./llms-full-cn.txt): 全部控件的完整文档
- [精简文档](./llms-small-cn.txt): 每个控件的概述、包与命名空间、何时使用与公共 API

## 通用

- [Button](./controls/button/index-cn.md): 触发一个即时操作。

## 布局

- [Grid](./controls/grid/index-cn.md): 24 栅格布局系统。

## Optional

- [Button 语义结构](./controls/button/semantic-cn.md): Semantic Parts、模板部件、伪类与主题边界
- [语义聚合](./llms-semantic-cn.md): 全部控件的语义结构
- [控件文档规范](https://github.com/AtomUI/AtomUI/blob/main/docs/engineering/contributing/control-documentation-guidelines.md)
```

- H1：`<displayName> <version>`；blockquote：该语言的配置 `description`。
- 「其他语言」段落列出除本语言外的全部版本索引；只有一种语言时省略。
- 分类 H2 按 [LLMs 导出声明规范](../agent-docs/llms-exports.md) 的分类顺序，标题为标准内置的该语言分类标题；分类内按控件名序数排序。
  组件设置了分组时，该分组单独成为一个 H2，标题为 `<分类标题> · <分组标题>`，紧跟在所属分类之后，分组之间按分组 ID 序数排序；
  未分组组件留在分类 H2 中（P1 生成器仍按配置 `categories` 输出，迁移到 Agent 文档标准后改为本规则）。
- 控件链接说明为该语言的控件摘要；某控件不具备该语言时不出现在该语言索引中；没有控件的分类不输出。
- `## Optional` 依次列出：各控件语义文档、语义聚合、配置 `relatedDocs` 外链。
- 非默认语言的 `llms-<lang>.txt` 结构相同，链接指向对应语言文件，固定文案使用对应语言。

### 产品入口（`<Product>/llms.txt`、`<Product>/llms-<lang>.txt`）

产品入口是该产品的稳定地址，内容由 latest 版本的对应语言版本索引派生：

- H1 为 `<displayName>`（不含版本号）；正文增加「当前版本：`<latest>`」段落；
- 所有链接加上 `./<latest>/` 前缀，使入口无需跳转即可直接使用；
- `## Optional` 末尾追加历史版本链接：每个 `major.minor` 只列该系列最高的版本，按 SemVer 降序，
  不含 latest 自身，形如 `- [AtomUI Desktop 6.0.9](./6.0.9/llms.txt)`。
- 产品入口在每次生成后按产品目录下的实际版本整体重建。

### 库根索引（`<libraryRoot>/llms.txt`）

```md
# AtomUI LLMS

> AtomUI 生态各产品面向 LLM 的文档索引。

生成产物：由源文档生成，不要手工编辑。修改内容请回到控件文档、源码 public surface、Token 类型或生成数据、Gallery ShowCase 或源码结构。

## Products

- [AtomUI Desktop](./AtomUI.Desktop/llms.txt): AtomUI 桌面端控件库，基于 Avalonia 实现企业级设计语言。
- [AtomUI Mobile](./AtomUI.Mobile/llms.txt): AtomUI mobile control library.
```

- 产品按 `projectId` 序数排序；说明为各产品 latest 版本默认语言的 `description`。
- 库根索引靠扫描各产品 manifest 重建：重跑产品 A 不丢失产品 B 的条目。

## controls/<control>/index-<lang>.md

> 采用 [AtomUI Agent 文档标准](../agent-docs/overview.md) 后，组件页与语义页的章节契约由
> [生成页面模板](../agent-docs/page-template.md) 拥有，本节与下一节的章节表随之废止。

单控件完整文档。H2 章节顺序固定，章节 ID 与各语言标题：

| ID | `cn` | `en` |
| --- | --- | --- |
| `overview` | 概述 | Overview |
| `package` | 包与命名空间 | Package and Namespaces |
| `usage` | 何时使用 | When to Use |
| `api` | 公共 API | Public API |
| `events` | 事件与命令 | Events and Commands |
| `examples` | 使用示例 | Examples |
| `state` | 状态模型 | State Model |
| `theme` | 主题与 Design Token | Theme and Design Tokens |
| `aot` | AOT 与裁剪注意事项 | AOT and Trimming |
| `source` | 源码索引 | Source Index |
| `related` | 相关文档 | Related Docs |

文件结构为 `# <DisplayName>`、生成标记（blockquote）、上述 H2 章节。内容为空的章节仍输出标题与说明文字，
保证章节集合稳定。

## controls/<control>/semantic-<lang>.md

单控件语义文档。H2 章节标题在所有语言中均为英文：

| ID | 标题 |
| --- | --- |
| `semantic-parts` | Semantic Parts |
| `abstract-axaml` | Abstract AXAML Structure |
| `composition` | Composition Model |
| `template-parts` | Template Parts |
| `pseudo-classes` | Pseudo Classes |
| `state-flow` | State Flow |
| `theme-boundaries` | Theme and Token Boundaries |
| `customization` | Customization Boundaries |

文件结构为 `# <Control> 语义结构`（`en` 为 `# <Control> Semantic Structure`）、生成标记、上述 H2 章节。

`Composition Model` 必须包含两个层次：

1. **控件角色图**：按真实 `ControlTemplate` 的 XML 父子结构输出层级树（`ControlTheme` target 为角色入口，
   模板节点用 `ElementType#Name` 形式；每棵树内部保持真实包含关系）。
2. **协作节点表**：节点、类型、来源、生命周期 owner、影响的 public API、稳定性、Agent 使用边界 7 列。

稳定性取值：

| 值 | 说明 |
| --- | --- |
| `public` | 用户可直接使用和依赖的 public 控件、数据对象或 API |
| `template-stable` | 稳定 template part、ControlTheme key 或主题节点，可用于主题维护 |
| `internal-observable` | 内部协作对象，影响用户可观察行为；可用于理解结构，不应指导用户直接依赖 |
| `private` | 私有实现细节，默认不进入公开输出 |

公开输出中的 `Composition Model` 必须区分"可直接使用"和"只用于理解"，不得把 internal/private 节点描述成
用户可直接依赖的 public API。

## 聚合文件

| 文件 | 内容 |
| --- | --- |
| `llms-full-<lang>.txt` | 按索引顺序拼接全部具备该语言的控件 `index-<lang>.md` 全文 |
| `llms-small-<lang>.txt` | 按同样顺序，每个控件只保留 H1、摘要与 `overview`、`package`、`usage`、`api` 四个章节 |
| `llms-semantic-<lang>.md` | 按同样顺序拼接 `semantic-<lang>.md` 全文 |

聚合文件以 `# <displayName> <version>`、blockquote 描述与生成标记开头；每个控件片段前写来源行：

```text
Source: ./controls/<control>/index-<lang>.md
Source: ./controls/<control>/semantic-<lang>.md
```

## 生成标记

每个生成的 Markdown 与文本文件都必须包含该语言的生成标记：

| 语言 | 标记 |
| --- | --- |
| `cn` | 生成产物：由源文档生成，不要手工编辑。修改内容请回到控件文档、源码 public surface、Token 类型或生成数据、Gallery ShowCase 或源码结构。 |
| `en` | Generated file: produced from source documents, do not edit by hand. Change the control docs, public source surface, token types or generated data, Gallery ShowCase, or source structure instead. |

库根索引统一使用 `cn` 标记。

## 写入与清理边界

一次生成只写入一个产品的一个版本：

| 范围 | 行为 |
| --- | --- |
| `<Product>/<version>/` | 按本次生成结果写入；目录内不属于本次结果的生成形态文件（`llms*.txt`、`llms-*.md`、`manifest.json`、`controls/**`）作为 stale 删除 |
| `<Product>/` 下其他版本目录 | 绝不读写 |
| `<Product>/llms*.txt`、`<Product>/manifest.json` | 按产品目录下实际版本整体重建 |
| `<libraryRoot>/llms.txt`、`<libraryRoot>/manifest.json` | 按各产品 manifest 整体重建 |
| 其他产品目录、库内非生成文件（如 `README.md`、`LICENSE`、`.github/`） | 绝不触碰 |

## 生成内容校验

- 生成文件含生成标记；不含 `TODO`/`TBD` 占位整词。
- 所有 llms.txt 符合本文「llms.txt 格式」；所有相对链接的目标文件存在。链接校验只扫描生成索引：库根 `llms.txt`、
  当前产品的 `<Product>/llms*.txt`（产品级 manifest 存在时）与当前产品各已发布版本（版本级 manifest 存在）的
  `<Product>/<version>/llms*.txt`；库内其他 `llms*.txt`（如草稿、笔记、其他产品）不参与。
- 与已写入文件的比对均先做换行归一（LF），CRLF 检出的库同样校验通过。
- 版本目录内链接不越出版本目录；产品入口链接只指向 `./<version>/` 内文件或同级入口。
- 不含旧目录形态路径（`-[a-z][a-z]/(index|semantic)-...`）。
- manifest 中的哈希、字节数与章节和实际文件一致（见 [manifest schema](manifest-schema.md)）。
- 配置 `forbiddenPatterns` 声明的禁匹规则（`[标签, 正则]`，IgnoreCase）：生成内容命中即校验失败，
  诊断携带规则标签；Gallery 示例标题或 AXAML 命中则整例丢弃。未声明时不做禁匹检查。
