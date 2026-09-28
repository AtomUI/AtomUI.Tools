# FakeControl 实现说明

## 2. 源码文件结构

- `src/FakeControl/FakeControl.cs`：public 控件类型。
- `src/FakeControl/FakeControlBadge.cs`：internal 徽标装饰类型。
- `src/FakeControl/Themes/FakeControlTheme.axaml`：控件主题模板。
- `src/FakeControl/Themes/FakeControlBadgeAdornerTheme.axaml`：徽标装饰主题。

## 6. 生命周期与模板接入

模板接入在 ApplyTemplate 完成：容器准备、PART_ 部件定位、装饰层挂载与释放。

## 9. 资源、性能与 AOT 边界

AOT 边界：模板资源内嵌，无运行时反射发射。

## 10. 维护不变量

Current 是唯一当前步骤输入；装饰层状态只由控件驱动。

## 11. 测试与验证

交互反馈由 fixture 测试覆盖。
