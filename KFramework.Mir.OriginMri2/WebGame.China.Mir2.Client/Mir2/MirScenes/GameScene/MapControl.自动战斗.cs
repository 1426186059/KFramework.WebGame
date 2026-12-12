using Client;
using Client.MirControls;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirScenes;
using WebGame.Mir2.MonoGame.Client;

/// <summary>
/// 自动战斗 / 自动施法（partial）：
/// 原 MapControl.cs 的自动战斗主循环（模式开关、追怪、巡逻、点地面解除）与
/// MapControl.技能.cs 的自动施法决策（技能排序、法师火墙/冰咆哮/雷电术规则、手动施法保护）
/// 全部集中在本文件。手动的 UseMagic 与受击/移动等输入逻辑仍在原文件。
/// </summary>
public sealed partial class MapControl
{
    // ===== 自动运行模式：自动战斗 / 自动寻路 / 关闭，三者互斥，统一由 Mode 管理 =====
    public enum EUserAutoMode
    {
        AutoOff,    // 都关闭
        AutoFight,  // 自动战斗
        AutoPath,   // 自动寻路（大地图/点地面）
    }

    private EUserAutoMode _mode = EUserAutoMode.AutoOff;
    public EUserAutoMode Mode
    {
        get { return _mode; }
        set
        {
            if (_mode == value) return;
            EUserAutoMode old = _mode;
            _mode = value;
            // 离开寻路态时清掉路径，避免残留路径被下一帧消费。
            if (old == EUserAutoMode.AutoPath && _mode != EUserAutoMode.AutoPath)
                CurrentPath = null;
            // 任何模式切换都清掉追击路径。
            ClearChasePath();
        }
    }

    // 兼容包装：现有代码大量读写 AutoFight / AutoPath，统一转发到 Mode。
    // 设为 true 会把另一种模式自动关掉（天然互斥）。
    public bool AutoFight
    {
        get { return _mode == EUserAutoMode.AutoFight; }
        set { if (value) Mode = EUserAutoMode.AutoFight; else if (_mode == EUserAutoMode.AutoFight) Mode = EUserAutoMode.AutoOff; }
    }
    public bool AutoPath
    {
        get { return _mode == EUserAutoMode.AutoPath; }
        set { if (value) Mode = EUserAutoMode.AutoPath; else if (_mode == EUserAutoMode.AutoPath) Mode = EUserAutoMode.AutoOff; }
    }

    // ========================================================================
    //  自动战斗 · 可调参数（全部集中在这里，直接改数值即可，无需动下面的逻辑）
    //  （原始传奇 autoFightType=1）
    // ========================================================================
    public const int AutoFightSearchRange = 50;      // 搜索怪物的最大距离（格）：超过这个距离的怪不追
    public const int AutoWanderMaxSteps = 12;        // 无怪时朝一个方向连续跑动的最大步数（每步跑 2~3 格），跑满后换方向
    public const int AutoFightScanInterval = 400;     // 每隔多少毫秒重新扫描一次怪物（越小反应越快、越费性能）
    public const long AutoFightGroundHintWindow = 5000; // 点地面提示后，多少秒内再点可解除自动战斗
    // ========================================================================

    // 自动战斗运行时状态：Mode==Fight 时扫描 AutoFightSearchRange 格内怪物自动追击攻击；无怪则定向巡逻。
    private static long _autoFightNextScan;          // 下次扫描怪物的时间
    private static MirDirection _autoWanderDir = MirDirection.Up; // 无怪巡逻方向
    private static int _autoWanderSteps;              // 当前方向已走步数
    private static long _autoFightGroundHintTime;     // 首次点击地面、提示"再次点击解除"的时间

    /// <summary>
    /// 自动战斗中点击地面：首次点击冒泡提示"再次点击解除"，5 秒内的第二次点击真正解除自动战斗。
    /// 通过 GameScene.Scene.MapControl 访问实例字段 AutoFight（本类多处逻辑为 static）。
    /// </summary>
    private static void HandleAutoFightGroundClick()
    {
        MapControl map = GameScene.Scene == null ? null : GameScene.Scene.MapControl;
        if (map == null || !map.AutoFight)
        {
            _autoFightGroundHintTime = 0;
            return;
        }

        long now = CMain.Time;
        if (_autoFightGroundHintTime > 0 && now - _autoFightGroundHintTime <= AutoFightGroundHintWindow)
        {
            // 5 秒内第二次点击地面 → 解除
            map.AutoFight = false;
            _autoFightGroundHintTime = 0;
            return;
        }

        // 首次点击：冒泡提示并记录时间
        _autoFightGroundHintTime = now;
        MirBubbleToast.Show("再次点击地面，解除自动战斗状态");
    }

    /// <summary>开关自动战斗时调用，清掉"再次点击地面解除"的计时，避免下次开启后残留计时误触。</summary>
    public static void ResetAutoFightGroundHint()
    {
        _autoFightGroundHintTime = 0;
        _autoFightNextScan = 0;
        // 对齐原始 JS setAutoFight：每次重新开启自动战斗都从手动偏好技能重新起一轮轮播。
        _lastAutoCastSkillId = 0;
    }

