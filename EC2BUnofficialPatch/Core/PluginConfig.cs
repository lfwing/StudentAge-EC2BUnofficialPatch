using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx.Configuration;

namespace EC2BUnofficialPatch.Core
{
    internal static class PluginConfig
    {
        internal const int DefaultUpdateCheckIntervalHours = 4;

        internal static ConfigEntry<bool> ScreenDynamicWaitText { get; private set; }
        internal static ConfigEntry<bool> ScreenComicExtension { get; private set; }
        internal static ConfigEntry<bool> ScreenBackgroundEffects { get; private set; }
        internal static ConfigEntry<bool> ScreenPaper { get; private set; }
        internal static ConfigEntry<bool> ScreenLyrics { get; private set; }
        internal static ConfigEntry<bool> ScreenVideo { get; private set; }
        internal static ConfigEntry<bool> ScreenVideoLogging { get; private set; }
        internal static ConfigEntry<bool> BetterAudio { get; private set; }
        internal static ConfigEntry<bool> BetterAudioLogging { get; private set; }
        internal static ConfigEntry<bool> Action3003 { get; private set; }
        internal static ConfigEntry<bool> AnimeExtension { get; private set; }
        internal static ConfigEntry<bool> MapMoveEffects { get; private set; }
        internal static ConfigEntry<bool> LoveDrawExternalResources { get; private set; }
        internal static ConfigEntry<bool> MinigameMechanics { get; private set; }
        internal static ConfigEntry<bool> CustomBadminton { get; private set; }
        internal static ConfigEntry<bool> MapExtend { get; private set; }
        internal static ConfigEntry<bool> AudioOriginalChannel { get; private set; }
        internal static ConfigEntry<bool> AudioBetterAudioChannel { get; private set; }
        internal static ConfigEntry<bool> AudioUnityChannel { get; private set; }
        internal static ConfigEntry<bool> StaticPortraitOptimization { get; private set; }
        internal static ConfigEntry<bool> StaticPortraitLogging { get; private set; }
        internal static ConfigEntry<bool> CGOptimization { get; private set; }
        internal static ConfigEntry<bool> JsonHotReload { get; private set; }
        internal static ConfigEntry<bool> EventIdCompatibility { get; private set; }
        internal static ConfigEntry<bool> MapFloorHierarchyExtension { get; private set; }
        internal static ConfigEntry<bool> SteamNicknameDialogueReplacement { get; private set; }
        internal static ConfigEntry<bool> ExamManualScore { get; private set; }
        internal static ConfigEntry<string> LoveTopicLimit { get; private set; }
        internal static ConfigEntry<bool> RelationEffects { get; private set; }
        internal static ConfigEntry<bool> AttributeEffects { get; private set; }
        internal static ConfigEntry<bool> NewEffects { get; private set; }
        internal static ConfigEntry<bool> NewConditions { get; private set; }
        internal static ConfigEntry<bool> RelationFocusCount { get; private set; }
        internal static ConfigEntry<bool> RoleAvailability { get; private set; }
        internal static ConfigEntry<bool> MapSocialExternalLive2D { get; private set; }
        internal static ConfigEntry<bool> AutoOpenGameConsole { get; private set; }
        internal static ConfigEntry<bool> ConsoleHistory { get; private set; }
        internal static ConfigEntry<bool> UpdateAutoCheck { get; private set; }
        internal static ConfigEntry<bool> UpdateAutoInstall { get; private set; }
        internal static ConfigEntry<int> UpdateCheckIntervalHours { get; private set; }
        internal static ConfigEntry<string> UpdateManifestMirrors { get; private set; }

