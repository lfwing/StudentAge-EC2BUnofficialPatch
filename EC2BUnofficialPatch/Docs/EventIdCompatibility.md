# 多 Mod 事件 ID 兼容

此功能集成在 UP 单 DLL 内。两个 Mod 新增相同事件 ID 时，为后续来源分配固定运行时 ID，让它们分别接受原版条件、概率、次数和队列调度；不会把一次按 ID 触发广播给所有同号剧情。

## 开启与迁移

在 `BepInEx/config/sa.EC2B.UnofficialPatch.cfg` 中设置，随后重启游戏：

```ini
[机制]
多mod事件ID兼容 = true
```

默认关闭。既有存档启用前应另存备份；原先已被原版合并丢弃的剧情历史无法自动还原。开启后请持续保留同一份映射，不要在同一周目随意关闭或删除映射。

独立测试补丁用户：移除 `StudentAge.EventCompat.dll`，开启 UP 内的开关。保留 `BepInEx/config/StudentAge.EventCompat/id-map.json`，UP 直接沿用原文件，不重新编号。两份插件同时存在时，UP 不再次映射。独立插件没有向 UP 提供完整启动快照，因此 F9 遇到三张核心表或包含受支持正 ID 引用的表时会提示重启。无关表和其他提供者仍可重载。

## 原版覆盖规则

- 在首次读取 Mod CFG 前，记录游戏当前已加载的 `EvtCfg`、`TalkCfg`、`OptionCfg` 基线，包含已加载 DLC。
- 基线已有 ID 不改号。多个 Mod 覆盖同一原版 ID 时，仍按游戏的 Mod 加载顺序保留第一个；随后替代原版配置。因此原版事件与它的 Mod 覆盖事件只占一个位置，不会重复触发。
- 基线之外的新增 ID：第一个来源保留原 ID，其他来源得到别名。`id <= 1` 保留原版哨兵语义。
- 同一 Mod 的事件、对白、选项声明和已支持的引用一起改号；文本、角色 ID、奖励数量不做全局数字替换。
- Mod A 有意覆盖 Mod B 新增 ID，与两个 Mod 意外撞号在数据上无法自动区分。本功能把它们视为不同新增内容；这种补丁关系需要作者专门适配，不能承诺自动兼容。

## 映射与存档

映射记录原 ID 的所属 Mod、各 Mod 的运行时别名。即使首次只有一个 Mod，也会记录归属。新增 Mod、调整加载顺序或暂时停用原归属者，都不会抢走已有事件历史；删除过的条目保留映射占位。

运行时 ID 范围为 `8000000..15999999`，可被游戏效果数组中的单精度浮点数精确表示。按 Mod ID、表名、原 ID 生成候选并探测空位，最终结果保存到 `id-map.json`。映射跨存档共用，请连同存档备份；它不是可丢弃的缓存，不随 Steam 存档自动同步。

启动读取完整的 v1 映射，必须包含 `Version`、`Owners`、`Aliases`。每个别名必须关联同表同原号的另一位归属者。同表的别名不能重复、占用原号或与游戏及 Mod 声明相撞。原号和别名都会为已停用或删除的声明保留。官方更新占用保留位置时需要迁移。

只有映射发生变化时才写入同目录临时文件并原子替换，旧映射保存在 `.bak`。发现损坏的文件、仅存 `.created` 或备份而主文件丢失时，UP 会报错并保留现场。若整个目录都已删除，UP 无法区分首次使用与丢失全部映射。

启动计划失败时，整套兼容视图不生效，保留原版 CFG 加载行为并报错；此时不要继续覆盖依赖旧映射的存档，应修复原因后重启。若普通 CFG 由其他程序集先行接管，UP 也会放弃本次兼容计划并记录原因。

## 支持的引用

核心链包括 `EvtCfg.talkId/options`、`TalkCfg.nextTalk/nextTalk2/option`、`OptionCfg.talkId/talkId2/nextEvtId`。