    /// <summary>
    /// 自动战斗核心：AutoFightSearchRange 格内找最近可攻击怪 → 追击并攻击；无怪则定向巡逻（防原地往返）。
    /// 由 CheckInput 在手动输入之前调用；一切移动/攻击仍走引擎标准 QueuedAction 流程。
    /// </summary>
    private void ProcessAutoFight()
    {
        if (User == null || User.Dead || User.RidingMount) { AutoFight = false; return; }
        // 安全区不自动打怪（避免站桩），但也不动。
        if (M2CellInfo == null) return;

        // 移动/攻击指令每帧重新压入 QueuedAction（与手动寻路一致）。
        // 绝不能限频（如 120ms）：UserObject.ProcessFrames 在动画每推进一帧就会清掉 QueuedAction，
        // 限频会让指令在角色尚未走完当前步时被清空、下一步丢失，表现为“走一步卡一下”。
        // 攻击频率另有 GameScene.AttackTime 约束，怪物扫描另有 _autoFightNextScan 约束，均不会每帧执行。

        // ===== 目标锁定 =====
        // 只要当前目标还活着、且在搜索范围内，就一直打它，绝不因为“附近有更近的怪”而换目标。
        // 换目标会清掉追击路径；在墙边绕路时换目标正是来回震荡的元凶。
        // 只有目标丢失/死亡/超出搜索范围，或 A* 反复判定不可达（见 ChaseTarget）时才重选。
        MapObject target = MapObject.CanAttackTargetObject;
        if (target == null || target.Dead ||
            !Functions.InRange(target.CurrentLocation, User.CurrentLocation, AutoFightSearchRange))
        {
            target = FindAutoFightTarget();
            if (target != null)
                MapObject.SelectTarget(target); // 统一设置攻击目标+法术目标+脚底环
            else
            {
                // 无怪：清掉攻击目标与追击路径，进入巡逻
                MapObject.SelectTarget(null);
                ClearChasePath();
            }
        }

        if (target != null && !target.Dead && Functions.InRange(target.CurrentLocation, User.CurrentLocation, AutoFightSearchRange))
        {
            // 上一帧已经排好刺杀/逐日/开天这一刀时，本帧不能再按“目标不在 1 格内”去追击，
            // 否则 QueuedAction 会被 Running 覆盖，服务端收到的就是朝空方向挥刀。
            if (IsNextAttackPending()) return;

            // 玩家手动施法被节奏挡下时暂存的那一发：节奏一开先按玩家选的技能出手，
            // 否则会被自动战斗自己的选择（比如雷电术）抢走，表现成"按了冰咆哮却打出雷电术"。
            if (TryManualCastRetry()) return;

            // 先按技能自身 releaseDis 尝试施法：逐日/开天 4 格、刺杀 2 格，
            // 绝不因为"近战普攻只有 1 格"就先把角色走到怪物跟前。
            if (CMain.Time > GameScene.AttackTime && !GameScene.InCommonCD)
            {
                if (TryAutoCastSpell(target)) return;
            }

            // 没挑到可用技能 → 只有普通近战(1 格)/弓手射程内才挥刀，否则继续追击。
            int attackRange = (User.Class == MirClass.Archer && User.HasClassWeapon) ? Globals.MaxAttackRange : 1;
            if (!Functions.InRange(target.CurrentLocation, User.CurrentLocation, attackRange))
            {
                // 未在攻击范围 → 统一交给 ChaseTarget：用一条有记忆的 A* 路径追到底，
                // 不再每帧用无记忆的 CanWalk 贪心贴墙（那会在墙角左右偏交替、两格间来回震荡）。
                ChaseTarget(target);
                return;
            }

            // 普攻和施法共用同一个攻击节奏（原始传奇 attIntval，最低 1 秒）：
            // 冷却没到就原地等下一刀，绝不能每帧重新排 Attack1——否则动作一播完就立刻接下一刀，
            // 表现就是"平A有时候很快"。
            if (CMain.Time > GameScene.AttackTime && !GameScene.InCommonCD && CanRideAttack() && !User.Poison.HasFlag(PoisonType.Dazed))
            {
                MirDirection face = Functions.DirectionFromPoint(User.CurrentLocation, target.CurrentLocation);
                User.QueuedAction = new QueuedAction { Action = MirAction.Attack1, Direction = face, Location = User.CurrentLocation };
            }
            return;
        }

        // ===== 无怪：清掉追击路径并定向巡逻（防原地往返）=====
        ClearChasePath();
        AutoWander();
    }

    // ===== 自动战斗追击路径（有记忆，杜绝墙角来回震荡）=====
    private System.Collections.Generic.List<Point> _chasePath;   // 到目标的路径点（不含起点）
    private uint _chaseTargetId;                                // 当前路径对应的目标
    private long _chaseNextBuild;                               // 下次允许重算路径的时间（节流）

    private void ClearChasePath()
    {
        _chasePath = null;
        _chaseTargetId = 0;
    }