        internal static void Initialize(ConfigFile config)
        {
            bool saveOnConfigSet = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;

            try
            {
                bool screenDynamicWaitText = ReadMigratedValue(
                    config,
                    "屏幕特效",
                    "4006黑屏特效显示文字扩展",
                    "屏幕特效",
                    "动态等待文字");
                bool screenComicExtension = ReadMigratedValue(
                    config,
                    "屏幕特效",
                    "4016漫画显示扩展",
                    "屏幕特效",
                    "漫画显示扩展");
                bool screenBackgroundEffects = ReadMigratedValue(
                    config,
                    "屏幕特效",
                    "屏幕特效扩展",
                    "屏幕特效",
                    "背景与屏幕特效");
                bool screenPaper = ReadMigratedValue(
                    config,
                    "屏幕特效",
                    "5001屏幕纸条扩展",
                    "屏幕特效",
                    "屏幕纸条扩展");
                bool screenVideo = ReadRawValue(config, "机制", "视频模块",
                    ReadRawValue(config, "屏幕特效", "1164屏幕视频扩展", true));
                bool screenVideoLogging = ReadRawValue(config, "机制", "视频模块日志输出", false);
                bool betterAudio = ReadRawValue(config, "机制", "更好的音频效果", true);
                bool betterAudioLogging = ReadRawValue(config, "机制", "更好的音频效果日志输出", false);
                bool screenLyrics = ReadMigratedValue(
                    config,
                    "屏幕特效",
                    "5002屏幕滚动歌词扩展",
                    "屏幕特效",
                    "屏幕滚动歌词扩展",
                    ReadRawValue(config, "屏幕特效", "歌词显示扩展", true));

                bool action3003 = ReadRawValue(config, "优化", "3003修复",
                    ReadRawValue(config, "行动指令", "3003修复",
                        ReadRawValue(config, "行动指令", "行动3003扩展", true)));

                bool legacyAnimeExtension = ReadMigratedValue(
                    config,
                    "效果",
                    "36动画相关修复",
                    "效果机制",
                    "动画资源扩展");
                bool animeExtension = legacyAnimeExtension;
                bool mapMoveEffects = ReadRawValue(config, "效果机制", "地图移动效果", true);

                bool loveDrawExternalResources = ReadMigratedValue(
                    config,
                    "机制",
                    "情侣画修复",
                    "机制",
                    "情侣画外置资源");
                bool minigameMechanics = ReadMigratedValue(
                    config,
                    "机制",
                    "社交小游戏修复",
                    "机制",
                    "小游戏扩展");

                // 1.0.13 曾先使用“音频播放日志”，后改为“音频播放监控”单总开关，
                // 更早的试验版还存在三个分渠道开关。1.0.14 恢复三个渠道，按最接近
                // 的旧值逐层继承；没有任何历史配置时默认关闭，避免产生大量非必要日志。
                bool legacyAudioLog = ReadRawValue(config, "机制", "音频播放日志", false);
                bool legacyAudioMaster = ReadRawValue(config, "机制", "音频播放监控", legacyAudioLog);
                bool legacyAudioOriginal = ReadRawValue(
                    config,
                    "机制-音频播放日志",
                    "记录原版音频渠道",
                    legacyAudioMaster);
                bool legacyAudioBetterAudio = ReadRawValue(
                    config,
                    "机制-音频播放日志",
                    "记录BetterAudio渠道",
                    legacyAudioMaster);
                bool legacyAudioUnity = ReadRawValue(
                    config,
                    "机制-音频播放日志",
                    "记录Unity底层渠道",
                    legacyAudioMaster);

                bool oldAudioOriginal = ReadRawValue(config, "机制", "原版音频渠道", legacyAudioOriginal);
                bool oldAudioBetterAudio = ReadRawValue(config, "机制", "BetterAudio渠道", legacyAudioBetterAudio);
                bool oldAudioUnity = ReadRawValue(config, "机制", "unity底层渠道", legacyAudioUnity);
                bool audioOriginal = ReadRawValue(config, "机制", "监控原版音频渠道", oldAudioOriginal);
                bool audioBetterAudio = ReadRawValue(config, "机制", "监控BetterAudio音频渠道", oldAudioBetterAudio);
                bool audioUnity = ReadRawValue(config, "机制", "监控unity底层音频渠道", oldAudioUnity);

                bool staticPortraitOptimization = ReadMigratedValue(
                    config,
                    "优化",
                    "静态立绘优化",
                    "优化",
                    "静态立绘优化");
                bool staticPortraitLogging = ReadRawValue(
                    config,
                    "优化",
                    "静态立绘优化输出日志",
                    false);
                bool legacyCgOptimization = ReadMigratedValue(
                    config,
                    "优化",
                    "CG播放与图鉴排序优化",
                    "优化",
                    "CG播放优化");
                bool cgOptimization = ReadRawValue(
                    config, "优化", "CG播放与图鉴优化", legacyCgOptimization);
                bool customBadminton = ReadRawValue(
                    config, "机制", "羽毛球模型贴图新增", true);
                bool mapLocations = ReadRawValue(config, "机制", "地图扩展与优化",
                    ReadRawValue(config, "机制", "大地图扩展", true));
                bool jsonHotReload = ReadRawValue(config, "优化", ".json文件热重载", true);
                bool eventIdCompatibility = ReadRawValue(config, "机制", "多mod事件ID兼容", false);
                bool mapFloorHierarchyExtension = ReadRawValue(config, "机制", "地图子地点扩展",
                    ReadRawValue(config, "优化", "地图子地点扩展", false));
                bool steamNicknameDialogueReplacement = ReadRawValue(
                    config,
                    "优化",
                    "Steam昵称对话替换",
                    true);

                bool examManualScore = ReadRawValue(config, "优化", "普通考试允许手动输入成绩", true);
                string oldLoveTopicLimit = ReadRawString(config, "机制", "情侣话题每回合次数", "1");
                string loveTopicLimit = ReadRawString(config, "优化", "情侣话题每回合次数", oldLoveTopicLimit);
                bool legacyRelationCombined = ReadRawValue(config, "机制", "关系效果与关注人数修复", true);
                bool oldRelationEffects = ReadRawValue(config, "效果", "关系效果修复", legacyRelationCombined);
                bool relationEffects = oldRelationEffects;
                bool oldRelationFocusCount = ReadRawValue(config, "机制", "关注人数修复", legacyRelationCombined);
                bool relationFocusCount = ReadRawValue(config, "优化", "关注人数统计优化", oldRelationFocusCount);
                bool oldRoleAvailability = ReadRawValue(config, "机制", "外置角色可用性", true);
                bool roleAvailability = ReadRawValue(config, "机制", "控制角色在列表显示", oldRoleAvailability);
                bool mapSocialExternalLive2D = ReadRawValue(config, "机制", "地图社交界面外置Live2D", true);
                screenDynamicWaitText = ReadRawValue(config, "屏幕特效与效果", "4006黑屏特效显示文字扩展", screenDynamicWaitText);
                screenComicExtension = ReadRawValue(config, "屏幕特效与效果", "4016漫画显示扩展", screenComicExtension);
                screenBackgroundEffects = ReadRawValue(config, "屏幕特效与效果", "屏幕特效扩展", screenBackgroundEffects);
                screenPaper = ReadRawValue(config, "屏幕特效与效果", "5001屏幕纸条扩展", screenPaper);
                screenLyrics = ReadRawValue(config, "屏幕特效与效果", "5002屏幕滚动歌词扩展", screenLyrics);
                animeExtension = ReadRawValue(config, "屏幕特效与效果", "36动画相关修复与扩展", animeExtension);
                mapMoveEffects = ReadRawValue(config, "屏幕特效与效果", "100,1地点移动修复", mapMoveEffects);
                relationEffects = ReadRawValue(config, "屏幕特效与效果", "20关系效果修复与扩展", relationEffects);
                bool autoOpenGameConsole = ReadRawValue(config, "Debug", "AutoOpenGameConsole", false);
                bool consoleHistory = ReadRawValue(config, "Debug", "控制台调取历史记录", true);
                bool updateAutoCheck = ReadRawValue(config, "更新", "启动时自动检查更新", true);
                bool updateAutoInstall = ReadRawValue(config, "更新", "发现新版本后自动下载并安装", true);
                int updateCheckIntervalHours = ReadRawInt(
                    config,
                    "更新",
                    "检查间隔小时",
                    DefaultUpdateCheckIntervalHours);
                string updateManifestMirrors = ReadRawString(config, "更新", "备用更新清单地址", string.Empty);

                // 新分类优先，未设置时继承原分类及更早版本的配置值。
                animeExtension = ReadRawValue(config, "效果、前提、指令、替换规则", "36动画相关修复与扩展", animeExtension);
                mapMoveEffects = ReadRawValue(config, "效果、前提、指令、替换规则", "100,1地点移动修复", mapMoveEffects);
                relationEffects = ReadRawValue(config, "效果、前提、指令、替换规则", "20关系效果修复与扩展", relationEffects);
                betterAudio = ReadRawValue(config, "效果、前提、指令、替换规则", "更好的音频效果", betterAudio);
                screenVideo = ReadRawValue(config, "效果、前提、指令、替换规则", "视频模块", screenVideo);
                action3003 = ReadRawValue(config, "效果、前提、指令、替换规则", "3003修复", action3003);
                screenDynamicWaitText = ReadRawValue(config, "效果、前提、指令、替换规则", "4006黑屏特效显示文字扩展", screenDynamicWaitText);
                screenComicExtension = ReadRawValue(config, "效果、前提、指令、替换规则", "4016漫画显示扩展", screenComicExtension);
                screenBackgroundEffects = ReadRawValue(config, "效果、前提、指令、替换规则", "屏幕特效扩展", screenBackgroundEffects);
                screenPaper = ReadRawValue(config, "效果、前提、指令、替换规则", "5001屏幕纸条扩展", screenPaper);
                screenLyrics = ReadRawValue(config, "效果、前提、指令、替换规则", "5002屏幕滚动歌词扩展", screenLyrics);
                steamNicknameDialogueReplacement = ReadRawValue(config, "效果、前提、指令、替换规则", "Steam昵称对话替换", steamNicknameDialogueReplacement);

                // 拆分后的分类及新名称优先，兼容上一轮合并分类。
                roleAvailability = ReadRawValue(config, "机制", "控制角色可见性", roleAvailability);
                animeExtension = ReadRawValue(config, "效果", "36动画相关修复与扩展", animeExtension);
                mapMoveEffects = ReadRawValue(config, "效果", "100,1地点移动修复", mapMoveEffects);
                relationEffects = ReadRawValue(config, "效果", "20关系效果修复与扩展", relationEffects);
                betterAudio = ReadRawValue(config, "效果", "更好的音频效果", betterAudio);
                screenVideo = ReadRawValue(config, "效果", "视频模块", screenVideo);
                action3003 = ReadRawValue(config, "指令", "3003修复", action3003);
                screenDynamicWaitText = ReadRawValue(config, "指令", "4006黑屏特效显示文字扩展", screenDynamicWaitText);
                screenComicExtension = ReadRawValue(config, "指令", "4016漫画显示扩展", screenComicExtension);
                screenBackgroundEffects = ReadRawValue(config, "指令", "屏幕特效扩展", screenBackgroundEffects);
                screenPaper = ReadRawValue(config, "指令", "5001屏幕纸条扩展", screenPaper);
                screenLyrics = ReadRawValue(config, "指令", "5002屏幕滚动歌词扩展", screenLyrics);
                steamNicknameDialogueReplacement = ReadRawValue(config, "替换规则", "Steam昵称对话替换", steamNicknameDialogueReplacement);

                bool attributeEffects = ReadRawValue(config, "效果", "1属性改变修复与扩展", true);
                bool newEffects = ReadRawValue(config, "效果", "新效果扩展", true);
                bool newConditions = ReadRawValue(config, "前提", "新前提扩展", true);

                ResetConfigFile(config);

                StaticPortraitOptimization = Bind(
                    config,
                    "优化",
                    "静态立绘优化",
                    staticPortraitOptimization,
                    "优化静态立绘在切换表情等情况下的跳变显示问题。");

                StaticPortraitLogging = Bind(
                    config,
                    "优化",
                    "静态立绘优化输出日志",
                    staticPortraitLogging,
                    "输出静态立绘优化的加载、切换、回退与诊断日志；功能保持启用时也可单独关闭日志。",
                    false);

                CGOptimization = Bind(
                    config,
                    "优化",
                    "CG播放与图鉴优化",
                    cgOptimization,
                    "为连续播放的CG添加过渡效果，整理Mod CG图鉴顺序，并修复分页缩略图偶发转圈。");

                JsonHotReload = Bind(
                    config,
                    "优化",
                    ".json文件热重载",
                    jsonHotReload,
                    "游戏内按F9可实现.json文件热重载，其余插件新增.json可按规则兼容。");

                ExamManualScore = Bind(
                    config,
                    "优化",
                    "普通考试允许手动输入成绩",
                    examManualScore,
                    "普通考试开始前允许直接输入最终总分并跳过小游戏；高考不受影响。");

                LoveTopicLimit = config.Bind(
                    "优化",
                    "情侣话题每回合次数",
                    loveTopicLimit,
                    "支持每回合开展多次情侣话题。默认：1。");

                RelationFocusCount = Bind(
                    config,
                    "优化",
                    "关注人数统计优化",
                    relationFocusCount,
                    "优化关注人数统计机制。");

                LoveDrawExternalResources = Bind(
                    config,
                    "机制",
                    "情侣画修复",
                    loveDrawExternalResources,
                    "支持情侣画外置底图/视频读取，且支持双cfg读取（本插件使用LoveDraw文件夹）。");

                MinigameMechanics = Bind(
                    config,
                    "机制",
                    "社交小游戏修复",
                    minigameMechanics,
                    "支持角色独立小游戏阶段、自定义小游戏注册与统一结算，且支持双cfg读取（本插件使用Minigame文件夹）。");

                CustomBadminton = Bind(
                    config,
                    "机制",
                    "羽毛球模型贴图新增",
                    customBadminton,
                    "支持从Mod加载羽毛球模型贴图；对手每局在原版球服与有效Mod球服中等概率选择。");

                EventIdCompatibility = Bind(config, "机制", "多mod事件ID兼容", eventIdCompatibility,
                    "为多个模组的新增事件、对白和选项分配固定ID，原版覆盖保持原规则。需要重启，请随存档保留 StudentAge.EventCompat/id-map.json。", false);

                MapExtend = Bind(config, "机制", "地图扩展与优化", mapLocations,
                    "支持 MapExtend 内容中的大地图、地点、场景点击对象与多mod子地点合并；原版地点优先级2，新增默认3。");

                MapFloorHierarchyExtension = Bind(config, "机制", "地图子地点扩展", mapFloorHierarchyExtension,
                    "支持子地点下继续声明子地点。独立于地图扩展与优化开关，作者与玩家须启用此功能。", false);

                MapSocialExternalLive2D = Bind(
                    config,
                    "机制",
                    "地图社交界面外置Live2D",
                    mapSocialExternalLive2D,
                    "在地图角色交互界面为静态 Mod 角色按当前服装加载外置 model3.json/moc3；失败时回退静态立绘。默认开启。",
                    true);

                BetterAudioLogging = Bind(config, "机制", "更好的音频效果日志输出", betterAudioLogging,
                    "输出《更好的音频效果》的播放成功与运行信息；启动自检、注册数量及错误日志始终输出。", false);

                ScreenVideoLogging = Bind(config, "机制", "视频模块日志输出", screenVideoLogging,
                    "输出视频开始、结束等运行信息；启动注册数量及错误日志始终输出。", false);

                AudioOriginalChannel = Bind(
                    config,
                    "机制",
                    "监控原版音频渠道",
                    audioOriginal,
                    "监控游戏原版 ResMgr/Channel 音频播放渠道并输出音频名称和可解析路径。",
                    false);

                AudioBetterAudioChannel = Bind(
                    config,
                    "机制",
                    "监控BetterAudio音频渠道",
                    audioBetterAudio,
                    "监控 BetterAudio 插件的音频播放入口并输出音频名称和可解析路径。",
                    false);

                AudioUnityChannel = Bind(
                    config,
                    "机制",
                    "监控unity底层音频渠道",
                    audioUnity,
                    "监控 Unity AudioSource 底层播放入口；可能与上层渠道同时记录同一次播放。",
                    false);

                RoleAvailability = Bind(
                    config,
                    "机制",
                    "控制角色可见性",
                    roleAvailability,
                    "控制某角色的可见性（包括社交可见性和空间可见性，本插件使用RoleAvailabilityCfg.json）。");

                AttributeEffects = Bind(config, "效果", "1属性改变修复与扩展", attributeEffects,
                    "修正 1,97 的获取率文案与 1,1001 的属性增长联动，包含阈值累计及实际属性变化通知。");
                NewEffects = Bind(config, "效果", "新效果扩展", newEffects,
                    "优化特质说明、支持四特质候选、扩展一系列新效果");
                NewConditions = Bind(config, "前提", "新前提扩展", newConditions,
                    "扩展一系列新前提");

                AnimeExtension = Bind(
                    config,
                    "效果",
                    "36动画相关修复与扩展",
                    animeExtension,
                    "针对 36 动画相关效果进行修复与扩展。");

                MapMoveEffects = Bind(
                    config,
                    "效果",
                    "100,1地点移动修复",
                    mapMoveEffects,
                    "针对 100,1 地点移动效果进行修复。");

                RelationEffects = Bind(
                    config,
                    "效果",
                    "20关系效果修复与扩展",
                    relationEffects,
                    "针对 20 类关系效果进行修复与扩展。");

                BetterAudio = Bind(config, "效果", "更好的音频效果", betterAudio,
                    "启用内置《更好的音频效果》音频、歌词与 1163 音频播放效果。");

                ScreenVideo = Bind(config, "效果", "视频模块", screenVideo,
                    "启用 1164 屏幕视频效果并播放 Mod 自带的视频文件。");

                Action3003 = Bind(
                    config,
                    "指令",
                    "3003修复",
                    action3003,
                    "修复 3003 行动指令。");

                ScreenDynamicWaitText = Bind(
                    config,
                    "指令",
                    "4006黑屏特效显示文字扩展",
                    screenDynamicWaitText,
                    "扩展 4006 黑屏过场显示文字指令。");

                ScreenComicExtension = Bind(
                    config,
                    "指令",
                    "4016漫画显示扩展",
                    screenComicExtension,
                    "扩展 4016 漫画指令，支持外置图片读取、规范校验与 Workshop 嗅探（本插件使用comic文件夹）。");

                ScreenBackgroundEffects = Bind(
                    config,
                    "指令",
                    "屏幕特效扩展",
                    screenBackgroundEffects,
                    "扩展屏幕黑白、屏幕打码等屏幕特效指令。");

                ScreenPaper = Bind(
                    config,
                    "指令",
                    "5001屏幕纸条扩展",
                    screenPaper,
                    "扩展 5001 屏幕纸条指令（本插件使用ScreenPaper文件夹）。");

                ScreenLyrics = Bind(
                    config,
                    "指令",
                    "5002屏幕滚动歌词扩展",
                    screenLyrics,
                    "扩展 5002 屏幕滚动歌词指令（本插件使用ScreenLyrcis文件夹）。");

                SteamNicknameDialogueReplacement = Bind(
                    config,
                    "替换规则",
                    "Steam昵称对话替换",
                    steamNicknameDialogueReplacement,
                    "对话文本中连续且顺序完全一致的 {1}{2}{3} 将整体显示为当前 Steam 昵称。");

                ConsoleHistory = Bind(config, "Debug", "控制台调取历史记录", consoleHistory,
                    "使用上下方向键调取已输入的控制台命令。");

                AutoOpenGameConsole = Bind(
                    config,
                    "Debug",
                    "AutoOpenGameConsole",
                    autoOpenGameConsole,
                    "游戏启动后启用并自动打开游戏内 DebugView 控制台；关闭时维持原版行为。",
                    false);

                UpdateAutoCheck = Bind(
                    config,
                    "更新",
                    "启动时自动检查更新",
                    updateAutoCheck,
                    "插件启动后异步检查正式版本；网络不可用不会影响插件本体。");

                UpdateAutoInstall = Bind(
                    config,
                    "更新",
                    "发现新版本后自动下载并安装",
                    updateAutoInstall,
                    "下载文件通过大小与 SHA-256 校验后，将在游戏退出后替换 DLL，并保留上一版本备份。");

                UpdateCheckIntervalHours = config.Bind(
                    "更新",
                    "检查间隔小时",
                    DefaultUpdateCheckIntervalHours,
                    "两次联网检查之间的最短间隔，范围 1～168 小时；支持玩家自定义。");
                UpdateCheckIntervalHours.Value =
                    Math.Max(1, Math.Min(168, updateCheckIntervalHours));

                UpdateManifestMirrors = config.Bind(
                    "更新",
                    "备用更新清单地址",
                    updateManifestMirrors ?? string.Empty,
                    "可填写一个或多个 HTTPS update.json 地址，以英文分号分隔；会优先于 GitHub 使用。默认：空。");

                config.Save();
                RewriteSectionOrder(config.ConfigFilePath);
            }
            finally
            {
                config.SaveOnConfigSet = saveOnConfigSet;
            }
        }

