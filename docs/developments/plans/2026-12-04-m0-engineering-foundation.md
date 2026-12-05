# M0 工程地基实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 仓库具备受影响验证、CI、打包脚本，`AtomUI.Tools.Agent.Knowledge` 的 net10.0 目标 AOT/裁剪兼容并有 AOT 冒烟验证。

**Architecture:** 受影响验证照搬 AtomUI 的模式：Python 入口 `scripts/verification/test.py` + 纯函数规划器（可单测），
按 diff 选出受影响的测试项目运行并写 JSON 报告；CI 只调用该入口。打包脚本照搬 AtomUI `BuildNuGetPackages.ps1` 形态。
Knowledge 包在 net10.0 目标打开 `IsAotCompatible`，另建一个不属于测试套件的 AOT 冒烟控制台程序在 CI 中 `PublishAot`。

**Tech Stack:** .NET SDK 10.0.300（`global.json`）、Python 3（标准库 + `unittest`）、PowerShell 7、GitHub Actions。

**Spec:** `docs/engineering/engineering-guidelines.md` §5–§7、§10；路线图 `docs/developments/plans/2026-12-04-agent-docs-roadmap.md`（M0）。

## Global Constraints

- 执行期间不做任何写 git 的操作；全部任务完成后交用户审查。每个任务以「构建 0 警告 + 相关测试全绿」收尾。
- 脚本输出一律落 `.artifacts/` 下；脚本调用 `dotnet` 必须检查退出码，失败即终止（工程规范 §6）。
- CI：`permissions: contents: read`；`concurrency` 按 PR 号或 ref 分组且 `cancel-in-progress: true`；`actions/setup-dotnet@v5` +
  `global-json-file: global.json`；验证报告作为 artifact 上传，`retention-days: 14`（工程规范 §7）。
- 测试命令统一 `dotnet test <csproj> --framework net10.0`；测试结果由仓库 targets 写到 `.artifacts/TestResults/<ProjectName>`。
- 不新增 NuGet 依赖。

## Review Focus

- 只改了 `docs/` 或根目录 `*.md` 的 PR：规划器给出空作用域，`run` 不调用 `dotnet`、退出码 0 → Task 2 测试 `test_docs_only_change_selects_nothing`。
- 改了 `build/*.props`、`Directory.*.props/targets`、`global.json` 或 `AtomUI.Tools.slnx`：必须升级为全量 → Task 2 测试 `test_build_infrastructure_change_selects_full`。
- 改了一个被多个测试项目间接引用的 `src` 项目（如 Knowledge 被 SourceGeneration 引用，SourceGeneration.Tests 引用 SourceGeneration）：传递闭包内的测试项目都要选中 → Task 2 测试 `test_transitive_project_reference_selects_dependent_tests`。
- 删除或重命名了一个项目目录：规划器不能因 csproj 不存在而崩溃，按全量处理 → Task 2 测试 `test_deleted_project_selects_full`。
- 本地工作区的已暂存、未暂存和未跟踪改动均进入验证范围。Task 2 的 `test_worktree_changes_are_included` 覆盖四类来源：`git diff base...HEAD`、`git diff --cached HEAD`、`git diff`、`git ls-files --others --exclude-standard`。
- 仅改动 AOT 冒烟项目也必须发布并运行该程序。Task 3 的触发验收覆盖 Knowledge 源码、仅 AOT 冒烟项目、全量验证及纯文档四种场景。

---

### Task 1: Knowledge 包 AOT/裁剪兼容与冒烟程序

**Files:**
- Modify: `src/AtomUI.Tools.Agent.Knowledge/AtomUI.Tools.Agent.Knowledge.csproj`
- Create: `tests/AtomUI.Tools.Agent.Knowledge.AotSmoke/AtomUI.Tools.Agent.Knowledge.AotSmoke.csproj`
- Create: `tests/AtomUI.Tools.Agent.Knowledge.AotSmoke/Program.cs`
- Modify: `AtomUI.Tools.slnx`（加入冒烟项目）

