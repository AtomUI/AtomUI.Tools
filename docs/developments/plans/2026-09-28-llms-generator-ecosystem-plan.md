# LLMsGenerator 生态泛化实施计划

日期：2026-09-28
依据：[设计 spec](../specs/2026-09-28-llms-generator-ecosystem-design.md)（已批准）；正式契约：
[LLMS 文档协议](../../reference/llms/overview.md)、[LLMS 文档生成器](../specs/2026-12-05-p1-generator-archive.md)。

## 步骤

1. **Config**：`LLMsGeneratorConfig` 新增 `DefaultPackage`/`DefaultNamespace`/`DefaultAxamlNamespace`/`RelatedDocs`；
   Reader 接受 schemaVersion 1|2；v1 填缺省（AtomUI.Desktop.Controls 等，`outputRoot` 忽略并 stderr 告警）；
   v2 Require 三个 default 字段。
2. **Catalog**：`ControlDocumentInfo` 增 `ProjectId`/`Language`；`Discover` 输出路径改为
   `<projectId>/controls/<control>/index-<lang>.md`（projectId sanitize）。
3. **Reader**：`ControlDocReader.Read/ReadAll` 接收 config；导出来源表检查用 `index-{language}.md`；
   包名/命名空间/AXAML 命名空间兜底改 config 默认值；model 增 `ProjectId`/`Language`。
4. **Writers**：IndexWriter 标题/导航/relatedDocs/语言参数化；AggregateWriter 相对路径基准 = 项目子目录；
   ControlWriter 语义链接语言化；DocumentationWriter 路径前缀 = `<projectId>/`、`WriteFiles(targetRoot, files, projectId)`、
   prune 只限项目子目录；新增 `LLMsRepositoryIndexWriter`（库级索引，扫描重建）。
5. **Verification**：ValidateSource 路径断言用 ProjectId/Language；`VerifyGeneratedFiles(targetRoot, files, projectId)`；
   新增库级索引校验。
6. **Program**：CLI 改 `<command> <sourceRoot> <targetRoot> [--config]`；generate 末尾写库级索引并跑输出校验。
7. **Fixture**：fake-repository 配置迁 v2；新增 fake-mobile-repository（en、单控件）。
8. **测试**：路径断言全面更新；新增 v1 兼容、en 项目、双项目共库隔离、库级索引、CLI 参数/Main 集成、
   metadata 缺失时 config 兜底测试。
9. **验证**：`dotnet build` + `dotnet test` 全绿；基准对齐断言通过。

## 验证命令

```bash
dotnet test tests/AtomUI.Docs.LLMsGenerator.Tests/AtomUI.Docs.LLMsGenerator.Tests.csproj --framework net10.0
```
