using Client.MirGraphics;              // DXManager / MirBlend
using KFramework.MonoGame;
using KFramework.MonoGameExtend;       // KSpriteInfo
using System.Collections.Concurrent;
/// <summary>需要走原始传奇 CDN 独立图集的对象类型（玩家与怪物/NPC 同一套 model 资源）。</summary>
public enum Mir2ObjectKind
{
    /// <summary>怪物：model/{模型号}/{sourceId}.png|json，按动作+方向分图集。</summary>
    Monster,
    /// <summary>NPC：与怪物同一套 model 资源，共用同一份图集缓存（key 不含 kind）。</summary>
    NPC,
    /// <summary>物品：icon/tool/{图标号}.png，单张图即一帧，无独立 json。</summary>
    Item,
    /// <summary>玩家角色：与怪物同一套 model 资源（参考模型 9027），按 职业+性别 选模型号。</summary>
    Player
}

/// <summary>
/// 原始传奇「怪物 / NPC / 物品 / 玩家」四类【独立图集】的统一资源管理器。
///
/// 与 Mir2AtlasLibrary（UI 共享图集，按 manifest key + default.res.json 别名解析）是两套体系：
/// UI 图集是「一张大盘 + 很多帧」，而对象资源是「每个模型/每个动作方向 各自一张 png + 一张 json」，
/// 即每个对象一份独立图集；物品则是一图标一张 png。故不复用 Mir2AtlasLibrary，单独在此统一管理。
///
/// 资源 URL 规则（逆向自 main10.25341.1.min.js 的 ResUrl / ActionLoader，与 Mir2ReverseWeb 一致）：
///   • 版本表：{CdnBase}/resourceVersion.json?v=10.25341.1，键形如 "model/{模型号}"、
///     "icon/tool/{图标号}.png"，值形如 "10.1393.1"；无版本段的模型走无版本目录。
///   • 模型帧：assets/resource/{版本}/model/{模型号}/{sourceId}.{png|json}?ver=1.0.2
///     sourceId = 1000*模型号 + 10*动作 + 方向(0..7)；版本为空时 = assets/resource/model/{模型号}/{sourceId}...
///   • 物品图标：assets/resource/{版本}/icon/tool/{图标号}.png?ver=1.0.2
///   • 2config.modelInfo 给出每个模型登记的动作号与 totaldir；待机 action=1（每个模型都有），
///     总方向数通常为 5（真帧 0..4，5..7 镜像），见 GetDir。
/// 取数全部复用 Mir2OriginResource（Cache Storage + 优先级调度 + 浏览器原生解码），绘制走 DXManager.Draw，
/// 与 MirImageControl 的图集绘制通道完全同款。
///
/// 用法（绘制路径绝不等待网络）：
///   1) 启动时 Mir2OriginObjectLibrary.InitializeAsync() 拉版本表；
///   2) 对象出现/换动作时 Request(kind, id, action, dir) 发起异步预取；
///   3) 每帧 DrawSpriteAt(...) / TryGetSprite(...)，未就绪返回 false（不画，不崩）。
/// </summary>
public static class Mir2OriginObjectLibrary
{
    private const string AssetsRoot = "assets/resource/";
    private const string VerQuery = "?ver=" + Mir2OriginResource.ResourceVersion;
    private const string VersionManifest = "resourceVersion.json";

    // ===================== 原始传奇动作号全表（不要再加"猜一个号补一个"）=====================
    // 官方 ModelChange 调试面板（main10.25341.1.min.js @4128362）列出的 action 按钮共 11 个：
    //   action_1 / 2 / 3 / 4 / 5 / 10 / 21 / 23 / 24 / 98 / 99
    // 2config.modelInfo 全表实际登记 14 个号（括号内为该号覆盖的模型数 / 共 4725）：
    //   1(4583) 2(2440) 3(1727) 4(2480) 5(1727) 10(2261) 12(482) 21(1475)
    //   23(1517) 24(92) 25(357) 26(3) 27(1) 99(2456)
    // 两表并集 15 个号：上面 14 个 + 98（仅调试面板，无模型资源）。
    //
    // JS 硬编码语义（证据，不是推断）：
    //   1 站立：_currentActionType=1 默认值；setAction(1) 用于复位 / onCollectEnter / onDigCorpseEnter
    //   2 走：onEnterMove 里 movestep!=2 → _moveAction=true → setAction(2)；图集 9027023 小步 w≈75
    //   3 跑：movestep==2 → _moveAction=false → setAction(3)；图集 9027033 大步腾空 w≈100；_moveSort
    //   4 普攻：skill.action==0 → setAction(4)；_attackSort
    //   5 技能攻/连击：skill.action==1 → setAction(5)；_attackSort2
    //   10 死亡：die(){setAction(10,DirectionType.DOWN)}；10==_currentActionType 末帧定格
    //   21 挖矿：onDigEnter(){setAction(21)}
    //   24 模型预览：UI 里 setAction(24,DirectionType.DOWN)
    //   99 单次播放占位：justShowOnce 结束 setAction(99,NONE)
    //   12/23/25/26/27/98 在 JS 中无语义字面量（配置/特效模型专用，26 仅鹿等 3 个可采集动物有）。
    // 方向枚举是另外一套 DirectionType(0..7, NONE=4)，别混进来。
    public const int ActionStand = 1, ActionWalk = 2, ActionRun = 3, ActionAttack = 4,
                     ActionSkillAttack = 5, ActionDie = 10, ActionMine = 21,
                     ActionShow = 24, ActionOnce = 99;
    /// <summary>兼容旧代码：页游没有独立受击动作，受击统一回落待机 + 闪色。</summary>
    public const int ActionStruck = 12;
    /// <summary>怪物默认存储方向数：totaldir=5 → 真帧方向 0..4，5..7 为镜像。</summary>
    public const int DefaultTotalDir = 5;
    /// <summary>NPC 待机动作在 2config.modelInfo 里是 totaldir=1 → 只有 NONE(=4) 一帧。</summary>
    public const int NPCTotalDir = 1;

    // —— 加载优先级层级统一用 EResLoadPriority 枚举（对齐原始 ActionLoader 急/懒双队列）——

    // —— 版本表（resourceVersion.json：资源名 -> 版本号）——
    private static ResourceVersionJson _versionTable;
    private static volatile bool _versionsReady;
    private static Task _initTask;