        private static void ResetConfigFile(ConfigFile config)
        {
            config.Clear();

            try
            {
                string directory = Path.GetDirectoryName(config.ConfigFilePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(
                    config.ConfigFilePath,
                    string.Empty,
                    new UTF8Encoding(false));
                config.Reload();
            }
            catch (Exception exception)
            {
                PatchLog.Warning(
                    "配置模块-清理旧配置项目失败；新版项目仍会写入，但旧项目可能暂时保留：" +
                    $"path={config.ConfigFilePath}, reason={ModuleHost.GetReason(exception)}");
            }
        }

        private static void RewriteSectionOrder(string path)
        {
            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                int firstSection = Array.FindIndex(lines, line =>
                    line.StartsWith("[", StringComparison.Ordinal) &&
                    line.EndsWith("]", StringComparison.Ordinal));
                if (firstSection < 0)
                    return;

                var header = lines.Take(firstSection).ToList();
                var sections = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                var discoveredOrder = new List<string>();
                for (int index = firstSection; index < lines.Length;)
                {
                    string sectionName = lines[index].Substring(1, lines[index].Length - 2);
                    int next = index + 1;
                    while (next < lines.Length &&
                           !(lines[next].StartsWith("[", StringComparison.Ordinal) &&
                             lines[next].EndsWith("]", StringComparison.Ordinal)))
                    {
                        next++;
                    }

                    sections[sectionName] = lines.Skip(index).Take(next - index).ToList();
                    discoveredOrder.Add(sectionName);
                    index = next;
                }

                if (sections.TryGetValue("机制", out List<string> mechanics))
                {
                    var blocks = new List<List<string>>();
                    var block = new List<string>();
                    foreach (string line in mechanics.Skip(1))
                    {
                        block.Add(line);
                        if (line.IndexOf(" = ", StringComparison.Ordinal) >= 0)
                        { blocks.Add(block); block = new List<string>(); }
                    }
                    List<string> master = blocks.Find(b => b.Any(l => l.StartsWith("地图扩展与优化 =", StringComparison.Ordinal)));
                    List<string> child = blocks.Find(b => b.Any(l => l.StartsWith("地图子地点扩展 =", StringComparison.Ordinal)));
                    if (master != null && child != null)
                    { blocks.Remove(child); blocks.Insert(blocks.IndexOf(master) + 1, child); }
                    sections["机制"] = new[] { "[机制]" }.Concat(blocks.SelectMany(b => b)).Concat(block).ToList();
                }

                string[] desiredOrder = { "优化", "机制", "效果", "前提", "指令", "替换规则", "Debug", "更新" };
                var output = new List<string>(lines.Length);
                output.AddRange(header);
                foreach (string sectionName in desiredOrder.Concat(discoveredOrder).Distinct())
                {
                    if (sections.TryGetValue(sectionName, out List<string> block))
                        output.AddRange(block);
                    else if (sectionName == "前提")
                        output.AddRange(new[] { "[前提]", string.Empty, string.Empty });
                }

                File.WriteAllText(path, string.Join(Environment.NewLine, output) + Environment.NewLine,
                    new UTF8Encoding(false));
            }
            catch (Exception exception)
            {
                PatchLog.Warning(
                    "配置模块-按目标分类顺序整理配置文件失败：" +
                    $"path={path}, reason={ModuleHost.GetReason(exception)}");
            }
        }

