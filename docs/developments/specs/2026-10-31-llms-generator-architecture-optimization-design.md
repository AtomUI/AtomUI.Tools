# LLMsGenerator 架构优化设计

日期：2026-10-31
状态：已批准（过程记录）
范围：`src/AtomUI.Tools.LLMsGenerator`、`tests/AtomUI.Tools.LLMsGenerator.Tests`、`docs/reference/llms/`、`docs/tools/llms-generator/`

> 本文是设计过程记录。正式契约以 [LLMS 文档协议](../../reference/llms/overview.md)与
> [LLMS 文档生成器](../specs/2026-12-05-p1-generator-archive.md)为准；本文保留决策上下文与改动点清单。

## 1. 背景与目标

架构评审发现三类问题（按优先级）：

1. **清理边界判定重复**：`IsGeneratedLLMsPath` 在 `LLMsDocumentationWriter`（stale 删除侧）与
   `LLMsVerifier`（stale 校验侧）逐字重复。该谓词决定**删除哪些文件**，两份拷贝演化分叉即
   数据丢失类 bug。
2. **生态特有规则硬编码三处**，违背"项目通过配置接入，不通过硬编码路径接入"维护不变量：
   - `LLMsVerifier.ForbiddenExternalProjectRegex`（antd 黑名单）与 `components/` 旧路径检查；
   - `GalleryExampleReader.BlockedTermRegex`（第二份 antd 正则）及标题替换硬编码 `"AtomUI"`；
   - `ControlDocReader.CategoryGalleryNames` 分类→Gallery 目录映射表。
3. **generate/verify 编排重复且不对称**：verify 有 `Missing source document` 友好诊断，generate
   遇缺失源文件裸抛 `FileNotFoundException`，仅剩顶层 catch 的裸消息。

目标：收敛删除边界为单一归属；内容禁匹规则移入 `llms.config.json` 并成为三个消费方的唯一来源；
统一两条命令的共享编排。非目标：ControlDocModel 拆分、net8.0 多目标、章节标题按版本映射（均为
评审低优先级项，本次不做）。

## 2. 决策记录

| 决策 | 结论 | 理由 |
| --- | --- | --- |
| schemaVersion 演进 | **归 1**，仅接受 1，其余拒绝 | 工具未发布（CI 发布工作流未建），无兼容负担；保持"单版本拒绝"策略 |
| 包版本 | 保持 `1.0.0` 不变 | 本次为未发布前内部重构 |
| Gallery 标题命中禁匹 | **整例丢弃**（原为替换为 `AtomUI`） | 与 AXAML 命中同一规则，单一语义；品牌替换字面量不属于通用工具 |
| `forbiddenPatterns` 形态 | `[标签, 正则]` 二元组数组 | 仿 `relatedDocs` 形态；标签用于诊断消息定位 |
| `CategoryGalleryNames` | 直接删除，不配置化 | 与既有 `ToPascalName(category)` 回退逐项等价，行为不变 |
| 保留的结构性检查 | 生成标记、语言后缀目录正则、TODO/TBD | 属于库布局契约本身，与生态项目无关 |

## 3. 设计

### 3.1 删除边界单一归属

新增 `Writers/GeneratedPathRules.cs`：`internal static class GeneratedPathRules`，唯一方法
`IsGeneratedPath(string path, string projectId)`（现两份私有拷贝的原样合并）。消费方：

- `LLMsDocumentationWriter.PruneStaleGeneratedFiles`（删除侧）；
- `LLMsVerifier.VerifyGeneratedFiles` 的 stale 扫描（校验侧）。

一致性锁定测试：generate 后在 `<projectId>/controls/` 下放置外来同形态文件 → verify 必须报
stale；重跑 generate 必须清理该文件。以行为锁住"两侧行为来自同一实现"。

### 3.2 生态规则配置化

**配置字段**（可选，缺省为空数组 = 不做禁匹检查）：

```json
"forbiddenPatterns": [
  ["外部项目名", "Ant\\s+Design|ant\\.design|antd"],
  ["旧组件路径", "components/"]
]
```

**Config 层**：`LLMsGeneratorConfig` 新增 `List<string[]> ForbiddenPatterns`；
`LLMsGeneratorConfigReader` 校验：每项恰为二元组、标签与正则非空、正则可编译
（`Regex` 构造失败即配置错误，fail-fast）；`schemaVersion == 1`，其余拒绝。
规则编译入口放 Config 层（返回 `(string Label, Regex Pattern)` 只读列表，
`RegexOptions.IgnoreCase | RegexOptions.Compiled`），三消费方共用：