配置白名单还包含 Action/ActionEvt、AnimeCon、Basketball1On1、ExpoEvt/ExpoSite、TripSpot、EndingPart 的事件引用，以及 CG、GiftEvt、Intent、Interact、Item、LoveDraw、LoveGreeting、NpcActivity、MinigameAction、Negotiation、TalkInputMinigame 的对白引用。具体字段以 `Services/EventCompatibility/ReferenceRules.cs` 为准。

字段名按原版 JSON 反序列化规则忽略大小写，支持带引号的整数。重复键、同一行存在仅大小写不同的重名字段、ID 不明确时拒绝计划。`ActionCfg.expReward` 精通奖励和 `effect` 使用相同的效果规则。

普通条件协议 `3` 的事件/选项/对白历史分支、`111` 事件变量，以及效果 `50` 的直接事件、事件变量、概率、队列和下一回合事件分支按参数位置改写。数量、类型和比较值保持原值。`[50,10]` 有共用事件 ID/数值参数的歧义：需要改号时拒绝整套计划，不猜测语义。DND 自有条件/效果协议不套用普通协议，只有 `gameEffect` 按原版游戏效果处理。

未列入白名单的自定义数组/字符串、DLL 写死 ID、UP 扩展注册表中的条件、其他 Mod 私有协议不会自动改写，需要作者适配。未声明本 Mod 目标的跨 Mod 裸 ID 继续指向原来的单一全局目标。

## 与 UP CFG 覆盖、F9 的关系

处理顺序为：原 Mod CFG → UP 同 Mod 增强 CFG 选择/注入 → ID 兼容视图 → 原版 LoadModCfgs/MergeCfgsAsync。所有转换仅写入 BepInEx 缓存，Workshop 原文件不变。

启动时，三张身份表以外的零字节文件没有可改写的记录，跳过该文件。按 F9 时仍检查原文件。EvtCfg、TalkCfg、OptionCfg 始终执行严格检查。

防冲突在加载 Mod 时自动运行，不需要按键。启动视图存放在 `BepInEx/cache/EC2BUnofficialPatch/EventCompatibility` 下。准备失败和正常退出会清理当次目录，下次启动会清理未在使用的旧代目录。持久映射单独保存在配置目录。

F9 是 UP 原有的 JSON 热重载键。兼容关闭且没有旧独立插件时沿用上游行为。开启后，普通 CFG 提供者从本次实际加载的原文建立比较基线，加载期间的后续修改留给下一次 F9。

- 无关修改照常重载。只有变化的表进入替换流程，其中未修改的已改号行继续使用启动视图，保留仍有效的字典位置。F9 不重建事件索引，不分配 ID，不写映射。
- 修改已改号的行、引入需要改号的引用，或增删三表中非原版的声明时，需要重启。整批普通 CFG 在写入运行时表前拒绝，日志提示原因。不接受本批新基线，其他 F9 提供者仍可执行。
- 修改事件类型、正在执行或已经入队的剧情，以及更改开关或 Mod 集合后，请重启游戏。

## DLL 作者接口

引用 UP 后，在明确来源的调用点转换 ID：

```csharp
int runtimeId = EC2BUnofficialPatch.Services.EventIdCompatibilityApi.Resolve(
    workshopId, "EvtCfg", originalEventId);
```

表名支持 `EvtCfg`、`TalkCfg`、`OptionCfg`；`Applied` 表示当前启动计划已经生效。关闭或启动失败时返回原 ID。API 不自动拦截所有游戏调用，也不把一个事件触发扩展成多个触发。

## 验证

在仓库根目录执行 `dotnet run --project tools/EventCompatibilityTests/EventCompatibilityTests.csproj`。合成输入覆盖加载前缀、F9 轮询和提供者分发。测试边界见[测试说明](../../tools/EventCompatibilityTests/README.md)与[验证记录](../../Docs/VALIDATION.md)。
