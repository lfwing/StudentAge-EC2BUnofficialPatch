# UP 1.0.23.3 文档导航

面向游戏1.94。以下入口说明当前实现；历史更新记录保留对应时期的版本号和方案，不应直接作为现行配置规范。

## 玩家

- [安装、功能总览、完整cfg与常见问题](../README.md)
- [1.0.23.3更新内容与迁移要点](../EC2BUnofficialPatch/Docs/CHANGELOG_1.0.23.3.md)
- [单DLL、音频合并和旧版迁移](MERGE.md)
- [自动更新与维护者发布步骤](AUTO_UPDATE.md)

## Mod作者

- [效果、前提、指令及数据兼容规则](../EC2BUnofficialPatch/Docs/GAME_DATA_FORMATS.md)
- [角色社交/空间可见性：字段与完整示例](../EC2BUnofficialPatch/ModAuthorTemplate/RoleAvailability说明.txt)
- [MapExtend统一制作台与场景物件](../EC2BUnofficialPatch/ModAuthorTemplate/MapExtend/readme.txt)
- [地图社交外置Live2D](../EC2BUnofficialPatch/ModAuthorTemplate/ExternalLive2D/readme.txt)
- [音频、歌词和1163指令](../EC2BUnofficialPatch/Features/Audio/ModAuthorTemplate/README.txt)
- [外部小游戏接入与Talk/Option启动](MINIGAMES.md)
- [UP模板](../EC2BUnofficialPatch/ModAuthorTemplate/) · [示例](../EC2BUnofficialPatch/Examples/) · [音频模板](../EC2BUnofficialPatch/Features/Audio/ModAuthorTemplate/)

## 开发与验证

- [2026-11-01扩展入口复检纠错报告](RECHECK_REPORT_2026-11-01.md) · [扩展入口复检规则](../AGENTS.md#up-扩展入口复检规则)
- [当前版本摘要](STATUS.md) · [详细状态](../EC2BUnofficialPatch/Docs/STATUS.md)
- [模块架构](../EC2BUnofficialPatch/Docs/ARCHITECTURE.md) · [验证范围与未实机项](VALIDATION.md)
- [1.0.23及更早历史记录](../EC2BUnofficialPatch/Docs/)

已通过构建和CLR检查的功能不等于全部Unity画面、键盘输入及完整磁盘存读档均完成实机验收；请按验证记录区分。