1. `LLMsVerifier.ValidateGeneratedContent`：命中 → `$"{path}: forbidden pattern matched ({label})."`；
   未配置规则则跳过该检查。
2. `GalleryExampleReader` AXAML 过滤：命中 → 整例丢弃。
3. `GalleryExampleReader` 标题过滤：命中 → 整例丢弃（原"替换为 AtomUI"分支删除）。

**删除清单**：`LLMsVerifier.ForbiddenExternalProjectRegex` 与 `components/` 硬编码检查、
`GalleryExampleReader.BlockedTermRegex` 及 `"AtomUI"` 替换字面量、
`ControlDocReader.CategoryGalleryNames` 字典（PascalCase 回退接管）。

### 3.3 generate/verify 编排统一

`Program` 抽共享编排（私有静态方法）：发现控件 → **缺失源文件检查**（`Missing source document:
<path>` 诊断）→ `ControlDocReader.ReadAll` → `LLMsVerifier.ValidateSource` → 内存生成
（`LLMsDocumentationWriter.WriteAll`）。两条命令只保留尾段：

- `generate`：写盘（含 prune）→ 重建库级索引 → `VerifyGeneratedFiles`；
- `verify`：逐字节比对（换行归一）→ 校验库级索引与 stale。

generate 从此与 verify 产出一致的缺失文件诊断；`ReadModels`/`EnumerateRequiredSourceFiles`
合并进共享路径，消除重复。

### 3.4 归位与小修

- `SanitizeProjectId` 从 `LLMsDocumentationWriter` 移至 `ControlInventory` 静态方法
  （项目身份/命名归 Catalog 层）。Writer、Program 引用调整；依赖方向 Writers→Catalog，无环。
- `Program.Main` 顶层 catch 改为输出 `$"{exception.GetType().Name}: {exception.Message}"`。

## 4. 行为变化清单（对消费者可见）

| 变化 | 之前 | 之后 |
| --- | --- | --- |
| schemaVersion | 仅接受 2 | 仅接受 **1** |
| 内容禁匹检查 | 内置 antd + `components/`，不可关闭 | 由 `forbiddenPatterns` 配置驱动，缺省不检查 |
| Gallery 标题命中外部名 | 标题替换为 `AtomUI`，示例保留 | **整例丢弃** |
| generate 缺失源文件 | 裸 `FileNotFoundException` 消息 | `Missing source document: <path>` 诊断 |
| 顶层异常输出 | 仅消息 | `类型名: 消息` |

## 5. 文档同步

| 文档 | 改动 |
| --- | --- |
| `reference/llms/config-schema.md` | 版本表重写（v1 = 当前格式起点）；登记 `forbiddenPatterns` 字段语义与校验规则 |
| `reference/llms/source-contract.md` | Gallery 自动查找的 `<CategoryGalleryName>` 改为 `PascalCase(类别名)`；示例过滤改为"标题或 AXAML 命中禁匹整例丢弃" |
| `reference/llms/repository-layout.md` | 生成内容校验改为配置驱动表述（`forbiddenPatterns`），保留结构性检查条目 |
| `tools/llms-generator/overview.md` | 模块表（Config 规则编译、Writers 归属调整）、诊断特征、维护不变量补充"内容禁匹规则由配置声明" |

## 6. 测试策略（TDD）

每项改动先写失败测试再实现：

- 配置：schemaVersion 1 接受、2 拒绝；`forbiddenPatterns` 非二元组/空值/非法正则拒绝；合法配置编译通过。
- Verifier：命中禁匹产出带标签诊断；未配置规则时跳过（含 antd 内容不报错的反向测试）。
- Gallery：标题或 AXAML 命中禁匹 → 整例丢弃；无禁匹配置时全部保留；字典删除后自动查找行为不变（既有测试回归）。
- 编排：generate 遇缺失 changelog 产出 `Missing source document` 诊断（替代异常）；verify 行为不回归。
- 一致性锁定：外来同形态文件 verify 报 stale、generate 重跑清理。
- 异常输出：顶层 catch 输出含类型名。
- fixtures：两个 fake 配置升 schemaVersion 1；fake-repository 声明 `forbiddenPatterns`（antd + `components/`），保住既有禁词覆盖。

收尾验证：全量 `dotnet test tests/AtomUI.Tools.LLMsGenerator.Tests --framework net10.0` 全绿；
对 fixture 跑端到端 `generate` → `verify`（含人为篡改一个生成文件验证 verify 能抓到 stale）。
