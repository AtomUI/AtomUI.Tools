# LLMS 库布局

LLMS 库是存放生成物的专门目录（目标库），与源项目分离。库布局是 AI 消费工具的稳定契约。
生成命令把生成物写入库；库的 git/版本化由使用方自理，协议不管理库的生命周期。

## 目标库结构

每个项目占用 `projectId` 子目录；项目目录内部布局与 AtomUI OSS 现行产物 `docs/AI/generated/llms/` 同构，
泛化点只有语言后缀与标题参数化。多项目互不覆盖：

```text
<targetRoot>/
├── llms.txt                      # 库级聚合索引
└── <projectId>/                  # 如 AtomUI.Desktop、AtomUI.Tools.Fake
    ├── llms.txt                  # 项目索引
    ├── llms-full-<lang>.txt      # 全量聚合
    ├── llms-semantic-<lang>.md   # 语义聚合
    └── controls/
        └── <control>/
            ├── index-<lang>.md
            └── semantic-<lang>.md
```

- `<projectId>` 由配置 `projectId` sanitize 为文件系统安全名；生态内 projectId 应当唯一（协议不检测冲突）。
- `<lang>` = 配置 `defaultLanguage`（中文项目为 `cn`）。
- 控件名目录不包含语言后缀。

每个生成文件必须包含生成标记：

```md
> 生成产物：由源文档生成，不要手工编辑。修改内容请回到控件文档、源码 public surface、Token 类型或生成数据、Gallery ShowCase 或源码结构。
```

## controls/<control>/index-<lang>.md

单控件完整文档结构：

```text
# <Control>
概述
包与命名空间
何时使用
公共 API
事件与命令
使用示例
状态模型
主题与 Design Token
AOT 与裁剪注意事项
源码索引
相关文档
```

## controls/<control>/semantic-<lang>.md

单控件语义文档结构：

```text
# <Control> 语义结构
Semantic Parts
Abstract AXAML Structure
Composition Model
Template Parts
Pseudo Classes
State Flow
Theme and Token Boundaries
Customization Boundaries
```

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

## 项目索引（<projectId>/llms.txt）

内部结构与 AtomUI OSS 基准产物逐节一致：

```text
# <标题，config.displayName + LLMS>
> 生成产物：……（生成标记）
## Navigation links
- [Full <LANG>](./llms-full-<lang>.txt)
- [Semantic <LANG>](./llms-semantic-<lang>.md)
- <relatedDocs 声明的外链，缺省不输出>
## Control Docs (<LANG>)
### <category>            ← 按配置 categoryOrder 分组
- [<DisplayName>](./controls/<control>/index-<lang>.md)
## Semantic (<LANG>)
### <category>
- [<DisplayName>](./controls/<control>/semantic-<lang>.md)
## Source Docs
- <DisplayName>: `<sourceOverviewRelativePath>`
```

Navigation links 只输出 `relatedDocs` 声明的外链（绝对 URL 或调用方约定路径），**不输出**指向源文档树的
相对链接（如 `../engineering/...`）——生成物进入目标库后源文档树相对路径是死链。

## 聚合文件

`llms-full-<lang>.txt` 按分类顺序聚合所有可见控件的 `index-<lang>.md`；
`llms-semantic-<lang>.md` 按同样顺序聚合 `semantic-<lang>.md`。聚合片段必须包含来源路径：

```text
Source: ./controls/<control>/index-<lang>.md
Source: ./controls/<control>/semantic-<lang>.md
```

## 库级索引（<targetRoot>/llms.txt）

库级导航列出库内**实际存在的**各项目 `./<projectId>/llms.txt` 入口。索引靠扫描目标库现有项目生成，
天然支持增量：项目 A 重跑不丢项目 B 的条目。校验时核对库级索引与扫描结果一致。

## 生成物清理边界

生成的 stale 清理**只限** `<targetRoot>/<projectId>/` 下本项目生成文件（`llms.txt`、`llms-full-*`、
`llms-semantic-*`、`controls/**`），绝不触碰其他项目子目录；库级索引整体重写。

生成内容校验规则：

- 生成文件含生成标记；不含旧目录形态路径（`components/`、`-[a-z][a-z]/(index|semantic)-...`）；
  不含 `TODO`/`TBD` 占位整词；不含外部项目名。