        private static bool ReadMigratedValue(
            ConfigFile config,
            string section,
            string key,
            string legacySection,
            string legacyKey,
            bool legacyDefault = true)
        {
            bool legacyValue = ReadRawValue(config, legacySection, legacyKey, legacyDefault);
            if (section == legacySection && key == legacyKey)
            {
                return legacyValue;
            }

            return ReadRawValue(config, section, key, legacyValue);
        }

        private static bool ReadRawValue(
            ConfigFile config,
            string section,
            string key,
            bool defaultValue)
        {
            return config.Bind(
                section,
                key,
                defaultValue,
                "旧版配置迁移占位项；保存时会自动移除。").Value;
        }

        private static string ReadRawString(
            ConfigFile config,
            string section,
            string key,
            string defaultValue)
        {
            return config.Bind(
                section,
                key,
                defaultValue,
                "旧版配置迁移占位项；保存时会自动移除。").Value;
        }

        private static int ReadRawInt(
            ConfigFile config,
            string section,
            string key,
            int defaultValue)
        {
            return config.Bind(
                section,
                key,
                defaultValue,
                "旧版配置迁移占位项；保存时会自动移除。").Value;
        }

        private static ConfigEntry<bool> Bind(
            ConfigFile config,
            string section,
            string key,
            bool value,
            string description,
            bool declaredDefault = true)
        {
            ConfigEntry<bool> entry = config.Bind(
                section,
                key,
                declaredDefault,
                description + (declaredDefault ? " 默认：True。" : " 默认：false。"));
            entry.Value = value;
            return entry;
        }
    }
}
