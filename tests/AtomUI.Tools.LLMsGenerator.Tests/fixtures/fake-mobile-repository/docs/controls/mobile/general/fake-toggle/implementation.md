# FakeToggle 实现说明

## 2. 源码文件结构

- `src/FakeToggle/FakeToggle.cs`：public 控件类型。
- `src/FakeToggle/Themes/FakeToggleTheme.axaml`：控件主题模板。

## 6. 生命周期与模板接入

模板接入包含容器准备与内容挂载。

## 9. 资源、性能与 AOT 边界

AOT 边界：无额外资源管线。

## 10. 维护不变量

IsChecked 是唯一状态输入。

## 11. 测试与验证

fixture 测试覆盖英文项目路径。
