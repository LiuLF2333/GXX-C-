# Wave 39 / 041 ObjSmartMon Parity Validator

本目录是 `staged/M2Engine/ObjSmartMon.cs` 的独立 Release 验证器，不引用 `CSharpPort` 主工程，也不依赖真实地图、角色、战斗或配置服务。验证器直接链接生产规则文件，并用源码锚点检查 Delphi 依据，再通过 fake map / actor / host 驱动机器人决策、目标、技能、移动、时间、配置和缴回边界。

## 目录内容

- `ObjSmartMonParity.Check.csproj`：独立 `net10.0` 可执行验证工程，启用 `Nullable` 与 `TreatWarningsAsErrors=true`，链接 `../../../staged/M2Engine/ObjSmartMon.cs`，并把 Delphi 对照文件复制到输出目录。
- `Program.cs`：源码锚点断言和各规则族的黑盒场景断言。
- `README.md`：对照范围、修复结论、验证方法与剩余边界。

验证器不包含临时 Delphi 探针源码或二进制。

## Delphi 对照依据

- `M2Engine/ObjSmartMon.pas`
  - `THumMon.Create` (113)、`Struck` (145)、`RecalcAbilitys` (191)、`RecalcLevelAbilitys` (579)、`Initialize` (603)、`CheckRestrictRange` (773)、`CheckTargetRestrictRange` (788)、`ActThink` (840)、`Run` (943)、`GotoNext` (3197)、`GotoTargetXY` (3230)、`TakeItemsToPlayer` (3257)。
  - `TCopyMon.Create` (1689)、`AllowUseMagic` (1706)、`Struck` (1727)、`ActThink` (1790)、`Run` (1802)、`Copy` (2195)、`RecalcAbilitys_Add` (2280)、`RecalcLevelAbilitys` (2544)。
  - `TMoonObjectEx.Create` (2557)、`AttackTarget` (2735)、`RecalcAbilitys` (2835)。
- `M2Engine/M2Share.pas`
  - `TPlayMonsterConfig` (482)、`GetNextDirection` 实现 (10894)、`tick_diff` 实现 (32953)、`LoadPlayMonsterConfigList` (14044)。
  - 默认速度配置 (4608、5234)、`g_Config` 到 `g_ClientConfig` 的同步 (9750)。
- `M2Engine/ObjBase.pas`
  - `TSmartObject.Create` (3070)：先设视野 9 (3198)，再把保护范围初始化为视野 (3239)。
- `M2Engine/Envir.pas`
  - `TEnvirnoment.GetNextPosition` (4528)：先把输出坐标写成原点 (4530-4531)，无法移动时返回 `False` (4579)。
- `Common/Grobal2.pas`
  - `TAbility.Level: LongWord` (3860)，`RC_PLAYOBJECT = 0`、`RC_HEROOBJECT = 1`。
- `M2Engine/M2Server.cfg`
  - `-$B-` 短路布尔求值、`-$Q-` 关闭溢出检查、`-$R-` 关闭范围检查。

## 已覆盖的 Parity 边界

### 时间、坐标与配置

- `LongWord` 直接相减按 2^32 回绕；`M2Share.tick_diff` 的回绕分支不补 `+1`，因此跨零边界比无符号减法少 1。
- `Abs(Integer)`、绝对值差、曼哈顿距离和 `GetNextDirection` 的加减/窗口判断均在 `$Q-` 语义下运行，包括 `Int32.MinValue` 与坐标溢出不触发异常。
- `GetNextDirection` 复现 `dx +/- 1` 溢出、Y 修正窗口 `(dy - 1, dy + 1]` 的非对称条件以及默认方向 `DR_DOWN`。
- `THumMon` 默认 `ProtectRange` 为继承自 `TSmartObject` 的 9，之后 `Create` 只把视野改为 8；`ViewRange` 与 `BodyLeathery` 不被配置覆盖。
- 配置文件存在但全零时，`TPlayMonsterConfig` 记录覆盖构造默认值；配置对象为 `null` 时保持默认值。`Butch` 始终是 `ButchUseItem or ButchListItem`。
- 默认怪物/英雄攻击与移动间隔、`MoveFrameTime`、`HitFrameTime`、`MagicHitFrameTime` 和三种速度递减间隔均与 `M2Share.pas` 一致。