    // —— 独立图集缓存：long key = 1000*id + 10*action + dir（即帧文件 sourceId）——
    // 按 key 去重在途加载（同 model 号的怪物/NPC/玩家、同一动作方向只发一次 HTTP），与 MirImageControl
    // 的 AtlasNameKey / Mir2AtlasLibrary._sheetTasks 是同一套思路。
    private static readonly ConcurrentDictionary<long, Task<Mir2AtlasSheet>> _sheets = new();
    // 帧数缓存（key 同 _sheets）：帧表 JSON 很小、到得早，PNG 体积大、到得晚。
    // 动画/技能时序只需要帧数，不该等图片解码 —— 否则特效资源没下载完时，
    // 调用方只能"挂起等待"，资源到位后又会补播一次早已过期的特效。
    private static readonly ConcurrentDictionary<long, int> _frameCounts = new();
    // 物品图标的在途/已完成任务缓存：图标只由 iconId 决定，直接以 int 为 key，避免每帧拼字符串。
    private static readonly ConcurrentDictionary<int, Task<Texture2D>> _itemTasks = new();
    // 缺失/无效时复用同一个已完成任务，避免每帧 new Task。
    private static readonly Task<Texture2D> NullItemTask = Task.FromResult<Texture2D>(null);
    private static readonly Task<Mir2AtlasSheet> NullSheetTask = Task.FromResult<Mir2AtlasSheet>(null);
    // 物品图标绘制每帧调 TryGetSprite，按 iconId 缓存已构建的精灵，避免每帧拼路径/ToString/new KSpriteInfo。
    private static readonly ConcurrentDictionary<int, KSpriteInfo> _itemSprites = new();
    // 资源层按 path 记缺失；本层用数值 key（物品 id / 帧 sourceId）判定，绘制路径不拼字符串。

    // 自定义阴影（原版 ShadowMatrix）的常量与颜色：只算一次，避免每角色每帧 Math.Tan / new Color。
    private static readonly float ShadowShear = (float)Math.Tan(-30.0 / 180.0 * Math.PI); // 原 -20°≈-0.364，加大倾斜到 -30°≈-0.577
    private const float ShadowSquashY = 0.66f;   // 原版0.5偏扁，调高到0.66保留斜切感但不至于压成一条
    private const float ShadowWidthScale = 1.3f;  // 水平放大：身体帧原宽投影偏窄，放大到 130% 让阴影更宽
    private static readonly KFramework.MonoGame.Color CustomShadowColour =
        new KFramework.MonoGame.Color(0f, 0f, 0f, 0.6f);




    // ===================== 分类缺失冷却 =====================
    // 与资源层用同一个通用缺失节流类，只是键不同：物品按 int id，模型/NPC/玩家图集按 long sourceId。
    // 资源层按 path 判，本层按数值 key 判，绘制路径不必每帧拼字符串。
    private static readonly Mir2MissingThrottle<int> _missingItem = new();
    private static readonly Mir2MissingThrottle<long> _missingSheet = new();


    // 枢轴/帧间隔/方向数/动作清单等模型元数据现已统一由 ModelInfoTable 从 2config.modelInfo 加载，
    // 见 ModelInfoTable.cs。本类仅做转发，不再持有这些字典、也不再内嵌 modelInfo_stand.json。

    /// <summary>版本表是否就绪。未就绪时仍可用无版本段路径加载，只是可能 404。</summary>
    public static bool IsReady
    {
        get
        {
            return _versionsReady;
        }
    }

    // ===================== 枢轴表（来自 ModelInfoTable / 2config.modelInfo）=====================

    /// <summary>查 (model, action) 的枢轴 standx/standy（来自 ModelInfoTable，即 2config.modelInfo）；
    /// 查不到返回 false（调用方回落 SourceW/2）。</summary>
    public static bool TryGetStand(int model, int action, out int standx, out int standy)
        {
            if (ExcelTableMgr.TryGetModelInfo(model, action, out var r))
            {
                standx = (int)Math.Round(r.standx);
                standy = (int)Math.Round(r.standy);
                return true;
            }
            standx = 0; standy = 0; return false;
        }

    /// <summary>
    /// 统一动画口径（原始传奇【唯一出口】）：给定模型 / 动作 / 逻辑朝向，一次算出
    /// ①实际取图方向 loadDir ②是否水平翻转 flip ③图集真实帧数 frameCount ④逐帧毫秒 interval。
    ///
    /// 全部取自 2config.modelInfo（totaldir / intval）+ 该方向已就绪的图集帧数，规则与原始传奇
    /// JS `EntityActions.getDataAndTurn` + `AnimationLoader` 一致：
    ///   totaldir=1 → 方向折叠到 NONE(4)，不翻转；
    ///   totaldir=2 → 方向折叠到 1/3，左半边(5..7)翻转；
    ///   totaldir=5 → 5..7 回落到 3/2/1 并翻转，0..4 用真帧；
    ///   其余 → 8 向原样。
    /// 玩家 / 怪物 / NPC / 特效一律调本方法，禁止各自再拼 `GetDir` + `TryGetInterval` + `TryGetFrameCount`
    /// （这三者口径不同步曾导致「动作播 1.5 遍」「向左挥刀没刀光」「特效比动作快 5 倍」）。
    /// 返回 false = 该方向图集尚未加载完成（frameCount 无效，但 interval/loadDir/flip 仍可用）。
    /// </summary>
    /// <param name="fallbackTotalDir">该模型在 2config.modelInfo 里查不到该动作时使用的方向数；
    /// 玩家/怪物默认 5，NPC 传 NPCTotalDir(1)，特效模型传 8。</param>
    public static bool TryGetAnimInfo(int model, int action, int direction,
                                      out int frameCount, out int interval, out int loadDir, out bool flip,
                                      int fallbackTotalDir = DefaultTotalDir)
    {
        frameCount = 0;
        interval = 0;
        int d = ((direction % 8) + 8) % 8;
        int totalDir = fallbackTotalDir;
        if (ExcelTableMgr.TryGetModelInfo(model, action, out var r))
        {
            if (r.totaldir > 0) totalDir = r.totaldir;
            interval = r.intval;
        }

        loadDir = GetDir(totalDir, d);
        flip = totalDir == 5 ? d >= 5 : (totalDir == 2 && d >= 5);

        return TryGetFrameCount(Mir2ObjectKind.Monster, model, action, loadDir, out frameCount) && frameCount > 0;
    }

    // ===================== 初始化 =====================

    /// <summary>拉取 resourceVersion.json（并发安全、失败可重试）。失败不抛，后续按无版本段路径兜底。</summary>
    public static async Task InitializeAsync(CancellationToken ct = default)
    {
        if (_versionsReady) return;
        var t = _initTask;
        if (t != null && !t.IsFaulted && !t.IsCanceled) { await t.ConfigureAwait(false); return; }
        t = LoadVersionsAsync(ct);
        _initTask = t;
        await t.ConfigureAwait(false);
    }

