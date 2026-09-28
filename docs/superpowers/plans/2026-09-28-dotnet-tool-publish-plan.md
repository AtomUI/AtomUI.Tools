# dotnet tool 发布改造实施计划

日期：2026-09-28
决策（用户确认）：命令名 `atomui-llms-gen`；包 ID `AtomUI.Tools.LLMsGenerator`（项目随之改名）。

1. 项目重命名：`src/AtomUI.Docs.LLMsGenerator` → `src/AtomUI.Tools.LLMsGenerator`（csproj、目录、
   命名空间、InternalsVisibleTo、测试项目与 Fixture 路径、slnx 同步，git mv 保留历史）。
2. 打包配置：工具 csproj `IsPackable` + `PackAsTool` + `ToolCommandName` + 工具专属 Title/Description/
   图标/README/LICENSE 打包项；`PackageMetadata.props` 收敛为共享字段（Version 未设置时才落默认）；
   `Versions.props` 增 `LLMsGeneratorVersion` 按工具独立发版。
3. 资产：`LICENSE`（LGPL-3.0，同 AtomUI）、`resources/logo.png`、`README.nuget.md`（含安装/用法）。
4. `Program.cs` usage 文案改 `atomui-llms-gen`。
5. 文档同步：tools 导航表（项目路径 + dotnet tool 列）、生成器 overview（命令示例 + dotnet tool 发布节）。
6. 验证：`dotnet test` 全绿 → `dotnet pack -c Release` → 本地 `dotnet tool install --add-source` →
   `atomui-llms-gen generate` 跑 fixture → verify → uninstall。
