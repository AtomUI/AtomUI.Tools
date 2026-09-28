# FakeControl 语义部件

## Semantic Parts

| Owner | Part | Selector | ContractType | Cardinality | Customization | CrossVisualRoot | RuntimeCreated | AtomUI 节点 | 职责 | 相关 API | 相关 Token | 稳定性 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| FakeControl | `root` | `:root` | template-stable | 1..1 | theme | false | false | `Border` | 控件根语义区域 | `Content` | FakeControlToken | stable |
| FakeControl | `content` | `:content` | template-stable | 1..1 | theme | false | false | `ContentPresenter` | 承载用户内容 | `Content` | FakeControlToken | stable |
| FakeControl | `badge` | `:badge` | internal-observable | 0..1 | none | true | true | `FakeControlBadgeIndicator` | 数量徽标装饰 | 无 | FakeControlBadgeToken | internal-observable |