    private static async Task LoadVersionsAsync(CancellationToken ct)
    {
        // 分版参数与 AnimExportService.DownloadVersionJsonAsync 一致：本游戏版本 / manifest 版本 / 裸 URL。
        foreach (var suffix in new[]
                 {
                     "?v=" + Mir2OriginResource.GameVersion,
                     "?v=20260922111844",
                     ""
                 })
        {
            try
            {
                var text = await Mir2OriginResource.GetTextAsync(VersionManifest + suffix, ct);
                if (string.IsNullOrEmpty(text)) continue;

                // 用 JsonDocument 按需解析（ResourceVersionJson）：容忍清单里混入的非字符串条目（如 "version": -1），
                // 查哪个 key 解析哪个，不会整段失败。
                var table = ResourceVersionJson.Parse(text);
                if (table == null) continue;

                _versionTable = table;
                _versionsReady = true;
                // 版本表就绪后，清掉此前因“缺版本段而 404 被锁”的缺失标记（如 1827/1910 这类带版本目录的模型），
                // 让它们立即用带版本段的 URL 重试；否则会被缺失冷却锁住 Mir2OriginResource.MissingTtlMs，期间一直不可见。
                // 资源层 path 冷却与本层分类 key 冷却一起清，否则仍被旧 key 锁住，不会用新 URL 重试。
                Mir2OriginResource.Missing.Clear();
                _missingItem.Clear();
                _missingSheet.Clear();
                string v1827 = GetVersion("model/1827");
                string v1910 = GetVersion("model/1910");
                KFramework.MonoGame.PrintTool.LogError(
                    $"[版本表] 就绪：{table.Count} 条（model/1827={v1827} model/1910={v1910}）");
                return;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                KFramework.MonoGame.PrintTool.LogError($"[版本表] 加载异常 suffix={suffix}：{ex.Message}");
            }
        }
        KFramework.MonoGame.PrintTool.LogError("[版本表] 全部分版参数加载失败，版本段路径不可用，model 类资源将走无版本段路径（可能 404）。");
    }

    /// <summary>查资源版本号；查不到返回 null（走无版本段路径）。</summary>
    public static string GetVersion(string resourceKey)
    {
        return _versionTable != null && _versionTable.TryGet(resourceKey, out var v) && !string.IsNullOrEmpty(v) ? v : null;
    }

    // ===================== 动作 / 方向（2config.modelInfo + DirectionType）=====================

    /// <summary>Crystal 的 MirAction → 原始传奇动作号（完整动作号表见上方常量区注释）。
    /// 页游只有 11 个官方动作号，Crystal 的 43 个动作里大部分没有对应图集，一律回落待机(1)，
    /// 靠闪色 / 特效 / UI 表现；不要再为单个动作臆造动作号。</summary>
    public static int MapAction(MirAction action)
    {
        switch (action)
        {
            // 走：onEnterMove 里 movestep!=2 → _moveAction=true → setAction(2)
            case MirAction.Walking:
            case MirAction.WalkingBow:
            case MirAction.Pushed:
            case MirAction.Sneek:
            case MirAction.MountWalking:
                return ActionWalk;

            // 跑：movestep==2 → _moveAction=false → setAction(3)
            case MirAction.Running:
            case MirAction.RunningBow:
            case MirAction.Lunge:
            case MirAction.Jump:
            case MirAction.MountRunning:
                return ActionRun;

            // 普攻/冲撞：skill.action==0 → setAction(4)。
            // 野蛮冲撞(11051) 的 skill.action=0，原始传奇客户端逐格冲撞时播的就是 action4 前冲姿态，
            // 不是 action3 跑步；DashL/DashR 必须走这里，否则表现为"向前走几步"而不是冲撞。
            case MirAction.DashL:
            case MirAction.DashR:
            case MirAction.DashAttack:
            case MirAction.Attack1:
            case MirAction.Attack2:
            case MirAction.Attack3:
            case MirAction.Attack4:
            case MirAction.AttackRange1:
            case MirAction.AttackRange2:
            case MirAction.AttackRange3:
            case MirAction.MountAttack:
                return ActionAttack;

            // 技能攻 / 连击：skill.action==1 → setAction(5)
            case MirAction.Attack5:
            case MirAction.Spell:
            case MirAction.Special:
                return ActionSkillAttack;

            // 挖矿：onDigEnter → setAction(21)（挖尸体 onDigCorpseEnter 用的是 1）
            case MirAction.Mine:
                return ActionMine;

            // 死亡：die() → setAction(10, DirectionType.DOWN)
            case MirAction.Die:
            case MirAction.Dead:
            case MirAction.Skeleton:
                return ActionDie;

            // 受击、骑乘待机、架势、显隐、坐下、复活、钓鱼、挖肉等：页游无独立图集，回落待机。
            default:
                return ActionStand;
        }
    }

    /// <summary>动作号 → 可读名，便于日志点名是哪个动画出问题。</summary>
    public static string ActionName(int action)
    {
        if (action == ActionStand) return "Standing(待机)";
        if (action == ActionWalk) return "Walk(走)";
        if (action == ActionRun) return "Run(跑)";
        if (action == ActionAttack) return "Attack(普攻)";
        if (action == ActionSkillAttack) return "SkillAttack(技能攻)";
        if (action == ActionDie) return "Die(死亡)";
        if (action == ActionMine) return "Mine(挖矿)";
        if (action == ActionShow) return "Show(模型预览)";
        if (action == ActionOnce) return "Once(单次占位)";
        if (action == ActionStruck) return "Action12(无语义)";
        return "Action" + action;
    }

    /// <summary>
    /// 原始传奇 getDir(totaldir, dir)：把 8 个逻辑朝向映射为实际存储朝向。
    /// totaldir=1→NONE(4)；2→{1,3} 两向镜像；5→真帧 0..4，5..7 镜像成 3/2/1；其余→原样 8 向。
    /// 与 Mir2ReverseWeb/Services/Mir2Directions.cs 保持完全一致。
    /// </summary>
    public static int GetDir(int totaldir, int requestedDir)
    {
        int d = ((requestedDir % 8) + 8) % 8;
        switch (totaldir)
        {
            case 1: return 4;
            case 2: return d <= 2 ? 1 : (d <= 5 ? 3 : 1);
            case 5: return d >= 5 ? 8 - d : d;   // 5→3, 6→2, 7→1
            default: return d;
        }
    }

    // ===================== URL 规则（三类唯一出口）=====================

    /// <summary>模型帧（怪物/NPC）相对路径。ext = "png" / "json"。</summary>
    public static string ModelFramePath(int model, int action, int direction, string ext)
    {
        long sourceId = 1000L * model + 10L * action + direction;
        string ver = GetVersion("model/" + model);
        return string.IsNullOrEmpty(ver)
            ? $"{AssetsRoot}model/{model}/{sourceId}.{ext}{VerQuery}"
            : $"{AssetsRoot}{ver}/model/{model}/{sourceId}.{ext}{VerQuery}";
    }

    /// <summary>物品图标相对路径。iconSubDir 默认 tool（1config.item 的 col19 图标号落在此目录）。</summary>
    public static string ItemIconPath(int iconId, string iconSubDir = "tool")
    {
        string key = $"icon/{iconSubDir}/{iconId}.png";
        string ver = GetVersion(key);
        string rel = string.IsNullOrEmpty(ver) ? AssetsRoot + key : $"{AssetsRoot}{ver}/{key}";
        return rel + VerQuery;
    }

