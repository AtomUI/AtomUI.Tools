# 消费契约

本文定义 AtomUI.Cli（含 `doc` 等知识查询命令与 MCP）、官网及其他程序读取 LLMS 库的规则。
消费方只依赖 [manifest schema](manifest-schema.md) 与 [LLMS 库布局](repository-layout.md)，不访问源产品仓库。

## 镜像

库内容在各镜像一致。消费方维护有序的 raw base 列表，文件地址为 `base + manifest 中的相对路径`：

| 镜像 | raw base |
| --- | --- |
| GitHub（主仓） | `https://raw.githubusercontent.com/AtomUI/AtomUI.LLMs/main/` |
| Gitee（镜像） | `https://gitee.com/AtomUI/AtomUI.LLMs/raw/main/` |

- base 顺序可由消费方配置（如中国大陆网络优先 Gitee）；一次请求失败（网络错误、5xx、超时）时按顺序尝试下一个 base。
- 同一次查询内，读到 manifest 的镜像也用于读取该 manifest 引用的文件，避免镜像同步间隙内读到不一致的内容。
- 本地 clone 的库根同样可作为 base（文件系统路径）。

## 发现流程

```text
<base>manifest.json                  库级：产品列表与 latest
  └─ <Product>/manifest.json         产品级：版本列表
       └─ <Product>/<version>/manifest.json   版本级：语言、控件、文件
            └─ controls/<control>/index-<lang>.md 等正文
```

## 版本解析

给定产品与目标版本 `T`：

1. 产品级 `versions` 中存在与 `T` 完全相同的版本 → 使用该版本；
2. 否则取与 `T` 同 `major.minor`、SemVer 优先级不高于 `T` 的最高正式版 → 使用该版本，并在输出中注明
   「请求 `T`，实际使用 `<resolved>`」；
3. 否则失败，诊断列出该产品同 `major` 的可用版本（无则列出 latest）。

未指定目标版本时使用产品级 `latest`。

## 语言回退

给定控件与请求语言 `L`：

1. 控件 `docs` 含 `L` → 使用 `L`；
2. 否则使用版本级 `defaultLanguage`，并在输出中注明语言已回退。

## 缓存

- 版本目录不可变：版本级 manifest 及其引用的文件可按「产品 + 版本 + 路径」长期缓存。
- 读取缓存文件时用 manifest 的 `sha256` 校验；不一致（版本被强制重刷或缓存损坏）时丢弃该版本全部缓存并重新拉取。
- 库级与产品级 manifest 会随新版本发布而变化，必须设置有效期或每次查询重新验证（如 HTTP `ETag`）。

## 章节检索

- 按 H2 标题切分正文，按 manifest `sections[].id` 定位章节；`id` 与语言无关，`title` 随语言变化。
- 精简上下文场景优先使用 `llms-small-<lang>.txt`；需要全量上下文时使用 `llms-full-<lang>.txt`。
- 控件简介使用 `docs.<lang>.summary`，不从正文截取。

## 官网

官网以库根为站点路径根静态部署：`/llms.txt` 为库根索引，`/<Product>/llms.txt` 为产品入口。
库内全部链接为相对路径，部署后无需改写。