    /// <summary>
    /// 自动战斗追击：用一条有记忆的 A* 路径走到底。
    /// 路径一旦建立就锁定走完，不因玩家/怪的小幅移动而重算（重算会让墙两侧路径翻转 → 来回走）。
    /// 只有三种情况重算：目标变了、路径走完、路径下一格被堵。
    /// A* 一次即可判断有无路：有路就走；无路（真不可达）才由外层换目标。
    /// </summary>
    private void ChaseTarget(MapObject target)
    {
        if (PathFinder == null || target == null || target.Dead) return;
        Point me = User.CurrentLocation;

        // 目标变了 → 丢弃旧路径。
        if (_chaseTargetId != target.ObjectID)
            ClearChasePath();

        // 沿已有路径走（优先于任何 CanWalk）。
        if (_chasePath != null)
        {
            // 找到 me 在路径中的位置，剔除它及之前所有点。
            // 跑 2 格会一次跳过 2 个节点，第 1 个节点不会被 me 精确命中，必须按索引整体剔除，
            // 否则残留的旧节点会让人往回走（沿墙来回）。
            int reached = -1;
            for (int i = 0; i < _chasePath.Count; i++)
            {
                if (_chasePath[i] == me) { reached = i; break; }
            }

            if (reached >= 0)
            {
                _chasePath.RemoveRange(0, reached + 1);
            }
            // 若 me 未精确命中任何节点，但【紧邻】路径首点（下一步就能走到），也算有效，继续走。
            // 只有 me 离路径首点 > 1 格（服务端拉回/跑动严重脱节）才判定脱节、清路径重算，
            // 避免墙边因斜向节点与正交实际位置差一格而频繁重算、卡在节流上。
            else if (_chasePath.Count > 0 &&
                     Math.Max(Math.Abs(_chasePath[0].X - me.X), Math.Abs(_chasePath[0].Y - me.Y)) > 1)
            {
                ClearChasePath();
            }

            if (_chasePath != null && _chasePath.Count == 0)
            {
                ClearChasePath();
                return;   // 到达怪邻格，下一帧走正常攻击判定
            }

            if (_chasePath != null && _chasePath.Count > 0)
            {
                Point next = _chasePath[0];
                if (EmptyCell(next))
                {
                    ChaseMoveAlongPath(me);
                    return;
                }
                // 下一格被动态对象占了 → 清掉，稍后重算。
                ClearChasePath();
            }
        }

        // 需要建路径：带节流，A* 一次判断有无路。
        if (CMain.Time < _chaseNextBuild) return;
        _chaseNextBuild = CMain.Time + AutoPathReplanInterval;

        _chasePath = BuildPathToMonster(me, target.CurrentLocation);
        _chaseTargetId = target.ObjectID;

        if (_chasePath == null || _chasePath.Count == 0)
        {
            // 真不可达（A* 找不到路）→ 换目标，让下次扫描换一只，不在这里死磕。
            MapObject.SelectTarget(null);
            ClearChasePath();
            return;
        }

        ChaseMoveAlongPath(me);
    }

    /// <summary>
    /// 沿追击路径移动一步：能跑就跑（跨 runDistance 格），否则走一格。
    /// 注意：这里【不主动删除路径节点】。动作要下一帧才执行、CurrentLocation 才会更新；
    /// 路径节点的剔除统一由 ChaseTarget 开头的 while(_chasePath[0]==me) 根据实际位置驱动，
    /// 跑 2 格后下一帧会自动剔除 2 个节点，走 1 格剔除 1 个，始终与实际落点对齐。
    /// </summary>
    private void ChaseMoveAlongPath(Point me)
    {
        if (_chasePath == null || _chasePath.Count == 0) return;

        Point next = _chasePath[0];
        MirDirection dir = Functions.DirectionFromPoint(me, next);
        int runDistance = (User.RidingMount || (User.Sprint && !User.Sneaking)) ? 3 : 2;

        // 能跑：引擎节奏允许 + 前方 runDistance 格都是空且沿同一方向（路径直线段），
        // 且落点正好是路径第 runDistance 个节点——这样下一帧按实际位置剔除不会错位。
        if (GameScene.CanRun && CMain.Time > GameScene.NextRunTime && User.HP >= 10
            && CanRun(dir) && _chasePath.Count >= runDistance)
        {
            bool straight = true;
            for (int i = 0; i < runDistance; i++)
            {
                if (_chasePath[i] != Functions.PointMove(me, dir, i + 1) || !EmptyCell(_chasePath[i]))
                {
                    straight = false;
                    break;
                }
            }
            if (straight)
            {
                User.QueuedAction = new QueuedAction
                {
                    Action = MirAction.Running,
                    Direction = dir,
                    Location = Functions.PointMove(me, dir, runDistance)
                };
                return;
            }
        }

        // 走一格（同样不删节点，由 while 按实际位置剔除）。
        if (CanWalk(dir))
        {
            User.QueuedAction = new QueuedAction
            {
                Action = MirAction.Walking,
                Direction = dir,
                Location = Functions.PointMove(me, dir, 1)
            };
        }
    }