    /// <summary>
    /// 技能图标相对路径：assets/resource/{ver}/icon/skills/{图标号}.png?ver=1.0.2
    /// 图标号来自 MagicInfo.OriginIcon（如 "11201"=十步一杀）。版本段从 resourceVersion.json 查，
    /// 与 ModelFramePath / ItemIconPath 一致；版本表未就绪时回退无版本路径。
    /// </summary>
    public static string SkillIconPath(string iconId)
    {
        if (string.IsNullOrWhiteSpace(iconId)) return null;
        string key = $"icon/skills/{iconId}.png";
        string ver = GetVersion(key);
        if (string.IsNullOrEmpty(ver) && !_versionsReady)
        {
            ver = "10.721.1";  // 线上 CDN 版本表未就绪时的稳定兜底（icon/skills 目录实测固定此版本）
        }
        string rel = string.IsNullOrEmpty(ver) ? AssetsRoot + key : $"{AssetsRoot}{ver}/{key}";
        return rel + VerQuery;
    }

    private static long CacheKey(int id, int action, int direction)
    {
        // key 就是帧图集文件编号 sourceId，与 ModelFramePath 完全同一套公式：
        // model/{id}/{sourceId}.png|json，动作与方向各自独立文件，值类型无字符串分配。
        // 怪物/NPC/玩家共用同一套 model 路径，故 key 不含 kind，同号模型共享一份图集与缺失冷却。
        return 1000L * id + 10L * action + direction;
    }

    // ===================== 统一加载（去重 / 缓存 / 失败缓存）=====================

    /// <summary>
    /// 发起异步预取，不等待结果。绘制路径每帧调用本方法是安全的：命中缓存/在途任务直接返回，
    /// 已确认 404 的资源进本层分类缺失冷却不再重试（避免每帧 404 风暴）。
    /// </summary>
    public static void Request(Mir2ObjectKind kind, int id, int action = ActionStand, int direction = 0, EResLoadPriority priority = EResLoadPriority.Background)
    {
        if (id <= 0) return;
        if (kind == Mir2ObjectKind.Item)
        {
            // 图标只由 id 决定，缺失冷却由 GetItemTextureAsync 用 int id 判定，这里不构造 key。
            _ = GetItemTextureAsync(id, priority: priority);
        }
        else
        {
            var key = CacheKey(id, action, direction);
            if (_missingSheet.IsMissing(key)) return;
            _ = GetSheetAsync(kind, id, action, direction, priority);
        }
    }

    /// <summary>取得（或异步加载）一份模型独立图集。同 key 并发只发一次下载。</summary>
    public static Task<Mir2AtlasSheet> GetSheetAsync(Mir2ObjectKind kind, int id, int action, int direction,
                                                     EResLoadPriority priority = EResLoadPriority.Background, CancellationToken ct = default)
    {
        if (kind == Mir2ObjectKind.Item || id <= 0 || Game.Current.GraphicsDevice == null)
            return NullSheetTask;

        var key = CacheKey(id, action, direction);
        if (_missingSheet.IsMissing(key)) return NullSheetTask;
        if (_sheets.TryGetValue(key, out var cached) && cached != null) return cached;

        return _sheets.GetOrAdd(key,
            static (k, s) => LoadSheetAsync(k, s.Id, s.Action, s.Direction, s.Priority),
            (Id: id, Action: action, Direction: direction, Priority: priority));
    }

    private static async Task<Mir2AtlasSheet> LoadSheetAsync(long key, int model, int action, int direction,
                                                             EResLoadPriority priority = EResLoadPriority.Background)
    {
        string pngPath = null, jsonPath = null;
        Texture2D tex = null;
        try
        {
            if (!_versionsReady) await InitializeAsync(CancellationToken.None);

            pngPath = ModelFramePath(model, action, direction, "png");
            jsonPath = ModelFramePath(model, action, direction, "json");

            // 先取帧表（JSON 只有几 KB），解析后立刻把帧数写进 _frameCounts：
            // 动画/技能时序只需要帧数，图片没解码完也能照常推进，不会再"等资源到位后补播"。
            string json = null;
            try { json = await Mir2OriginResource.GetTextAsync(jsonPath, priority, CancellationToken.None); }
            catch { json = null; /* 无 json 视为整图单帧 */ }

            Mir2AtlasSheet sheet = null;
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    sheet = Mir2AtlasSheet.Parse(json);
                    int frameCount = sheet.PlayableFrameCount;
                    if (frameCount > 0) _frameCounts[key] = frameCount;
                }
                catch (Exception ex)
                {
                    // 帧表损坏：当作无帧表处理（整图单帧），别让已经解析好的元数据影响后续构建。
                    KFramework.MonoGame.PrintTool.LogError(
                        $"[Mir2ObjectAtlas] 帧表解析失败 key={key} jsonLen={json.Length}\n{ex}");
                    sheet = null;
                }
            }

            // 仅当阴影方案需要清除烘焙阴影点时才以可读方式加载（OriginShadowRemover 要 GetData 读回像素）；
            // Normal 档不读像素，无需 CPU 副本。判断统一在 MirTextureSettings.ShouldUseReadable。
            tex = await Mir2OriginResource.GetTextureAsync(pngPath, priority, CancellationToken.None,
                readable: MirTextureSettings.ShouldUseReadable(MirTextureReadableUsage.ModelFrame));
            if (tex == null)
            {
                if (_missingSheet.MarkMissing(key))
                {
                    KFramework.MonoGame.PrintTool.LogError(
                        $"[Mir2ObjectAtlas] 模型图集加载失败(404/不可达) key={key} url={Mir2OriginResource.ImageBaseUrl}/{pngPath}");
                }
                _sheets.TryRemove(key, out _);
                _frameCounts.TryRemove(key, out _);
                return null;
            }

            if (string.IsNullOrEmpty(json))
            {
                // 没有配套帧表：把整张 png 当作只有 "0" 一帧的图集，复用 Mir2AtlasSheet 的解析/构建。
                json = $"{{\"file\":\"f.png\",\"frames\":{{\"0\":{{\"x\":0,\"y\":0,\"w\":{tex.Width},\"h\":{tex.Height}," +
                       $"\"sourceW\":{tex.Width},\"sourceH\":{tex.Height}}}}}}}";
                _frameCounts[key] = 1;
            }

            // 可选：清掉玩家身体模型图集里烘焙的抖动阴影点阵（RGB(16,8,8)），避免深色地板上忽黑忽淡。
            OriginShadowRemover.Remove(tex, key.ToString());