**Interfaces:**
- Consumes: `KnowledgeJsonReader.Read(string json) -> KnowledgeDocument`、`KnowledgeJsonWriter.Write(KnowledgeDocument) -> string`（现有）。
- Produces: 冒烟程序退出码契约：0 = 往返一致；1 = 不一致或异常（stderr 输出原因）。Task 3 的 CI job 依赖此契约。

- [x] **Step 1: 在 Knowledge csproj 中为 net10.0 目标打开 AOT 兼容**

```xml
<PropertyGroup Condition="'$(TargetFramework)' == 'net10.0'">
    <IsAotCompatible>true</IsAotCompatible>
</PropertyGroup>
```

- [x] **Step 2: 构建并确认 trim/AOT 分析器无警告**

Run: `dotnet build src/AtomUI.Tools.Agent.Knowledge/AtomUI.Tools.Agent.Knowledge.csproj -c Release -warnaserror`
Expected: `Build succeeded`，0 warnings。有 IL2xxx/IL3xxx 警告时修正读取器（不得用 `UnconditionalSuppressMessage` 掩盖）。

- [x] **Step 3: 创建冒烟项目**

csproj：`OutputType=Exe`、`TargetFramework=$(AtomUIToolsTargetFramework)`、`PublishAot=true`、`IsPackable=false`、
`InvariantGlobalization=true`，引用 Knowledge 项目。项目名不以 `.Tests` 结尾，因此不会被仓库识别为测试项目。
`Program.cs`：内联一份最小知识清单 JSON（与 `KnowledgeJsonTests.SampleDocument` 等价），`Read` 后 `Write`，与输入逐字节比较。

- [x] **Step 4: AOT 发布并运行**

Run: `dotnet publish tests/AtomUI.Tools.Agent.Knowledge.AotSmoke -c Release -r osx-arm64 -o .artifacts/aot-smoke && .artifacts/aot-smoke/AtomUI.Tools.Agent.Knowledge.AotSmoke`
（Linux 用 `-r linux-x64`）
Expected: 发布 0 个 AOT/trim 警告；程序退出码 0。

- [x] **Step 5: 全量回归 Knowledge 与 SourceGeneration 测试**

Run: `dotnet test tests/AtomUI.Tools.Agent.Knowledge.Tests/AtomUI.Tools.Agent.Knowledge.Tests.csproj --framework net10.0 && dotnet test tests/AtomUI.Tools.Agent.SourceGeneration.Tests/AtomUI.Tools.Agent.SourceGeneration.Tests.csproj --framework net10.0`
Expected: 全绿。