    /// <summary>
    /// 建一条从 from 到怪物某个可走邻格的路径（不含起点）；A* 不可达返回 null。
    /// 终点优先选“朝向玩家”那一侧的邻格：怪物不动时该格固定，重算不会在墙两侧翻转。
    /// </summary>
    private System.Collections.Generic.List<Point> BuildPathToMonster(Point from, Point monsterCell)
    {
        // 按“离 from 最近的优先”收集所有可走邻格作为候选。
        System.Collections.Generic.List<Point> candidates = new System.Collections.Generic.List<Point>();
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                Point cell = new Point(monsterCell.X + dx, monsterCell.Y + dy);
                if (!EmptyCell(cell)) continue;
                candidates.Add(cell);
            }
        }
        if (candidates.Count == 0) return null;   // 怪四周全被堵死

        // 依次尝试候选邻格做 A*，取第一条能走通的路径（A* 一次成功即返回）。
        // 先试朝向玩家那个方向，让终点稳定、少绕路。
        MirDirection towardMe = Functions.DirectionFromPoint(monsterCell, from);
        candidates.Sort((a, b) =>
        {
            int dirA = (int)Functions.DirectionFromPoint(monsterCell, a);
            int dirB = (int)Functions.DirectionFromPoint(monsterCell, b);
            int da = Math.Min(Math.Abs(dirA - (int)towardMe), 8 - Math.Abs(dirA - (int)towardMe));
            int db = Math.Min(Math.Abs(dirB - (int)towardMe), 8 - Math.Abs(dirB - (int)towardMe));
            if (da != db) return da.CompareTo(db);
            return Math.Max(Math.Abs(a.X - from.X), Math.Abs(a.Y - from.Y))
                 .CompareTo(Math.Max(Math.Abs(b.X - from.X), Math.Abs(b.Y - from.Y)));
        });

        foreach (Point goal in candidates)
        {
            var pathPoints = PathFinder.FindPath(from, goal, 20);
            if (pathPoints == null || pathPoints.Count <= 1) continue;

            var list = new System.Collections.Generic.List<Point>();
            for (int i = 1; i < pathPoints.Count; i++)
                list.Add(pathPoints[i].Location);
            return list;
        }
        return null;   // 所有邻格都不可达 → 真无路
    }

    /// <summary>扫描 AutoFightSearchRange 格内最近的可攻击怪物，排除宝宝/宠物/特殊 AI。</summary>
    private MapObject FindAutoFightTarget()
    {
        MapObject best = null;
        int bestDist = int.MaxValue;
        Point me = User.CurrentLocation;
        foreach (var ob in ObjectsList)
        {
            if (!(ob is MonsterObject monster) || monster.Dead) continue;
            if (monster.AI == 64 || monster.AI == 70 || monster.AI == 6) continue; // 宠物/宝宝/特殊
            if (monster.MasterObjectId != 0) continue;                            // 有主人的召唤物不打
            if (monster.Name != null && monster.Name.EndsWith(")")) continue;    // 宝宝类命名（如"神兽(宝宝)"）
            int d = Math.Max(Math.Abs(monster.CurrentLocation.X - me.X), Math.Abs(monster.CurrentLocation.Y - me.Y));
            if (d > AutoFightSearchRange || d >= bestDist) continue;
            bestDist = d;
            best = monster;
        }
        return best;
    }

    /// <summary>无怪巡逻：同一方向连续走若干步再换方向，换方向时排除反方向，杜绝原地来回。</summary>
    private void AutoWander()
    {
        // 当前方向走满步数 -> 换一个非反方向的新方向。
        // 从当前方向左右偏转找可走方向，明显排除正后方（反方向），杜绝 A→B→A 来回。
        if (_autoWanderSteps <= 0 || !CanWalkDir(_autoWanderDir))
        {
            int cur = (int)_autoWanderDir;
            int opposite = (cur + 4) % 8;
            // 优先小角度偏转（±1、±2、±3），最后才考虑其它。
            int[] offsets = { -1, 1, -2, 2, -3, 3 };
            MirDirection pick = _autoWanderDir;
            bool found = false;
            for (int i = 0; i < offsets.Length; i++)
            {
                int nd = (cur + offsets[i] + 8) % 8;
                if (nd == opposite) continue;              // 绝不走回头路
                if (CanWalkDir((MirDirection)nd)) { pick = (MirDirection)nd; found = true; break; }
            }
            if (!found) pick = _autoWanderDir;             // 极端全堵：原地保持（下一步仍会被阻挡，不会来回）
            _autoWanderDir = pick;
            _autoWanderSteps = CMain.Random.Next(6, AutoWanderMaxSteps + 1);
        }

        if (CanWalkDir(_autoWanderDir))
        {
            AutoMoveStep(_autoWanderDir);
            _autoWanderSteps--;
        }
    }

    /// <summary>
    /// 自动战斗移动一步：能跑就跑（与手动寻路 AutoPath 完全相同的跑步条件），否则走一格。
    /// 跑步距离非骑乘 2 格 / 骑乘 3 格，与引擎 Running 动作一致。
    /// </summary>
    private void AutoMoveStep(MirDirection dir)
    {
        // 必须和服务端 HumanObject.Run 的 steps 一致：RidingMount || ActiveSwiftFeet(客户端 Sprint) ? 3 : 2。
        // 少算 Sprint 时服务端跑 3 格、客户端只预测 2 格 → 每次都被 global::Web_Mir2.Shared.Protocol.sc_UserLocation 拉回并锁输入 400ms。
        int runDistance = (User.RidingMount || (User.Sprint && !User.Sneaking)) ? 3 : 2;
        // 条件与手动寻路 AutoPath 完全一致（含 GameScene.CanRun 的跑/走节奏锁）：
        // 少任何一项都会让客户端预测格数与服务端判定不一致，服务端回 global::Web_Mir2.Shared.Protocol.sc_UserLocation 把人拉回原位。
        if (GameScene.CanRun && CanRun(dir) && CMain.Time > GameScene.NextRunTime && User.HP >= 10)
        {
            User.QueuedAction = new QueuedAction
            {
                Action = MirAction.Running,
                Direction = dir,
                Location = Functions.PointMove(User.CurrentLocation, dir, runDistance)
            };
            return;
        }

        if (CanWalk(dir))
        {
            User.QueuedAction = new QueuedAction
            {
                Action = MirAction.Walking,
                Direction = dir,
                Location = Functions.PointMove(User.CurrentLocation, dir, 1)
            };
        }
    }

    private bool CanWalkDir(MirDirection dir)
    {
        return !User.InTrapRock && EmptyCell(Functions.PointMove(User.CurrentLocation, dir, 1));
    }

    // ===== 自动战斗智能施法（区别于手动 UseSpell）=====
    // 一次决策完成：优先主动施放技能(global::Web_Mir2.Shared.Protocol.cs_UseSkill) → 其次下一击技能(global::Web_Mir2.Shared.Protocol.cs_UseSkill 带 Spell) → 都没有则纯普攻。
    // 所有"技能可用"判断统一走 GameScene.IsMagicReady（已学 + CD + MP）。
    private long _autoCastNextTry;

    // 原始传奇 JS ArpgInstanceData.freeAutoSkills 默认值：手动用过其中技能后，
    // 自动战斗首个偏好（freeAutoSkllID）就用它。注意这不是自动战斗的候选白名单，
    // 战士随攻击技能（烈火/开天/逐日/十步）不在表里也照样会被自动战斗使用。
    private static readonly int[] FreeAutoSkills =
    {
        11031, 11041, 12051, 12081, 12131, 12141, 12151, 13041, 13141, 10101
    };

    // 法师自动战斗的固定出手顺序（原始传奇法师 AI）：先铺火墙，群怪冰咆哮，单体雷电术。
    // 火墙 5config.skill 里没有 isAuto 字段，也不是随攻击技能，必须在这里单独放行。
    private const int WizardFireWallSkillId = 12091;
    private const int WizardThunderBoltSkillId = 12051;
    private const int WizardIceStormSkillId = 12131;

    // 目标身边还有别的怪（群怪）时的顺序：冰咆哮(9目标) → 流星火雨(5) → 爆裂火焰(9) → 其余单体。
    private static readonly int[] WizardGroupSkillPriority =
    {
        WizardIceStormSkillId, 12151, 12081, WizardThunderBoltSkillId, 12141, 12061, 12011
    };

    // 单怪时的顺序：雷电术 → 灭天火 → 冰咆哮 → 其余。冰咆哮排在后面只作兜底，
    // 避免单体也一直放群攻把蓝耗光。
    private static readonly int[] WizardSingleSkillPriority =
    {
        WizardThunderBoltSkillId, 12141, WizardIceStormSkillId, 12151, 12081, 12061, 12011
    };

    // 火墙的最小间隔：服务端一堵墙持续几十秒，且有 FireWallCount 上限（超了会回收最旧的一堵或直接拒绝）。
    // 没有这道节流，客户端"目标脚下没墙"会每个攻击节奏都去尝试铺墙，蓝全烧在墙上、伤害技能一发都放不出来。
    private static long _wizardFireWallNextAllowed;

    // 原始传奇 JS GuajiAINew.getCareerSkill(1,...) 的战士随攻击技能优先级（高 → 低）：
    // 十步一杀 > 烈火剑法 > 逐日剑法 > 开天斩 > 半月弯刀 > 刺杀剑术。
    // 这六个都是"挥刀时带出来"的技能，原始 JS 只要求"已学 + CD + MP"，
    // 不看 isAuto，也不看技能栏快捷键——学会了就必须被自动战斗使用。
    private static readonly int[] WarriorNextAttackPriority =
    {
        11201, 11061, 11081, 11071, 11041, 11031
    };

    // JS freeAutoSkllID：玩家手动用过候选技能后，作为自动战斗的【首次偏好】。
    // 注意只影响刚开自动战斗的第一发，之后和战士一样按 CD 就绪情况轮换——
    // 战士技能（刺杀/烈火/开天/逐日）靠各自 CD 长短自然轮播，法师技能 CD 都一样（1000ms），
    // 所以法师额外用 _lastAutoCastSkillId 排除刚放过的那个，达到同样的轮播效果。
    private static int _lastManualAutoSkillId;
    private static int _lastAutoCastSkillId;

    internal static void RememberManualAutoSkill(Spell spell)
    {
        int id = (int)spell;
        if (id >= 1000000 && id < 1000256) id -= 1000000;
        if (Array.IndexOf(FreeAutoSkills, id) >= 0)
        {
            _lastManualAutoSkillId = id;
        }
    }

    private static bool IsAutoFightSkill(ClientMagic magic)
    {
        if (magic == null) return false;

        // 战士随攻击技能（刺杀/半月/烈火/开天/逐日/十步）学会即用，不受 isAuto 与快捷键限制。
        if (GameScene.IsNextAttackSpell(magic.Spell)) return true;

        // 火墙在 5config.skill 里没有 isAuto 字段，按 isAuto+白名单的规则永远选不到它；
        // 本服法师自动战斗要"先铺火墙"，所以单独放行。
        if (magic.OriginSkillId == WizardFireWallSkillId) return true;

        // 独立施法的技能仍按原始 isAuto + freeAutoSkills 白名单筛选，
        // 避免自动战斗乱放召唤/加防/施毒这类非输出技能。
        return magic.IsAuto && Array.IndexOf(FreeAutoSkills, magic.OriginSkillId) >= 0;
    }

    /// <summary>
    /// 原始 JS useGroupSkill：目标 1 格内是否还有别的怪。半月弯刀只在被围住时才放，
    /// 单挑时原始 JS 用刺杀剑术（隔位两格），否则自动战斗会一直只放半月。
    /// </summary>
    private static bool HasOtherMonsterNearTarget(MapObject target)
    {
        if (target == null) return false;

        foreach (MapObject ob in Objects.Values)
        {
            if (ob == target || ob.Dead || !(ob is MonsterObject)) continue;
            if (Functions.InRange(ob.CurrentLocation, target.CurrentLocation, 1)) return true;
        }

        return false;
    }

    /// <summary>
    /// 自动战斗施法节流是否允许尝试独立施法（global::Web_Mir2.Shared.Protocol.cs_UseSkill）。300ms 节流/SpellTime/公共CD 只作用于独立施法，
    /// 不挡随攻击技能与被动兜底，避免节流期内退化成纯普攻。
    /// </summary>
    private bool AutoCastAllowed()
    {
        return CMain.Time >= _autoCastNextTry
               && CMain.Time >= GameScene.SpellTime
               && !GameScene.InCommonCD;
    }

    // ===== 自动战斗期间的手动施法保护 =====
    // 手动施法和自动战斗共用同一套节奏闸门（SpellTime / 公共CD / AttackTime）：玩家在节奏里按下技能时，
    // UseMagic 会静默 ClearMagic 把这一发丢掉，随后自动战斗按自己的规则再出手（比如雷电术），
    // 表现就是"我明明按的冰咆哮，命中的却是雷电术"。这里把被节奏挡下的手动技能暂存 1.2 秒，
    // 节奏一开先用玩家选的技能出手，再让自动战斗接管。
    private static ClientMagic _manualCastRetryMagic;
    private static long _manualCastRetryUntil;
    private static bool _autoCastInProgress;

    /// <summary>手动施法被"节奏闸门"挡下时记下来（只有自动战斗开着、且不是自动战斗自己发起的施法才记）。</summary>
    private void QueueManualCastRetry(ClientMagic magic, UserObject actor)
    {
        if (magic == null || actor != User || !AutoFight || _autoCastInProgress)
        {
            return;
        }

        _manualCastRetryMagic = magic;
        _manualCastRetryUntil = CMain.Time + 1200;
    }

    /// <summary>节奏一开就把玩家手动选的那一发放出去；返回 true 表示这一帧已由手动技能接管。</summary>
    private bool TryManualCastRetry()
    {
        if (_manualCastRetryMagic == null)
        {
            return false;
        }

        if (CMain.Time > _manualCastRetryUntil)
        {
            _manualCastRetryMagic = null;
            return false;
        }

        // 与 UseMagic 的三道闸门保持一致：节奏没好就继续等，不要提前发。
        if (CMain.Time < GameScene.SpellTime || GameScene.InCommonCD || CMain.Time <= GameScene.AttackTime)
        {
            return false;
        }

        ClientMagic magic = _manualCastRetryMagic;
        _manualCastRetryMagic = null;
        User.NextMagic = magic;
        UseMagic(magic, User);
        return true;
    }

    /// <summary>
    /// 从候选里按技能排序选一个：排序越靠后优先级越高。
    /// 原始传奇不是按概率选技能，而是按技能排序；服务端下发的 OriginIndex 对应 5config.skill.index。
    /// 同排序值时保留下发顺序中靠后的那个（后项覆盖前项）。
    /// </summary>
    private ClientMagic PickBySkillOrder(List<ClientMagic> candidates)
    {
        if (candidates == null || candidates.Count == 0) return null;

        ClientMagic picked = candidates[0];
        for (int i = 1; i < candidates.Count; i++)
        {
            if (GetSkillSortOrder(candidates[i]) >= GetSkillSortOrder(picked))
            {
                picked = candidates[i];
            }
        }
        return picked;
    }

    /// <summary>技能排序值：取 5config.skill.index；无排序号（<=0）视为最低优先级。</summary>
    private static int GetSkillSortOrder(ClientMagic magic)
    {
        return magic.OriginIndex > 0 ? magic.OriginIndex : 0;
    }

    /// <summary>
    /// 纯"挑选"：返回这一刀该用什么技能，不产生任何副作用（不挂预备技能、不发包）。
    /// 优先级逐层兜底：
    ///   1) 主动施放技能(独立施法)：已学+CD+MP+射程，受 AutoCastAllowed 节流约束，按 skill.index 取最高；
    ///   2) 随攻击施放的主动技能(IsNextAttackSpell)：按原始 JS getCareerSkill 的战士固定优先级挑；
    ///   3) 被动兜底：随普攻触发伤害的被动(攻杀 handlerType=14)由服务端掷骰授权，这里不选；
    ///   4) 都没有 → 返回 null，纯普攻。
    /// </summary>
    private ClientMagic PickAutoCastSkill(MapObject target, bool allowCast)
    {
        List<ClientMagic> castCandidates = new List<ClientMagic>();
        List<ClientMagic> nextAttackCandidates = new List<ClientMagic>();

        foreach (ClientMagic magic in User.Magics)
        {
            // 隐藏技能(isshow!=1)不进自动战斗；其余按"战士随攻击技能学会即用 / 其它技能按 isAuto+freeAutoSkills"。
            if (magic.IsHiddenOriginal || !IsAutoFightSkill(magic)) continue;

            // 统一口径：已学 + CD 转好 + MP 足够，所有技能都先过这一关。
            if (!GameScene.IsMagicReady(magic, User.MP)) continue;

            // 野蛮冲撞是位移技能，会打乱自动战斗的站位/引怪，只能手动按。
            if (magic.Spell == Spell.野蛮冲撞) continue;

            if (GameScene.IsPassiveMagic(magic))
            {
                // 纯被动不主动发包；攻杀由服务端掷骰授权 Slaying，ApplyAttackSpell 在挥刀时自动借用。
                continue;
            }

            if (GameScene.IsNextAttackSpell(magic.Spell))
            {
                // 随攻击施放的主动技能：服务端按 direction 走 PointMove(dir,1/2/4/5)，
                // 目标必须正好落在 8 向格线上；只用 InRange 会把 (2,1) 这种斜偏目标也算进去，必然劈空。
                int nextAttackRange = Math.Max(1, (int)magic.Range);
                if (!IsNextAttackLineTarget(User.CurrentLocation, target.CurrentLocation, nextAttackRange))
                {
                    continue;
                }

                // 原始 JS getCareerSkill：半月弯刀只在目标身边还有别的怪时才用（useGroupSkill），
                // 单挑时补刺杀剑术；否则自动战斗会一直只放半月，刺杀永远轮不到。
                if (magic.Spell == Spell.半月弯刀 && !HasOtherMonsterNearTarget(target))
                {
                    continue;
                }

                nextAttackCandidates.Add(magic);
                continue;
            }

            // 独立施法技能还要过：施法节流 + 增益类排除 + 射程。
            if (!allowCast) continue;
            if (magic.TargetType == 3) continue; // 增益/召唤类，自动战斗专注输出

            int castRange = Math.Max(1, (int)magic.Range);
            if ((magic.Range > 0 || magic.NeedTarget) &&
                !Functions.InRange(User.CurrentLocation, target.CurrentLocation, castRange))
            {
                continue;
            }

            castCandidates.Add(magic);
        }

        // 法师按原始传奇法师 AI 的固定规则出手：火墙 →（群怪）冰咆哮 /（单体）雷电术。
        // 不走下面的"排除刚放过的技能"轮播，否则会出现放完冰咆哮下一发被换成雷电术，
        // 看起来就像"我施的是冰咆哮，命中的却是雷电术"。
        if (User.Class == MirClass.Wizard)
        {
            ClientMagic wizardPick = PickWizardCastSkill(castCandidates, target);
            if (wizardPick != null) return wizardPick;
        }

        // 和战士一致：按 CD/MP/射程就绪情况在候选间轮换，不永久锁定某一个技能。
        // 战士靠技能 CD 长短自然轮播（烈火12s/开天18s CD 中就降到刺杀/半月）；
        // 法师技能 CD 全 1000ms 会同时就绪，所以排除刚放过的那个，迫使它在多个就绪技能间轮流。
        // 手动用过的技能（JS freeAutoSkllID）只作为首次偏好：_lastAutoCastSkillId==0 时先放它一次，
        // 之后每发换下一个，避免"只播流星火雨/只播雷电术"。
        if (_lastAutoCastSkillId <= 0 && _lastManualAutoSkillId > 0)
        {
            ClientMagic preferred = castCandidates.FirstOrDefault(m => m.OriginSkillId == _lastManualAutoSkillId);
            if (preferred != null) return preferred;
        }

        // 排除刚放过的技能后再按 index 选，让流星火雨放完后轮到雷电术/冰咆哮等。
        List<ClientMagic> rotated = castCandidates;
        if (castCandidates.Count > 1 && _lastAutoCastSkillId > 0)
        {
            List<ClientMagic> others = castCandidates.Where(m => m.OriginSkillId != _lastAutoCastSkillId).ToList();
            if (others.Count > 0) rotated = others;
        }

        ClientMagic picked = PickBySkillOrder(rotated);
        if (picked != null) return picked;

        // 战士随攻击技能按原始 JS getCareerSkill 的固定优先级挑，不能按 skill.index：
        // 那样逐日(8)/开天(7) 永远压过烈火(6)，而原版是烈火优先、各自 CD 转好就放。
        for (int i = 0; i < WarriorNextAttackPriority.Length; i++)
        {
            int id = WarriorNextAttackPriority[i];
            for (int j = 0; j < nextAttackCandidates.Count; j++)
            {
                if (nextAttackCandidates[j].OriginSkillId == id)
                {
                    return nextAttackCandidates[j];
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 法师独立施法优先级：目标附近还没有火墙时先铺火墙；否则群怪用冰咆哮、单体用雷电术。
    /// 所有候选项都已在 castCandidates 里过了"已学 + CD + MP + 射程"，没就绪的自然被跳过。
    /// </summary>
    private ClientMagic PickWizardCastSkill(List<ClientMagic> candidates, MapObject target)
    {
        if (candidates == null || candidates.Count == 0 || target == null)
        {
            return null;
        }

        ClientMagic fireWall = FindCastSkill(candidates, WizardFireWallSkillId);
        if (fireWall != null && CMain.Time >= _wizardFireWallNextAllowed && !HasFireWallNear(target.CurrentLocation))
        {
            _wizardFireWallNextAllowed = CMain.Time + 5000;
            return fireWall;
        }

        int[] priority = HasOtherMonsterNearTarget(target) ? WizardGroupSkillPriority : WizardSingleSkillPriority;
        for (int i = 0; i < priority.Length; i++)
        {
            ClientMagic magic = FindCastSkill(candidates, priority[i]);
            if (magic != null)
            {
                return magic;
            }
        }

        return null;
    }

    private static ClientMagic FindCastSkill(List<ClientMagic> candidates, int originSkillId)
    {
        for (int i = 0; i < candidates.Count; i++)
        {
            if (candidates[i].OriginSkillId == originSkillId)
            {
                return candidates[i];
            }
        }

        return null;
    }

    /// <summary>
    /// 目标附近是否已经有火墙：服务端一次铺"中心格 + 四邻格"、持续几十秒，
    /// 已有火墙就不再重复铺，否则自动战斗每秒丢一发火墙把蓝烧光。
    /// </summary>
    private bool HasFireWallNear(Point center)
    {
        foreach (MapObject ob in Objects.Values)
        {
            if (!(ob is SpellObject spell) || spell.Spell != Spell.火墙)
            {
                continue;
            }

            if (Functions.InRange(spell.CurrentLocation, center, 1))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 单独设置"预备技能"：把挑中的技能挂成下一击技能（原始 arpgNextSkill），供挥刀那一刀携带。
    /// 与挑选逻辑分离，挑选方法只决策、不产生副作用。
    /// </summary>
    private void SetAutoLastSpell(ClientMagic magic)
    {
        User.PendingNextAttackSpell = magic == null ? Spell.无 : magic.Spell;
    }

    /// <summary>
    /// 自动战斗入口：挑选技能 → 独立施法则发 global::Web_Mir2.Shared.Protocol.cs_UseSkill 返回 true；否则设置预备技能供 global::Web_Mir2.Shared.Protocol.cs_UseSkill 携带返回 false；
    /// 没挑到技能则清空预备 → 纯普攻。
    /// </summary>
    private bool TryAutoCastSpell(MapObject target)
    {
        if (target == null || target.Dead)
        {
            SetAutoLastSpell(null);
            return false;
        }

        bool allowCast = AutoCastAllowed();
        ClientMagic picked = PickAutoCastSkill(target, allowCast);
        if (picked == null)
        {
            SetAutoLastSpell(null);
            return false;
        }

        // 独立施法技能：走 global::Web_Mir2.Shared.Protocol.cs_UseSkill，无需预备（NextMagic 即施法意图）。
        if (!GameScene.IsPassiveMagic(picked) && !GameScene.IsNextAttackSpell(picked.Spell))
        {
            _autoCastNextTry = CMain.Time + 300; // 施法节流：失败也至少隔 300ms 再试
            // 记录本次自动释放的技能，下次 PickAutoCastSkill 会排除它，实现多技能轮播。
            _lastAutoCastSkillId = picked.OriginSkillId;
            User.NextMagic = picked;
            User.NextMagicLocation = target.CurrentLocation;
            User.NextMagicDirection = Functions.DirectionFromPoint(User.CurrentLocation, target.CurrentLocation);
            // 标记"这一发是自动战斗自己发起的"，UseMagic 的节奏闸门不要把它当手动施法缓存重试。
            _autoCastInProgress = true;
            UseMagic(picked, User);
            _autoCastInProgress = false;
            return true;
        }

        // 随攻击技能 / 被动兜底：设置预备后必须立刻排挥刀动作。
        // 之前这里只 SetAutoLastSpell 并返回 false，ProcessAutoFight 会继续按 1 格普攻距离判断，
        // 目标在 2~4 格时直接去追击，等贴上才挥刀，看起来就是"先僵住 1 秒再劈砍"。
        SetAutoLastSpell(picked);
        MirDirection face = Functions.DirectionFromPoint(User.CurrentLocation, target.CurrentLocation);
        User.QueuedAction = new QueuedAction { Action = MirAction.Attack1, Direction = face, Location = User.CurrentLocation };
        return true;
    }
}
