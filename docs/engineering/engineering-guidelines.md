# AtomUI.Tools 工程规范

本文定义 AtomUI.Tools 仓库的工程结构、构建系统、项目规范与协作约定。规范参照
[AtomUI](https://github.com/AtomUI/AtomUI) 仓库的 build 系统结构与工程规范裁剪而来，
保留其核心机制（分层 props/targets、中央包管理、集中产物目录、受影响验证），去掉组件库特有的部分
（主题资产、AOT 链接注册、Gallery、多包 NuGet 发布流水线）。

本文是本仓库工程规范的单一来源。规则变更时改本文，不在其他地方重复描述。

## 1. 项目定位

AtomUI.Tools 是服务 AtomUI 生态的辅助工具集仓库：

- 存放面向 AtomUI 开发者/贡献者的独立工具（CLI、生成器、诊断脚本等）。
- 工具之间保持独立：每个工具一个项目（或一组项目），可单独构建、测试、运行。
- 不存放 AtomUI 运行时组件代码；需要组件能力时通过 NuGet 引用 AtomUI 包。

## 2. 目录结构

```text
AtomUI.Tools/
├── AtomUI.Tools.slnx            # 解决方案文件
├── Directory.Build.props        # 薄壳，只 Import build/AtomUI.Tools.Repository.props
├── Directory.Build.targets      # 薄壳，只 Import build/AtomUI.Tools.Repository.targets
├── Directory.Packages.props     # 中央包版本管理（ManagePackageVersionsCentrally）
├── global.json                  # SDK 版本锁定
├── build/                       # 构建 props/targets，按职责拆分文件
├── src/                         # 各工具项目，每个工具一个目录
│   └── <ToolName>/
│       └── <ToolName>.csproj
├── tests/                       # 测试项目，与 src 项目一一对应
│   └── <ToolName>.Tests/
├── scripts/                     # 构建/发布/验证脚本
├── docs/                        # 文档（见 §9）
└── .artifacts/                  # 全部构建产物（gitignore，绝不入库）
```

规则：

1. **工具项目放 `src/`，测试放 `tests/`**，目录名与项目名一致。测试项目命名 `<ToolName>.Tests`。
2. **产物一律进 `.artifacts/`**，禁止在项目目录下散落 `bin/`、`obj/`、`TestResults/`。
3. **`build/` 只放 MSBuild props/targets**；可执行脚本放 `scripts/`，二者不混放。
4. 跨项目共享的库代码优先放独立类库项目（`src/<ToolName>.Shared` 或 `src/AtomUI.Tools.Common`），
   禁止用文件链接（linked file）在工具项目间复制代码。

## 3. 构建系统

沿用 AtomUI 的分层结构：`Directory.Build.props` / `Directory.Build.targets` 是薄壳，
所有实际配置在 `build/` 下按职责拆分，每个文件只管一件事。

### 3.1 build/ 文件职责

| 文件 | 职责 |
|---|---|
| `AtomUI.Tools.Repository.props` | 汇总导入下列 props；定义仓库级属性 |
| `AtomUI.Tools.Repository.targets` | 汇总导入下列 targets；测试结果清理等仓库级 target |
| `Versions.props` | 版本单一来源：`AtomUIToolsVersion`、`AvaloniaVersion` 等 |
| `ProjectDefaults.props` | 语言与编译默认值（Nullable、ImplicitUsings、LangVersion、WarningsAsErrors 等） |
| `OutputPaths.props` | 产物/中间产物/TestResults 全部重定向到 `.artifacts/` |
| `PackageMetadata.props` | NuGet 包元数据（仅对可打包项目生效） |

新增配置时先判断归属哪个文件；不属于任何现有职责时新建单一职责文件并加入导入链，不把配置堆进
`Directory.Build.props`。

### 3.2 关键约定

- **中央包管理**：所有 `PackageReference` 不写 `Version`，版本统一在 `Directory.Packages.props`
  的 `PackageVersion` 中声明。禁止在 csproj 中绕过中央版本。
- **SDK 锁定**：`global.json` 锁定 .NET SDK 版本（`rollForward: latestFeature`），CI 用
  `setup-dotnet` 的 `global-json-file` 对齐。
- **语言默认**：`Nullable=enable`、`ImplicitUsings=enable`、`LangVersion=latest`、
  `WarningsAsErrors=Nullable`。新代码不得引入 nullable 警告。
- **目标框架**：工具项目以 `net10.0` 为唯一开发目标框架（`AtomUIDevelopTargetFramework` 风格的
  属性集中定义）。工具是内部生产力程序，不做 `net8.0` 多目标；确需对外分发的工具再讨论。
- **产物路径**：由 `OutputPaths.props` 统一控制——`OutputPath` → `.artifacts/bin/$(Configuration)`，
  `BaseIntermediateOutputPath` → `.artifacts/<ProjectName>/obj`，`PackageOutputPath` →
  `.artifacts/Nuget/$(Configuration)`。项目文件中不得自行设置这些属性。
- **测试结果**：测试项目的 `VSTestResultsDirectory` 指向 `.artifacts/TestResults/<ProjectName>`，
  每次运行前自动清理（照搬 AtomUI 的 `AtomUICleanTestResultsBeforeRun` / `AfterRun` target）。
  禁止收集持久化 VSTest dump（照搬 `AtomUIRejectPersistentVSTestDumps` target）。
- **测试项目识别**：路径含 `test` 且项目名以 `.Tests` 或 `.TestBase` 结尾 → `IsTestProject=true`，
  自动套用测试相关配置。

### 3.3 csproj 形态

项目文件保持最小化：仓库级默认不重复声明。典型工具项目：

```xml
<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
        <OutputType>Exe</OutputType>
        <TargetFramework>$(AtomUIToolsTargetFramework)</TargetFramework>
        <RootNamespace>AtomUI.Tools.<ToolName></RootNamespace>
        <IsPackable>false</IsPackable>
    </PropertyGroup>
</Project>
```

典型测试项目（xUnit v3 + Shouldly，与 AtomUI 测试栈一致）：

```xml
<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
        <TargetFramework>$(AtomUIToolsTargetFramework)</TargetFramework>
        <RootNamespace>AtomUI.Tools.<ToolName>.Tests</RootNamespace>
        <IsPackable>false</IsPackable>
    </PropertyGroup>
    <ItemGroup>
        <PackageReference Include="Microsoft.NET.Test.Sdk" />
        <PackageReference Include="Shouldly" />
        <PackageReference Include="xunit.v3" />
        <PackageReference Include="xunit.runner.visualstudio" PrivateAssets="all" />
    </ItemGroup>
    <ItemGroup>
        <ProjectReference Include="../../src/<ToolName>/<ToolName>.csproj" />
    </ItemGroup>
</Project>
```

规则：

1. `Nullable`、`LangVersion`、`ImplicitUsings` 等仓库默认**不写**在 csproj 里。
2. `IsPackable`：工具与测试项目一律 `false`；仅当工具需要以 dotnet tool / NuGet 包形式分发时
   才允许 `true` 并补齐 `PackageMetadata`（包 id、README、LICENSE 随包）。
3. `InternalsVisibleTo` 只指向对应 `.Tests` 项目，不横向开放。

## 4. 命名与代码风格

统一使用 AtomUI 的 `.editorconfig`（直接复制 AtomUI 根目录 `.editorconfig`），要点：

| 目标 | 风格 |
|---|---|
| 局部变量、参数 | `camelCase` |
| 私有实例字段 | `_camelCase` |
| 私有可变静态字段 | `s_camelCase` |
| 私有静态只读 / const 字段 | `PascalCase` |
| 公开成员与类型 | `PascalCase`，接口 `I` 前缀 |

其他约定：

- 换行 LF，文件末尾空行（`.editorconfig` 强制）。
- 命名空间根为 `AtomUI.Tools.<ToolName>`。
- 遵循 AOT 友好习惯（不做运行时反射发射）；工具若用到 trim/AOT 分析器，按需在 build targets 中启用。

## 5. 测试

1. **测试栈统一**：xUnit v3 + Shouldly + Microsoft.NET.Test.Sdk；mock 用 NSubstitute（如需要）。
   版本全部走中央包管理。
2. **每个工具至少有对应 `<ToolName>.Tests` 项目**，覆盖核心逻辑（解析、转换、输出格式等）。
3. 命令行入口层（参数解析、退出码）应有测试；纯 I/O 适配层可薄。
4. 测试结果输出到 `.artifacts/TestResults/<ProjectName>`，由仓库 targets 自动清理，测试不写入
   项目目录。
5. 默认验证命令（受影响验证见 §7）：

```bash
dotnet test tests/<ToolName>.Tests/<ToolName>.Tests.csproj --framework net10.0
```

## 6. 脚本

- `scripts/` 放构建、打包、验证脚本；PowerShell 用 `.ps1`（`Set-StrictMode -Version Latest`、
  `$ErrorActionPreference = "Stop"`，照搬 AtomUI 脚本风格），shell 用 `.sh`（`set -euo pipefail`）。
- 脚本内部调用 `dotnet` 必须检查 `$LASTEXITCODE`/退出码，失败即终止。
- 脚本输出目录一律落 `.artifacts/` 下。

## 7. 验证与 CI

参照 AtomUI 的 `verify-affected` 模式：

1. **PR 门禁**：GitHub Actions 在 PR 上执行受影响验证——按 diff 找出受影响的项目与测试，
   只跑相关测试并输出影响报告；`workflow_dispatch` 可手动跑全量。
2. **并发控制**：workflow 级 `concurrency` 按 PR 号/ref 分组，`cancel-in-progress: true`。
3. **最小权限**：`permissions: contents: read`。
4. **SDK 对齐**：`actions/setup-dotnet@v5` + `global-json-file: global.json`。
5. **证据留存**：验证结果 JSON 作为 artifact 上传（`retention-days: 14`）。
6. 本地验证优先用受影响验证脚本（`scripts/verification/`），全量回归显式执行。

CI 细节以 `docs/engineering/workflows/affected-verification.md`（待建）为准，本文只定原则。

## 8. Git 与提交约定

1. **分支模型**：长期分支 `main` 与 `release/*`（如 `release/1.0`）；特性分支完成后经用户审查合入。
2. **未经明确指令不得提交**：完成任务后先交用户审查；禁止自行 commit / amend / rebase。
3. 提交信息可用 commit-msg 流程预先准备草稿；一次提交只含审查范围内的改动。
4. `.idea/`、`.artifacts/`、`bin/`、`obj/`、`TestResults/` 一律不入库（`.gitignore` 维护）。
5. 验收截图、录屏、视觉基线图**不入库**（全局视觉验收约束）。

## 9. 文档规范

沿用 AtomUI 的文档结构规范（完整规范见 AtomUI `docs/engineering/contributing/documentation-structure-guidelines.md`）：

1. **入口文件命名 `overview.md`**：`docs/` 及每个文档目录的入口统一叫 `overview.md`，不用 `index.md`。
   `index.md` 名称只保留给工具生成物的输出契约（LLMS 生成物的 `index-<lang>.md`），不得手工改名。
2. **单一来源（事实所有权）**：一个稳定事实只有一份正式文档拥有，其他文档链接引用不复述。跨目录重复时保留
   层级更高、读者更广的一份。
3. **拆分标准**：单文件超过约 400 行、或同时定义两个以上可独立演进的契约、或服务两类以上读者时，按职责拆成
   同目录多个文件（按职责命名，不按章节序号），`overview.md` 只留定位、边界和导航表，且导航表必须列出同目录
   全部子文档及所有权。
4. **过程记录与正式文档分离**：`docs/developments/` 只存设计过程与实施计划，不参与正式文档导航和事实所有权判断；
   工具实现设计落 `docs/tools/<tool>/`，版本化协议契约落 `docs/reference/`，工程规则落 `docs/engineering/`；
   正式文档不得依赖 `developments/` 才能成立。
5. **链接规范**：目录之间用相对路径指向具体文件（指向入口写完整 `overview.md`），不指向目录。
6. **变更检查**：文档结构调整后确认所有相对链接可解析、目录树示意与实际布局一致、`git diff --check` 通过。
7. 文档语言：中文为主，术语（项目名、MSBuild 属性、命令）保留英文原文。

当前目录结构：

```text
docs/
├── overview.md                          # 文档总入口与事实所有权表
├── engineering/
│   ├── overview.md                      # 工程文档导航
│   └── engineering-guidelines.md        # 本文
├── tools/
│   ├── overview.md                      # 工具设计导航
│   ├── architecture.md                  # Agent 文档工具链架构：阶段、产物、分层、扩展点、跨工具不变量
│   ├── agent-knowledge/
│   │   └── overview.md                  # Agent 知识抽取：工具侧加载与抽取、主题识别、插件、产品接入
│   └── llms-generator/
│       ├── overview.md                  # 定位、命令、模块、流程、测试、维护不变量
│       └── publishing.md                # 发布流水线（可复用 workflow、Gitee 镜像）
├── reference/
│   ├── overview.md                      # 协议导航
│   ├── agent-docs/
│   │   ├── overview.md                  # AtomUI Agent 文档标准入口
│   │   ├── collaboration.md             # 三方分工与交互规范（含架构图）
│   │   ├── conformance.md               # 总则、标准版本与合规等级 L1–L3
│   │   ├── knowledge-model.md           # 知识模型 K1–K28（标准核心）
│   │   ├── llms-exports.md              # LLMs 导出声明规范（Properties/LLMsExports.cs）
│   │   ├── theme-contract.md            # 主题知识契约：角色映射、Token 快照入口
│   │   ├── code-conventions.md          # 代码侧约定与 Analyzer 规则
│   │   ├── bundle-schema.md             # 产品知识包 schema（bundle.json）
│   │   ├── knowledge-schema.md          # 知识清单 schema
│   │   ├── narrative-contract.md        # 叙述文档、译文、示例工程契约
│   │   ├── page-template.md             # 生成页面模板（含 Button 示例）
│   │   └── validation.md                # 校验与验收评测
│   └── llms/
│       ├── overview.md                  # Agent 文档库协议入口
│       ├── config-schema.md             # llms.config.json schema 与可见性
│       ├── source-contract.md           # 源文档树契约
│       ├── repository-layout.md         # Agent 文档库布局与生成物契约
│       ├── manifest-schema.md           # 三级 manifest schema
│       └── consumer-contract.md         # Cli / MCP / 官网消费契约
└── developments/                         # 设计与实施过程记录（specs/、plans/）
```

## 10. 发布（如适用）

只有需要对外分发的工具（dotnet tool / NuGet 包）才涉及：

1. 版本号唯一来源 `build/Versions.props` 的 `AtomUIToolsVersion`。
2. 打包脚本放 `scripts/`（参照 AtomUI `BuildNuGetPackages.ps1` 形态），包输出到
   `.artifacts/Nuget/$(Configuration)`。
3. 发布走 GitHub Actions `workflow_dispatch` 手动触发，输入目标 ref 与是否发布；发布到 nuget.org
   需显式开关确认。
4. 若某工具以 CLI 形式分发，优先 `dotnet tool` 打包（`PackAsTool`），包元数据在
   `PackageMetadata.props` 补齐。

## 11. 新增工具的落地清单

1. `src/<ToolName>/` 建项目，csproj 按 §3.3 模板，不写仓库默认属性。
2. `tests/<ToolName>.Tests/` 建测试项目（TDD：先写失败测试）。
3. 包引用只写 `PackageReference Include="..."`，新依赖版本加进 `Directory.Packages.props`。
4. 需要新构建配置时按 §3.1 归属到 build/ 文件，不散落 csproj。
5. 文档：工具用法写进 `docs/`（入口 `overview.md` 规则）。
6. 验证：`dotnet build` + `dotnet test` 全绿后交用户审查；未经指令不提交。

## 12. 与 AtomUI 仓库规范的差异说明

本仓库是工具集，不是组件库，以下 AtomUI 机制**有意不引入**，后续如出现对应需求再按需补：

| AtomUI 机制 | 本仓库 |
|---|---|
| 主题资产 / ControlTheme / Semantic Part 约束 | 不适用（无 UI 控件） |
| AOT 链接注册、LinkedRegistration 生成器 | 不适用 |
| Gallery / Showcase 与视觉验收入口 | 不适用（无 Gallery；如工具带 UI 再引入） |
| 多目标 `net8.0;net10.0`、包 ApiCompat 基线校验 | 暂不启用（工具单目标 `net10.0`） |
| 语言包 / Localization 流水线 | 不适用 |
