# AtomUI LLMS Generator

`atomui-llms-gen` 是服务 AtomUI 生态的确定性 LLMS 文档生成器（dotnet tool）：读取任意生态项目已维护好的
源文档、Gallery 示例和源码索引，生成面向 AI 编程工具消费的 `llms.txt` / `index-*` / `semantic-*` 文件，
写入共用的、带版本的 LLMS 库。生成物按产品与版本分目录，多产品、多版本共存互不覆盖。

## 安装

```bash
dotnet tool install --global AtomUI.Tools.LLMsGenerator
```

在仓库内以本地工具锁定版本：

```bash
dotnet new tool-manifest
dotnet tool install AtomUI.Tools.LLMsGenerator
dotnet tool restore
```

## 使用

```bash
atomui-llms-gen generate <sourceRoot> <libraryRoot> --product-version <semver> [--source-commit <sha>] [--force] [--config <path>]
atomui-llms-gen verify   <sourceRoot> <libraryRoot> --product-version <semver> [--source-commit <sha>] [--config <path>]
```

| 参数 | 说明 |
| --- | --- |
| `command` | `generate` 写入一个产品版本并重建产品级与库级入口；`verify` 在内存重新生成并与库比对，不修改文件 |
| `sourceRoot` | 源产品根目录（含控件文档树、Gallery、源码） |
| `libraryRoot` | 共用的 LLMS 库目录；不存在时 `generate` 自动创建 |
| `--product-version` | 必填；产品版本，SemVer 2.0，不带 `v` 前缀、不含 build metadata，决定版本目录名 |
| `--source-commit` | 可选；写入版本级 manifest。`generate` 未传入时读取 `sourceRoot` 的 git `HEAD`，读取失败则省略；`verify` 未传入时沿用库中该版本 manifest 已记录的 `sourceCommit`（未记录则视为省略） |
| `--force` | 仅 `generate`；允许整目录重写已发布的版本目录（默认拒绝） |
| `--config` | 配置文件相对 `sourceRoot` 的路径，默认 `docs/AI/generated/llms.config.json` |

退出码：0 成功；1 参数错误、配置错误或校验失败（诊断输出到 stderr）。

## 产物结构

```text
<libraryRoot>/
├── llms.txt                  # 库根索引
├── manifest.json             # 库级 manifest
└── <Product>/
    ├── llms.txt              # 产品入口（指向 latest 版本）
    ├── manifest.json         # 产品级 manifest
    └── <version>/
        ├── llms.txt          # 版本索引
        ├── llms-full-<lang>.txt / llms-small-<lang>.txt / llms-semantic-<lang>.md
        ├── manifest.json     # 版本级 manifest
        └── controls/<control>/{index,semantic}-<lang>.md
```

已发布的版本目录不可变；多个产品与多个版本共存于同一库，互不覆盖。完整布局与各层格式见
[LLMS 库布局](https://github.com/AtomUI/AtomUI.Tools/blob/main/docs/reference/llms/repository-layout.md)。

源项目通过 `llms.config.json`（schemaVersion 1）声明文档树位置、语言与可见性；协议契约见
[AtomUI.Tools 仓库](https://github.com/AtomUI/AtomUI.Tools)的 `docs/reference/llms/` 目录。

## 要求

- .NET SDK 10（工具目标框架 net10.0）。

## 许可

LGPL-3.0，见包内 `LICENSE`。
