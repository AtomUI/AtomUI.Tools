# AtomUI LLMS Generator

`atomui-llms-gen` 是服务 AtomUI 生态的确定性 LLMS 文档生成器（dotnet tool）：读取任意生态项目已维护好的
源文档、Gallery 示例和源码索引，生成面向 AI 编程工具消费的 `llms.txt` / `index-*` / `semantic-*` 文件，
写入专门的 LLMS 库。生成物布局与各项目的 `projectId` 子目录隔离，多项目共存互不覆盖。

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
atomui-llms-gen generate <sourceRoot> <targetRoot> [--config <relative-config-path>]
atomui-llms-gen verify   <sourceRoot> <targetRoot> [--config <relative-config-path>]
```

| 参数 | 说明 |
| --- | --- |
| `command` | `generate` 写入生成物并重建库级索引；`verify` 在内存重新生成并与目标库比对，不修改文件 |
| `sourceRoot` | 源项目根目录（含控件文档树、Gallery、源码） |
| `targetRoot` | 目标 LLMS 库目录；不存在时自动创建 |
| `--config` | 配置文件相对 `sourceRoot` 的路径，默认 `docs/AI/generated/llms.config.json` |

退出码：0 成功；1 参数错误、配置错误或校验失败（诊断输出到 stderr）。

源项目通过 `llms.config.json`（schemaVersion 2）声明文档树位置、语言与可见性；协议契约见
[AtomUI.Tools 仓库](https://github.com/AtomUI/AtomUI.Tools)的 `docs/reference/llms/` 目录。

## 要求

- .NET SDK 10（工具目标框架 net10.0）。

## 许可

LGPL-3.0，见包内 `LICENSE`。