**2026-12-05 状态：** 与 M1 合批完成本地 AOT 前置验收。仅 Task 1，其他 M0 任务按各自证据验收。见 [M1 执行与验收](2026-12-04-m1-knowledge-model-alignment.md#2026-12-05-执行与验收)。

### Task 2: 受影响验证规划器与入口

**Files:**
- Create: `scripts/verification/test.py`
- Create: `scripts/verification/affected/__init__.py`
- Create: `scripts/verification/affected/repository.py`
- Create: `scripts/verification/affected/planner.py`
- Create: `scripts/verification/affected/runner.py`
- Test: `scripts/verification/tests/test_planner.py`、`scripts/verification/tests/test_cli.py`

**Interfaces:**
- Produces（`planner.py`）：
  - `classify(path: str) -> Change`，`Change` 为 `NamedTuple(kind: Literal["ignore","full","source","test"], project: str | None)`。
  - `load_graph(root: Path) -> ProjectGraph`，`ProjectGraph` 含 `sources: set[str]`、`tests: set[str]`、`references: dict[str, set[str]]`（项目名 → 直接引用的项目名，取自 `<ProjectReference Include>` 的文件名去扩展名）。
  - `plan(changes: list[str], graph: ProjectGraph, full: bool = False) -> Plan`，`Plan` 为 `NamedTuple(scope: Literal["none","affected","full"], changes: list[str], tests: list[str])`，`tests` 按序数排序。
- Produces（`repository.py`）：`changed_files(root: Path, base: str | None) -> list[str]`（相对路径、`/` 分隔、去重排序）。
- Produces（`runner.py`）：`run(plan: Plan, root: Path, report: Path) -> int`，逐个 `dotnet test tests/<T>/<T>.csproj --framework net10.0`，返回 0 或首个非零退出码。
- Produces（`test.py` CLI）：`python3 scripts/verification/test.py plan|run [--base <ref>] [--scope full]`；报告路径 `.artifacts/verification/report.json`。

分类规则（`classify`）：
| 路径 | 结果 |
| --- | --- |
| `docs/**`、根目录 `*.md`、`LICENSE`、`resources/**` | `ignore` |
| `build/**`、`Directory.Build.props`、`Directory.Build.targets`、`Directory.Packages.props`、`global.json`、`AtomUI.Tools.slnx`、`.github/workflows/verify.yml`、`scripts/verification/**` | `full` |
| `src/<P>/**` | `source`，`project = P` |
| `tests/<T>/**` | `test`，`project = T` |
| 其他 | `full`（保守） |

- [ ] **Step 1: 写规划器失败测试**

`tests/test_planner.py`（`unittest`，用临时目录构造假 `src/*/X.csproj`、`tests/*/Y.Tests.csproj`）：

```python
def test_docs_only_change_selects_nothing(self):
    self.assertEqual(plan(["docs/overview.md", "README.nuget.md"], self.graph).scope, "none")

def test_build_infrastructure_change_selects_full(self):
    p = plan(["build/Versions.props"], self.graph)
    self.assertEqual((p.scope, p.tests), ("full", sorted(self.graph.tests)))

def test_transitive_project_reference_selects_dependent_tests(self):
    # SG 引用 Knowledge；SG.Tests 引用 SG；Knowledge.Tests 引用 Knowledge
    p = plan(["src/Knowledge/KnowledgeJsonWriter.cs"], self.graph)
    self.assertEqual(p.tests, ["Knowledge.Tests", "SG.Tests"])

def test_test_only_change_selects_that_test(self):
    self.assertEqual(plan(["tests/SG.Tests/AnalyzerTests.cs"], self.graph).tests, ["SG.Tests"])

def test_deleted_project_selects_full(self):
    self.assertEqual(plan(["src/Removed/Foo.cs"], self.graph).scope, "full")
```

`tests/test_cli.py`：`test_worktree_changes_are_included`（分别构造已提交、仅暂存、仅未暂存和未跟踪改动，断言 `changed_files` 返回全部四类路径，且没有重复项）；
`test_plan_command_writes_no_report_and_exits_zero`。

- [ ] **Step 2: 运行确认失败**

Run: `python3 -m unittest discover -s scripts/verification/tests -t scripts/verification`
Expected: FAIL（模块不存在）。

- [ ] **Step 3: 实现 `repository.py`、`planner.py`**

`load_graph` 用 `xml.etree.ElementTree` 读取 csproj；`src/<P>/**` 中的 `P` 不在 `graph.sources` 时视为已删除，返回 `full`。
受影响测试 = 直接改动的测试 ∪ 传递引用任一受影响源项目的测试。

- [ ] **Step 4: 实现 `runner.py` 与 `test.py`**

`run` 写报告：`{"scope", "base", "changes", "tests": [{"project", "exitCode", "seconds"}], "result": "passed"|"failed"|"skipped"}`；
`scope == "none"` 时不调用 `dotnet`，`result = "skipped"`。`test.py run` 在 `full` 作用域下额外运行本目录的 `unittest`（验证工具自测）。

- [ ] **Step 5: 运行单测通过**

Run: `python3 -m unittest discover -s scripts/verification/tests -t scripts/verification`
Expected: 全部 OK。

- [ ] **Step 6: 在真实仓库上演练**

Run: `python3 scripts/verification/test.py plan --base HEAD~1`
Expected: 输出作用域与测试项目列表，退出码 0；`python3 scripts/verification/test.py run --scope full` 全部测试通过并生成 `.artifacts/verification/report.json`。

### Task 3: CI workflow

**Files:**
- Create: `.github/workflows/verify.yml`

**Interfaces:**
- Consumes: Task 2 的 `test.py run`、报告路径；Task 1 的冒烟程序退出码契约。

- [ ] **Step 1: 编写 workflow**

- 触发：`pull_request`；`workflow_dispatch`（输入 `base: string`、`full: boolean`）。
- `verify` job（`ubuntu-latest`）：`actions/checkout@v4`（`fetch-depth: 0`、`persist-credentials: false`）→ `actions/setup-dotnet@v5`
  （`global-json-file: global.json`）→ `python3 scripts/verification/test.py run` 以 `--base ${{ github.event.pull_request.base.sha || inputs.base }}`
  或 `--scope full`（`inputs.full`）→ `actions/upload-artifact@v4` 上传 `.artifacts/verification/`（`retention-days: 14`，`if: always()`）。
  既无 base 又未选 full 时以退出码 2 失败。
- `aot-smoke` job：`needs: verify`。当报告的 `changes` 含 `src/AtomUI.Tools.Agent.Knowledge/`、`tests/AtomUI.Tools.Agent.Knowledge.AotSmoke/` 或作用域为 `full` 时，执行 Task 1 Step 4 的 `linux-x64` 发布及运行命令。冒烟项目是控制台程序，其验收结果取自发布和执行，常规测试项目列表按仓库的测试项目认定规则生成。
- `permissions: contents: read`；`concurrency: { group: verify-${{ github.event.pull_request.number || github.ref }}, cancel-in-progress: true }`。

- [ ] **Step 2: 静态检查**

Run: `actionlint .github/workflows/verify.yml`（未安装时 `brew install actionlint`）
Expected: 无输出。首次真实运行记录 Knowledge 源码改动、仅冒烟项目改动和全量验证触发发布并执行程序的证据，以及纯文档变更跳过 AOT 的证据。

### Task 4: 打包脚本与工程文档

**Files:**
- Create: `scripts/Build-NuGetPackages.ps1`
- Create: `docs/engineering/workflows/affected-verification.md`
- Modify: `docs/engineering/engineering-guidelines.md`（§6、§7、§9 目录树、§10）
- Modify: `docs/engineering/overview.md`、`docs/overview.md`（导航与目录树）

**Interfaces:**
- Produces：`Build-NuGetPackages.ps1 [-BuildType Debug|Release] [-PackageOutputDir <path>]`；默认输出 `.artifacts/Nuget/<BuildType>`；
  结束时写 `packages.json`（`[{ "id", "version", "path" }]`），并对每个 `IsPackable=true` 的 `src` 项目断言存在对应包。

- [ ] **Step 1: 编写脚本**

照搬 AtomUI `BuildNuGetPackages.ps1` 的骨架：`Set-StrictMode -Version Latest`、`$ErrorActionPreference = "Stop"`、
`Invoke-AtomUIToolsDotNet` 包装（检查 `$LASTEXITCODE`）。可打包项目从 `dotnet msbuild <csproj> -getProperty:IsPackable` 发现，不写死列表；
先清空输出目录，再 `dotnet pack AtomUI.Tools.slnx -c <BuildType> --disable-build-servers`。

- [ ] **Step 2: 运行脚本**

Run: `pwsh scripts/Build-NuGetPackages.ps1`
Expected: `.artifacts/Nuget/Release/` 下每个可打包项目各有一个 `.nupkg`，`packages.json` 条目数等于可打包项目数，退出码 0。

- [ ] **Step 3: 编写 `affected-verification.md`**

内容：入口与命令、分类规则表（与 Task 2 一致）、项目引用闭包规则、报告字段、CI 两个 job 的触发条件、本地用法。

- [ ] **Step 4: 修订工程规范与导航**

- §6：脚本语言加入「验证工具用 Python 3（仅标准库，`unittest` 自测），照搬 AtomUI」。
- §7：去掉「（待建）」，链接到 `workflows/affected-verification.md`。
- §10.1：版本号来源改为 `build/Versions.props` 中按工具的版本属性（如 `AgentKnowledgeVersion`）；§10.2 脚本名改为 `scripts/Build-NuGetPackages.ps1`。
- §9 目录树、`docs/engineering/overview.md` 导航表、`docs/overview.md` 目录树加入 `engineering/workflows/affected-verification.md`。

- [ ] **Step 5: 文档检查**

Run: `git diff --check`，并逐个确认新改文档中的相对链接可解析。
Expected: 无输出；无断链。