            // 帧表已在取 PNG 之前解析过（sheet != null），这里只补纹理；否则重新解析（含上面的单帧兜底）。
            if (sheet == null) sheet = Mir2AtlasSheet.Parse(json);
            sheet.Build(tex);
            if (sheet.Frames == null || sheet.Frames.Count == 0)
            {
                KFramework.MonoGame.PrintTool.LogError(
                    $"[Mir2ObjectAtlas] 图集帧数为0(空动画) key={key} action={ActionName(action)} png={pngPath} jsonLen={(json?.Length ?? -1)} tex={tex?.Width}x{tex?.Height}");
            }
            else
            {
                _frameCounts[key] = sheet.PlayableFrameCount;
            }
            return sheet;
        }
        catch (Exception ex)
        {
            // 异常也进图集缺失冷却，避免绘制路径每帧重试。
            _missingSheet.MarkMissing(key);
            KFramework.MonoGame.PrintTool.LogError(
                $"[Mir2ObjectAtlas] 图集加载失败 key={key} action={ActionName(action)} png={pngPath} jsonLen=-1 tex={tex?.Width}x{tex?.Height}\n{ex}");
            _sheets.TryRemove(key, out _);
            _frameCounts.TryRemove(key, out _);
            return null;
        }
    }

    /// <summary>取得（或异步加载）一张物品图标纹理。同 iconId 并发只发一次下载，结果常驻复用。</summary>
    public static Task<Texture2D> GetItemTextureAsync(int iconId,
                                                      string iconSubDir = "tool", EResLoadPriority priority = EResLoadPriority.User, CancellationToken ct = default)
    {
        if (iconId <= 0 || Game.Current.GraphicsDevice == null) return NullItemTask;
        if (_missingItem.IsMissing(iconId)) return NullItemTask;
        if (_itemTasks.TryGetValue(iconId, out var cached) && cached != null) return cached;
        // 静态工厂 + 值元组 state，首次加载也不分配闭包。
        return _itemTasks.GetOrAdd(iconId, static (id, s) => LoadItemAsync(id, s.SubDir, s.Priority),
            (SubDir: iconSubDir, Priority: priority));
    }

    private static async Task<Texture2D> LoadItemAsync(int iconId, string iconSubDir, EResLoadPriority priority = EResLoadPriority.User)
    {
        try
        {
            if (!_versionsReady) await InitializeAsync(CancellationToken.None);
            var tex = await Mir2OriginResource.GetTextureAsync(ItemIconPath(iconId, iconSubDir), priority,
                CancellationToken.None);
            if (tex == null)
            {
                if (_missingItem.MarkMissing(iconId))
                {
                    KFramework.MonoGame.PrintTool.LogError(
                        $"[Mir2ObjectAtlas] 物品图标加载失败(404/不可达) iconId={iconId}");
                }
                // 失败任务不驻留，TTL 过期后由 GetItemTextureAsync 重新发起。
                _itemTasks.TryRemove(iconId, out _);
            }
            return tex;
        }
        catch
        {
            _missingItem.MarkMissing(iconId);
            _itemTasks.TryRemove(iconId, out _);
            return null;
        }
    }

    // ===================== 预加载（对齐原始 ActionLoader 急/懒双队列）=====================

    /// <summary>预载某模型所有登记动作 × 所需方向（自己=急队列，出场/换装即齐，不等待绘制）。
    /// 方向数按 modelInfo.totaldir（1→仅 NONE(4)；5→0..4；其余→0..7）；模型不在内嵌表时兜底预载常见动作 0..7。
    /// 仅发起异步请求（命中缓存/在途任务直接返回），不阻塞；缺失帧由本层分类缺失冷却缓存，不会重复请求。</summary>
    public static void PreLoadModel(Mir2ObjectKind kind, int id, EResLoadPriority priority = EResLoadPriority.User)
    {
        if (id <= 0) return;
        if (ExcelTableMgr.TryGetModelActions(id, out var acts) && acts != null)
        {
            foreach (var a in acts)
            {
                int td = ExcelTableMgr.TryGetModelInfo(id, a, out var r) ? r!.totaldir : 8;
                int maxDir = td == 1 ? 4 : 7;
                for (int d = 0; d <= maxDir; d++) Request(kind, id, a, d, priority);
            }
        }
        else
        {
            // 兜底预载官方 11 个动作号里各模型最常见的：1站 2走 3跑 4普攻 5技能攻 10死亡。
            // 12 是早期误把"死亡=12"时留下的（JS 无语义、仅 482 模型有），保留只为兼容个别特效模型。
            // 21/23/24/25/26/27/98/99 是挖矿 / 预览 / 特效 / 单次占位专用，不能整批预载（多数模型 404），
            // 否则会占满浏览器到 CDN 的单域名并发连接，死亡帧在死亡瞬间拉取超时会被缺失冷却拉黑。
            foreach (var a in new[] { 1, 2, 3, 4, 5, 10, 12 })
                for (int d = 0; d <= 7; d++) Request(kind, id, a, d, priority);
        }
    }

    /// <summary>预载某模型单个动作的全部方向（后台懒队列用）：对齐原始 ActionLoader，实体转身/切换动作前先把同动作各方向暖好，避免转向跳帧。
    /// 方向数按该动作的 totaldir（1→仅 NONE(4)；5→0..4；其余→0..7）。</summary>
    public static void PreLoadAction(Mir2ObjectKind kind, int id, int action, EResLoadPriority priority = EResLoadPriority.Background)
    {
        if (id <= 0) return;
        int td = ExcelTableMgr.TryGetModelInfo(id, action, out var r) ? r!.totaldir : DefaultTotalDir;
        int maxDir = td == 1 ? 4 : (td == 5 ? 4 : 7);
        for (int d = 0; d <= maxDir; d++) Request(kind, id, action, d, priority);
    }

    /// <summary>统一后台静默预下载物品/装备图标（iconId）。最低优先级（EResLoadPriority.Background），不阻塞、不等待；
    /// 内部复用 GetItemTextureAsync 的 Key 加载状态逻辑：已下载完成 / 正在下载都直接复用，未下载才开拉。
    /// 供收到服务器消息协议里的任何人的物品/装备、经 GameScene.Bind / GetItemInfo 解析出 icon 时调用。</summary>
    public static void PreLoadItemIcon(int iconId, string iconSubDir = "tool")
    {
        if (iconId <= 0) return;
        _ = GetItemTextureAsync(iconId, iconSubDir, priority: EResLoadPriority.Background);
    }

    /// <summary>该资源当前是否处于缺失冷却（失败后 TTL 内 true，过期放行重试）；状态由本层的分类字典维护。</summary>
    public static bool IsMissing(Mir2ObjectKind kind, int id, int action = ActionStand, int direction = 0)
    {
        if (kind == Mir2ObjectKind.Item) return _missingItem.IsMissing(id);
        return _missingSheet.IsMissing(CacheKey(id, action, direction));
    }

    /// <summary>该 (kind,id,action,dir) 图集是否仍在异步加载中（尚未成功、也未确认缺失）。</summary>
    public static bool IsPending(Mir2ObjectKind kind, int id, int action = ActionStand, int direction = 0)
    {
        var key = CacheKey(id, action, direction);
        if (_missingSheet.IsMissing(key)) return false;
        if (_sheets.TryGetValue(key, out var t) && t != null && !t.IsCompletedSuccessfully) return true;
        return false;
    }

    // ===================== 统一取帧 / 绘制 =====================

    /// <summary>
    /// 从已就绪的独立图集里取第 frameIndex 帧。
    /// MovieClip（mc/res）图集按 PlayOrder 时间线取；普通 frames 图集按帧名排序取；物品返回整图单帧。
    /// 未加载完成返回 false —— 调用方直接跳过绘制即可，绝不在这里同步等网络。
    /// </summary>
    public static bool TryGetSprite(Mir2ObjectKind kind, int id, int action, int direction, int frameIndex,
                                    out KSpriteInfo sprite)
    {
        sprite = null;
        if (kind == Mir2ObjectKind.Item)
        {
            if (_missingItem.IsMissing(id)) return false;
            if (_itemSprites.TryGetValue(id, out sprite) && sprite != null) return true;
            if (!Mir2OriginResource.TryGetTexture(ItemIconPath(id, "tool"), out var tex) || tex == null) return false;
            sprite = new KSpriteInfo(id.ToString(), tex, new Rectangle(0, 0, tex.Width, tex.Height),
                                     new Vector2(tex.Width, tex.Height), Vector2.Zero, false);
            _itemSprites[id] = sprite;
            return true;
        }

        var key = CacheKey(id, action, direction);
        if (_missingSheet.IsMissing(key)) return false;
        if (!_sheets.TryGetValue(key, out var st) || st == null || !st.IsCompletedSuccessfully) return false;
        var sheet = st.Result;
        if (sheet == null || sheet.Frames == null || sheet.Frames.Count == 0) return false;

        if (!sheet.TryGetFrameName(frameIndex, out var frameName)) return false;
        return sheet.Frames.TryGetValue(frameName, out sprite);
    }

    /// <summary>
    /// 取已就绪的独立图集帧数（死亡/各动作动画推进需要知道“共几帧”）。
    /// 未加载完成 / 缺失返回 false（调用方回落默认帧数）。各方向同模型帧数一致，
    /// 优先取请求方向，缺失时回落 dir=0。
    /// </summary>
    public static bool TryGetFrameCount(Mir2ObjectKind kind, int id, int action, int direction, out int count)
    {
        count = 0;
        // 优先用帧表（JSON）算出的帧数：它比 PNG 解码早得多，动画/技能时序不该等图片。
        var key = CacheKey(id, action, direction);
        if (_frameCounts.TryGetValue(key, out count) && count > 0) return true;
        // 回落 dir=0（同模型各方向帧数相同）
        key = CacheKey(id, action, 0);
        if (_frameCounts.TryGetValue(key, out count) && count > 0) return true;

        // 帧表尚未到达时再看图集是否已完成。
        key = CacheKey(id, action, direction);
        if (_sheets.TryGetValue(key, out var st) && st != null && st.IsCompletedSuccessfully
            && st.Result != null && st.Result.Frames != null)
        {
            // 用 PlayableFrameCount（MovieClip 时间线长度 / 普通图集子图数），
            // 与 TryGetFrameName 的取帧口径一致，避免 FrameIndex 被取模绕到错误帧。
            count = st.Result.PlayableFrameCount;
            return count > 0;
        }
        // 回落 dir=0（同模型各方向帧数相同）
        key = CacheKey(id, action, 0);
        if (_sheets.TryGetValue(key, out st) && st != null && st.IsCompletedSuccessfully
            && st.Result != null && st.Result.Frames != null)
        {
            count = st.Result.PlayableFrameCount;
            return count > 0;
        }
        return false;
    }

    /// <summary>
    /// 按注册点绘制模型帧（怪物/NPC/玩家）。该页游资源为 8 方向独立精灵（CDN 上 0..7 各自有真帧），
    /// 因此翻面请求优先改用对应 8 向真帧直接绘制（不再运行时翻面），避免“翻出的 3/2/1 镜像”与
    /// “真正的 5/6/7 姿势”不一致造成的转身跳变；仅当 8 向真帧确实缺失（5 向模型）才回落镜像逻辑。
    /// 枢轴取该模型该动作的 standx/standy（来自 2config.modelInfo，见内嵌 modelInfo_stand.json），
    /// 使脚底对齐角色点；查不到时回落画布中心。物品自动退化为直接按位置绘制。
    /// 数据由 Mir2AtlasSheet 解析（Anchors / SourceW / SourceH），本类只负责统一调度。
    /// </summary>
    /// <param name="preferEightDirFrame">翻面时是否优先改用 5/6/7 真帧图集。</param>
    /// <remarks>
    /// 原版 AnimationPlayerDataSet.getDataAndTurn(action, dir) 的真实规则（main10.25487.1.min.js）：
    /// 该方向图集已加载 → turn=1 直接用 CDN 真帧；未加载 → totaldir==5 && dir>=5 时 turn=-1 取镜像
    /// (5→3/6→2/7→1) 水平翻转。所以"真帧优先"才是原版稳定状态，镜像只是资源未就绪时的回落。
    /// 玩家/怪物/技能刀光必须用同一口径（都传 true），否则身体用 6 向真帧、刀光用 2 向镜像，
    /// 两者姿势差约 10°，会表现为"朝左挥刀时刀光偏左/发歪"。
    /// </remarks>
    public static bool DrawAnchored(Mir2ObjectKind kind, int id, int action, int direction, int frameIndex,
                                    int screenX, int screenY, KFramework.MonoGame.Color? colour = null,
                                    SpriteEffects effects = SpriteEffects.None, float scale = 1f,
                                    int? standX = null, int? standY = null,
                                    MirBlend? blend = null, float rotation = 0f,
                                    bool preferEightDirFrame = true)
    {
        // 原版 getDataAndTurn：该方向真帧已就绪就直接用、不翻面；未就绪时先用镜像，加载完成后再切真帧。
        // preferEightDirFrame=false 时强制保持镜像（仅特殊情况使用，正常一律用默认 true）。
        int loadDir = direction;
        bool flip = (effects & SpriteEffects.FlipHorizontally) != 0;
        if (flip && preferEightDirFrame)
        {
            int rawDir = 8 - direction;
            var key8 = CacheKey(id, action, rawDir);
            bool has8 = _sheets.TryGetValue(key8, out var s8) && s8 != null && s8.IsCompletedSuccessfully
                        && s8.Result != null && s8.Result.Frames != null && s8.Result.Frames.Count > 0;
            if (has8)
            {
                loadDir = rawDir;
                flip = false;
            }
            else if (!_missingSheet.IsMissing(key8))
            {
                // 原版 getDataAndTurn：该方向还没加载时先用镜像播放，同时后台加载真帧；
                // 加载完成后下一帧再切真帧，既不空白也不跳变。
                Request(kind, id, action, rawDir, EResLoadPriority.Visible);
            }
        }
        var drawEffects = flip ? effects : (effects & ~SpriteEffects.FlipHorizontally);

        var key = CacheKey(id, action, loadDir);
        // 约 2/3 模型没有 action=3（跑）图集：确认 404 后回落到走，否则这些角色一跑就整个不绘制。
        // 不能用内嵌 modelInfo 判断（9027 等玩家模型不在表里但 CDN 上确实有 3），只认实际加载结果。
        if (action == ActionRun && _missingSheet.IsMissing(key))
        {
            action = ActionWalk;
            key = CacheKey(id, action, loadDir);
        }
        if (_missingSheet.IsMissing(key)) return false;

        if (kind == Mir2ObjectKind.Item)
            return DrawSpriteAt(kind, id, action, loadDir, frameIndex, screenX, screenY, colour, drawEffects);

        if (!_sheets.TryGetValue(key, out var st) || st == null || !st.IsCompletedSuccessfully) { Request(kind, id, action, loadDir); return false; }
        var sheet = st.Result;
        if (sheet == null || sheet.Frames == null || sheet.Frames.Count == 0) return false;
        if (!sheet.TryGetFrameName(frameIndex, out var frameName)) return false;
        if (!sheet.Frames.TryGetValue(frameName, out var sprite) || sprite == null) return false;

        float ox = 0, oy = 0;
        if (sheet.Anchors != null && sheet.Anchors.TryGetValue(frameName, out var a))
        {
            ox = a.X;
            oy = a.Y;
        }
        var src = sprite.SourceRectangle;
        // 枢轴取该模型该动作的 standx/standy（原始传奇每个部件按自身枢轴对齐角色点，
        // 见 2config.modelInfo）；查不到时回落画布中心，行为与旧逻辑一致。
        int cx, cy;
        if (standX.HasValue && standY.HasValue)
        {
            // 调用方强制指定枢轴（角色多层共享身体锚点，避免某一层缺 standx/standy 回落画布中心造成层间漂移）。
            cx = standX.Value;
            cy = standY.Value;
        }
        else if (!TryGetStand(id, action, out cx, out cy))
        {
            cx = sheet.SourceW > 0 ? sheet.SourceW / 2 : src.Width / 2;
            cy = sheet.SourceH > 0 ? sheet.SourceH / 2 : src.Height / 2;
        }
        // 按 scale 缩放：把“注册点(cx,cy)在画布中的像素位置”映射到屏幕 (screenX,screenY)。
        // 全程浮点、不再 Math.Round 成整型 —— 交由引擎 SpriteBatch 的浮点目标矩形做亚像素定位，
        // 消除 1827/1910 这类每帧 offX/offY 抖动（±2px ×缩放）在整型取整边界翻转造成的脚点轻微晃动，
        // 与原始 Egret（浮点定位）行为一致。
        float dw = src.Width * scale;
        float dh = src.Height * scale;
        float dx = screenX + (ox - cx) * scale;
        // 镜像（仅 5 向模型回落路径会走到这里）：把目标矩形整体以 screenX 为轴镜像，注册点保持不动；
        // DXManager.Draw 的 FlipHorizontally 在矩形内翻面，二者合起来即绕角色点翻。
        if (flip)
            dx = 2 * screenX - dx - dw;
        float dy = screenY + (oy - cy) * scale;
        var blendState = blend ?? MirBlend.Normal;
        if (rotation != 0f)
        {
            // 带旋转时让 dst 落在锚点(screenX,screenY)，origin 为帧内枢轴相对裁剪帧左上角的位置，
            // 这样旋转绕 model 枢轴(cx,cy)进行，锚定结果与无旋转的 DrawAnchored 完全一致。
            var dst = new RectangleF(screenX, screenY, Math.Max(1f, dw), Math.Max(1f, dh));
            var origin = new KFramework.MonoGame.Vector2((cx - ox) * scale, (cy - oy) * scale);
            DXManager.Draw(sprite.Texture, src, dst, colour ?? CommonColor.White, blendState, rotation, origin);
        }
        else
        {
            DXManager.Draw(sprite.Texture, src, new RectangleF(dx, dy, Math.Max(1f, dw), Math.Max(1f, dh)),
                           colour ?? CommonColor.White, blendState, drawEffects);
        }
        return true;
    }

    /// <summary>
    /// 自定义半透明阴影：取身体帧纹理，染黑半透明、压扁贴在脚底，替代模型自带的不透明烘焙点阵。
    /// 半透明连续值不受动作帧点数变化/地板底色影响，各处表现一致（对齐原版 Shadow 对象）。
    /// 仅在 OriginShadowMode.Custom 档由角色绘制调用；资源未就绪返回 false。
    /// </summary>
    public static bool DrawCustomShadow(Mir2ObjectKind kind, int model, int action, int direction, int frameIndex,
                                        int screenX, int screenY, int? standX = null, int? standY = null,
                                        SpriteEffects effects = SpriteEffects.None, float scale = 1f)
    {
        int loadDir = direction;
        bool flip = (effects & SpriteEffects.FlipHorizontally) != 0;
        if (flip)
        {
            int rawDir = 8 - direction;
            var key8 = CacheKey(model, action, rawDir);
            bool has8 = _sheets.TryGetValue(key8, out var s8) && s8 != null && s8.IsCompletedSuccessfully
                        && s8.Result != null && s8.Result.Frames != null && s8.Result.Frames.Count > 0;
            if (has8) { loadDir = rawDir; flip = false; }
        }
        var key = CacheKey(model, action, loadDir);
        if (_missingSheet.IsMissing(key)) return false;
        if (!_sheets.TryGetValue(key, out var st) || st == null || !st.IsCompletedSuccessfully) { Request(kind, model, action, loadDir, EResLoadPriority.Visible); return false; }
        var sheet = st.Result;
        if (sheet == null || sheet.Frames == null || sheet.Frames.Count == 0) return false;
        if (!sheet.TryGetFrameName(frameIndex, out var frameName)) return false;
        if (!sheet.Frames.TryGetValue(frameName, out var sprite) || sprite == null) return false;

        float ox = 0, oy = 0;
        if (sheet.Anchors != null && sheet.Anchors.TryGetValue(frameName, out var a)) { ox = a.X; oy = a.Y; }
        var src = sprite.SourceRectangle;
        int cx, cy;
        if (standX.HasValue && standY.HasValue) { cx = standX.Value; cy = standY.Value; }
        else if (!TryGetStand(model, action, out cx, out cy))
        {
            cx = sheet.SourceW > 0 ? sheet.SourceW / 2 : src.Width / 2;
            cy = sheet.SourceH > 0 ? sheet.SourceH / 2 : src.Height / 2;
        }

        // 严格对齐原版 Shadow 对象（main10.25341.1.min.js 的 Shadow.init / setType）：
        //   身体帧原尺寸 + ShadowMatrix(斜率 tan(-20°)、垂直压扁 0.5) + shader 染黑 alpha=0.6。
        //   原版没写死任何"阴影宽高"，尺寸就是身体帧本身，全靠这个斜切矩阵压到地面。
        // 用 RenderTransform 施加斜切（行向量：x'=M11*x+M21*y, y'=M12*x+M22*y）；画完立即恢复。
        float shear = ShadowShear;
        float squashY = ShadowSquashY;

        float dw = src.Width * scale;
        float dh = src.Height * scale;
        float dx = screenX + (ox - cx) * scale;
        if (flip) dx = 2 * screenX - dx - dw;
        float dy = screenY + (oy - cy) * scale;

        // 绕脚底(screenX,screenY)做斜切+压扁：先把原点平移到脚底，再施加矩阵，再平移回来。
        // 行向量合成 translate(-foot) * shearMatrix * translate(foot)。
        float m11 = ShadowWidthScale;
        float m21 = shear;
        float m22 = squashY;
        // 绕脚底缩放：tx 用 m11（原写死 1f），否则水平收窄后阴影会相对脚底右移。
        float tx = screenX - (screenX * m11 + screenY * m21);
        float ty = screenY - (screenX * 0f + screenY * m22);
        var shadowTransform = new Matrix4x4
        {
            M11 = m11, M12 = 0f, M21 = m21, M22 = m22, M33 = 1f, M44 = 1f,
            M41 = tx, M42 = ty
        };

        // 不手动 FlushSprite：BeginSprite 会按 RenderTransform 差异自动切批（见 DXManager.BeginSprite 的
        // _batchTransform 比较），设/恢复 transform 后下一次 Draw 自动切回，省掉每角色两次强制收批。
        var savedTransform = DXManager.RenderTransform;
        try
        {
            DXManager.RenderTransform = shadowTransform;
            DXManager.Draw(sprite.Texture, src, new RectangleF(dx, dy, Math.Max(1f, dw), Math.Max(1f, dh)),
                           CustomShadowColour, MirBlend.Normal, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
        }
        finally
        {
            DXManager.RenderTransform = savedTransform;
        }
        return true;
    }

    /// <summary>
    /// 按位置绘制：目标尺寸取帧的原始尺寸（物品格子最常用）。
    /// 统一绘制出口，走与 MirImageControl 图集分支同一条 DXManager.Draw 重载。
    /// 资源未就绪返回 false，调用方无需任何额外处理。
    /// </summary>
    public static bool DrawSpriteAt(Mir2ObjectKind kind, int id, int action, int direction, int frameIndex,
                                    int x, int y, KFramework.MonoGame.Color? colour = null,
                                    SpriteEffects effects = SpriteEffects.None)
    {
        if (!TryGetSprite(kind, id, action, direction, frameIndex, out var sprite) || sprite == null)
            return false;

        var src = sprite.SourceRectangle;
        DXManager.Draw(sprite.Texture, src, new Rectangle(x, y, src.Width, src.Height),
                       colour ?? CommonColor.White, MirBlend.Normal, effects);
        return true;
    }

    /// <summary>
    /// 把已就绪的物品图标等比缩放、居中画进 (x,y,boxW,boxH) 格子。
    /// 页游 icon/tool/*.png 实测多为 48~54px，而 Crystal 格子是 36×32 / 60×60，
    /// 用 DrawSpriteAt 按原尺寸画会溢出格子；未就绪返回 false（调用方回落 .Lib 或跳过）。
    /// </summary>
    public static bool DrawItemIconFit(int iconId, int x, int y, int boxW, int boxH,
                                      KFramework.MonoGame.Color? colour = null)
    {
        if (iconId <= 0 || boxW <= 0 || boxH <= 0) return false;
        if (!TryGetSprite(Mir2ObjectKind.Item, iconId, 0, 0, 0, out var sprite) || sprite == null)
            return false;

        var src = sprite.SourceRectangle;
        if (src.Width <= 0 || src.Height <= 0) return false;

        float scale = Math.Min((float)boxW / src.Width, (float)boxH / src.Height);
        int w = Math.Max(1, (int)Math.Round(src.Width * scale));
        int h = Math.Max(1, (int)Math.Round(src.Height * scale));
        var dst = new Rectangle(x + (boxW - w) / 2, y + (boxH - h) / 2, w, h);
        DXManager.Draw(sprite.Texture, src, dst, colour ?? CommonColor.White,
                       MirBlend.Normal, SpriteEffects.None);
        return true;
    }

    /// <summary>获取模型帧的实际绘制矩形（屏幕坐标），用于鼠标命中检测；与 DrawAnchored 完全一致的坐标公式
    /// （8 向真帧优先、standx/standy 枢轴、镜像绕角色点），保证命中框与显示像素完全对齐。
    /// 资源未就绪或缺失返回 false。mirror 表示逻辑方向 5..7（需绕角色点翻面）。</summary>
    public static bool TryGetDrawRect(Mir2ObjectKind kind, int id, int action, int direction, int frameIndex,
                                      int screenX, int screenY, out Rectangle rect, float scale = 1f, bool mirror = false,
                                      int? standX = null, int? standY = null)
    {
        rect = default(Rectangle);
        if (kind == Mir2ObjectKind.Item) return false;

        // 与 DrawAnchored 完全一致：真帧已就绪才用真帧，未就绪时按镜像算（正好与当前绘制一致）。
        int loadDir = direction;
        bool flip = mirror;
        if (flip)
        {
            int rawDir = 8 - direction;
            var key8 = CacheKey(id, action, rawDir);
            bool has8 = _sheets.TryGetValue(key8, out var s8) && s8 != null && s8.IsCompletedSuccessfully
                        && s8.Result != null && s8.Result.Frames != null && s8.Result.Frames.Count > 0;
            if (has8) { loadDir = rawDir; flip = false; }
        }

        var key = CacheKey(id, action, loadDir);
        // 与 DrawAnchored 保持一致：没有跑图集的模型回落到走。
        if (action == ActionRun && _missingSheet.IsMissing(key))
        {
            action = ActionWalk;
            key = CacheKey(id, action, loadDir);
        }
        if (_missingSheet.IsMissing(key)) return false;
        if (!_sheets.TryGetValue(key, out var st) || st == null || !st.IsCompletedSuccessfully) return false;
        var sheet = st.Result;
        if (sheet == null || sheet.Frames == null || sheet.Frames.Count == 0) return false;
        if (!sheet.TryGetFrameName(frameIndex, out var frameName)) return false;
        if (!sheet.Frames.TryGetValue(frameName, out var sprite) || sprite == null) return false;
        int ox = 0, oy = 0;
        if (sheet.Anchors != null && sheet.Anchors.TryGetValue(frameName, out var a))
        { ox = (int)a.X; oy = (int)a.Y; }
        var src = sprite.SourceRectangle;
        int cx, cy;
        if (standX.HasValue && standY.HasValue)
        {
            // 调用方强制指定枢轴（角色多层共享身体锚点，避免某一层缺 standx/standy 回落画布中心造成层间漂移），
            // 与 DrawAnchored 行为一致。
            cx = standX.Value;
            cy = standY.Value;
        }
        else if (!TryGetStand(id, action, out cx, out cy))
        {
            cx = sheet.SourceW > 0 ? sheet.SourceW / 2 : src.Width / 2;
            cy = sheet.SourceH > 0 ? sheet.SourceH / 2 : src.Height / 2;
        }
        int dw = (int)Math.Round(src.Width * scale);
        int dh = (int)Math.Round(src.Height * scale);
        int dx = (int)Math.Round(screenX + (ox - cx) * scale);
        if (flip) dx = 2 * screenX - dx - dw;
        int dy = (int)Math.Round(screenY + (oy - cy) * scale);
        rect = new Rectangle(dx, dy, Math.Max(1, dw), Math.Max(1, dh));
        return true;
    }
}