### 人形怪目标、技能与决策

- `THumMon.SetTargetCreat/Struck`：`NoAttackMode` 阻断目标设置；主人 `SlaveRelax` 阻断受击重选；`CheckRestrictRange` 与 `CheckTargetRestrictRange` 对 X/Y 分别使用 `> ProtectRange`，无主人、保护模式、空目标和锁攻击的组合门控均按 Delphi 处理。
- `TakeItemsToPlayer`：装备槽或列表项在叠加/入包之前就已清除，因此叠加成功、入包成功和两者都失败三条路径都按 Delphi 的源物品提交点建模。
- `THumMon.ActThink`：空目标或 `NoAttackMode` 立即退出；`>= 2000 ms` 去重检查先更新 `ThinkTick`；安全区且主人为玩家时查 NPC 数量，其余情况查对象数量；随机走位忽略 `WalkTo` 返回值，仅当坐标变化时返回 `True`。
- 移动时间使用严格 `>`；围目标转圈仍消耗 `Random(RunWithAttackRate)`，且 `Random`、`GetNextDirection`、左右翻转顺序与 Delphi 相同。`(0 - 1) mod 8` 赋给 `Byte` 在 `$R-` 下得到 255。
- 转圈调用 `GetNextPosition` 时忽略其布尔返回值，仍使用输出坐标比较当前格并调用 `CanWalk`；`GetNextPosition` 返回 `False` 但写出新坐标时仍可成功选定该格。
- 战士分支把 `wMagicID` 原样交给继承 `ActThink`；非战士保护模式分配 `MovePoint(3)` 路径并只在 `GotoNext` 成功时返回 `True`。
- `TCopyMon.AllowUseMagic` 的四道门按 Delphi 顺序执行：槽位上限、地图允许、槽位存在、键值大于 0、继承 `AllowUseMagic`。技能排除列表为 `{2, 4, 34, 74}`，与 `ObjSmartMon.pas` 一致。
- 无可用技能时的人形怪/分身清目标分支、道士分身 700 MaxHP 与无攻击魔法配置回退、法师分身自动开盾、战士复制技能强制 `VK_F1` 均单独建模。

### 分身属性、速度、时间与缴回

- `TCopyMon.RecalcAbilitys_Add` 的继承比例按 Win32 Delphi 80 位 `Extended` 的两步舍入（先 `/ 100` 再 `* percent`）和 ties-to-even `Round` 建模；HP/MP 因源码中被注释而保持不变，`Int32`/`LongWord` 赋值保留无符号截断。
- `THumMon.RecalcLevelAbilitys` 在继承属性之后应用 `TMonInfo` 的 MaxHP/MaxMP/AC/MAC/DC/MC/SC，且不覆盖当前 HP/MP。
- `THumMon.Run` 的 `nWalkTime` 仅在 `ChangeAbility` 启用且 `WalkSpeed > 0` 时覆盖，否则按职业取怪物移动配置；0 与负值均回退。
- `THumMon.Run` 的 `AttackTime` 是 `Integer`：先窄化 `dwMonsterWarrorAttackTime`，速度差以 `Int64` 计算，经 `Max(0, ...)` 后再以 `$R-` 窄化回 `Int32`。`High(LongWord)` 与 `0x80000000` 被钳到 0；`2147483000` 配合 `hitSpeed = -1000` 得到 `-2147454296`。
- 分身继承速度的 `nWalkTime`/`dwAttackTime` 是 `LongWord`：速度非 0 才执行 `Max`，负数调速产生的正 `Int64` 结果赋回 32 位时截断低 32 位而不是饱和。`High(LongWord)` 走速配合 `-1000` 得到 `29999`，攻击速度配合 `-1` 得到 `29`。
- 分身法术间隔先把 `MagicHitFrameTime + 600` 按 `LongWord` 回绕（`High(LongWord) + 600 = 599`），再做有符号速度调整。正常配置下 `g_ClientConfig.dwIncSpellSpeedDecInterval` 与 `g_Config` 同步，验证器同时用源码锚点固定该同步点。
- `THumMon.Struck` 与 `TCopyMon.Struck` 的 `m_Abil.Level` 是 `LongWord`：`Level * 4` 先按 32 位无符号回绕，再与 `130` 取较小值；`0x40000000` 的乘积回绕为 0，延迟为 150 ms，`0xFFFFFFFF` 延迟为 20 ms。
- 分身缴回：`aliveRebelled` 或空主人不缴回；不同地图或任一轴距离 `> 20` 触发缴回；后端格不可走时扫描方向 0..7，只有 `GetNextPosition` 返回 `True` 且 `CanWalk` 成功才 `Break`，但每次扫描写入的坐标都保留，全部失败时最终仍使用最后一次输出坐标执行 `DeleteTargetCreat`、`SetTargetXY`、`SpaceMove`。
- 目标替换同时比较分身到新旧目标的曼哈顿距离和主人到新旧目标的距离，按 Delphi 的短路顺序执行，并包含 `GetNextDirection`/距离计算中的未检查 32 位溢出。

### 月灵

- `TMoonObjectEx.Create` 的攻击范围取 `Max(configuredRange, 4)`；`RecalcAbilitys` 仅在有主人时把速度重置为 `Max(200, walkSpeedDB - slaveMakeLevel * 50)`，延迟置 2000，`NextHitTime < 500` 时钳到 500。
- `AttackTarget` 依次执行：安全区玩家/英雄主人对玩家/英雄目标的阻断、死亡/幽灵退出、同地图切比雪夫距离范围判断、冷却判断、目标焦点与攻击回调、范围内目标坐标清理、范围外同地图寻路坐标或异地图清目标。
- 冷却比较复现 `tick_diff(...) > m_nNextHitTime + m_nHitDelay`：右侧先按 `Int32` 回绕，再与 `Cardinal` 提升为 `Int64` 比较，因此负冷却立即允许攻击；`m_dwTargetFocusTick`、`FlyAttack`、`BreakHolySeizeMode` 的调用顺序也被验证。

## 验证器替身

- `FakeSmartMap`：记录 `CanWalk`、`TryGetNextPosition`、对象/NPC 重叠查询，支持阻挡格和自定义 `GetNextPosition`（包括返回 `False` 仍写输出）。
- `FakeSmartActor`：目标、主人、地图、坐标、种族、HP、死亡/幽灵和安全区状态。
- `FakeMagicHost`：按顺序记录 `AllowUseMagic` 的四道门并支持动态槽位/键值。
- `FakeHumanThinkHost`：时钟、随机数队列、走位、去重查询、保护路径、围圈与继承 `ActThink` 回调。
- `FakeCopyLeashHost`：主人后端坐标、清目标、设置坐标与 `SpaceMove` 调用记录。
- `FakeMoonHost`：月灵攻击冷却、焦点、飞行攻击、破擒拿和目标清理调用记录。

## 运行方法

在仓库 `CSharpPort` 根目录执行：

```powershell
dotnet run --project validation/wave39/041/ObjSmartMonParity.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

通过时输出：

```text
Wave 39/041 ObjSmartMon decision, timing, range, config, and host-policy checks passed.
```

## 剩余边界

- 本文件是 `ObjSmartMon.pas` 中可独立验证的决策、时间、范围、配置、技能门控和缴回策略的纯规则切片，不包含 `THumMon.Run`、`TCopyMon.Run`、`TMoonObjectEx.Run` 的完整状态机。
- 真实地图宽度/高度、碰撞、寻路、`MovePoint`、`GotoNext/GotoTargetXY`、角色移动和 `SpaceMove` 的实际落点由宿主实现，验证器只验证策略发出的调用及参数。
- 战斗伤害、技能施放、状态时间、目标搜索 `SearchTarget`、攻击/受击事件、死亡/幽灵/石化/禁移/定身等完整生命周期与 Delphi 的 `try..except` 日志吞异常行为未在独立切片中模拟。
- 配置文件解析、热重载、`g_Config` 与 `g_ClientConfig` 在非同步时刻发生运行时漂移、随机数发生器的 Delphi 实现及 `Random(0)`/负上界行为留在宿主边界；转圈配置 `RunWithAttackRate <= 0` 没有被策略私自修补。
- 协议、插件回调、掉落/日志/物品账户扣费、月灵 `HighAttack/LowAttack` 的伤害与延迟消息，以及真实多线程调度顺序不在本验证器范围内。
