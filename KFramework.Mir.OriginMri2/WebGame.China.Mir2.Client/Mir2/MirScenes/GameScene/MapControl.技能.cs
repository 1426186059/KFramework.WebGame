using Client;
using Client.MirNetwork;
using Client.MirObjects;
using Client.MirScenes;
using WebGame.Mir2.MonoGame.Client;
public sealed partial class MapControl
{
    /// <summary>攻击类技能必须点击选中目标：NeedTarget（服务端按原始 releaseType==1 计算）或旧引擎单体攻击技能。</summary>
    private static bool RequiresSelectedTarget(ClientMagic magic)
    {
        if (magic == null) return false;
        // NeedTarget 由本地 5config.skill.releaseType==1 计算；不能用 TargetType（召唤与火符都是1）。
        if (magic.NeedTarget) return true;

        switch (magic.Spell)
        {
            case Spell.火球术: // 火球术
            case Spell.大火球: // 大火球
            case Spell.施毒术: // 施毒术
            case Spell.雷电术: // 雷电术
            case Spell.灭天火: // 灭天火
            case Spell.灵魂火符: // 灵魂火符
            case Spell.寒冰掌: // 寒冰掌
            case Spell.噬血术: // 噬血术
            default:
                return false;
        }
    }

    /// <summary>
    /// 随攻击技能的有效距离取原始配置 releaseDis（ClientMagic.Range），没有配置时按 1 格。
    /// 逐日/开天是 4 格，刺杀是 2 格，不能再用"走到怪跟前 1 格"的硬编码。
    /// </summary>
    private static int GetNextAttackRange(Spell spell, UserObject actor)
    {
        if (spell == Spell.无 || actor == null)
        {
            return 1;
        }

        ClientMagic magic = actor.GetMagic(spell);
        if (magic == null || magic.Range <= 0)
        {
            return 1;
        }

        return magic.Range;
    }

    /// <summary>挂着"下一击技能"时，决定本次挥刀允许的最大距离。</summary>
    private int GetPreparedNextAttackRange()
    {
        if (User.PendingNextAttackSpell == Spell.无 || User.PendingNextAttackSpell == Spell.野蛮冲撞)
        {
            return 1;
        }

        // 只在技能真正可用（已学/CD 转好/蓝够）时才按它的 releaseDis 放宽挥刀距离；
        // 挂着的技能若还在 CD，这一刀会退化成普攻，必须按近战 1 格判定，否则会隔空挥空。
        ClientMagic pending = User.GetMagic(User.PendingNextAttackSpell);
        if (pending == null || !GameScene.IsMagicReady(pending, User.MP))
        {
            return 1;
        }

        return GetNextAttackRange(User.PendingNextAttackSpell, User);
    }

    /// <summary>动作是否是已经按键确认的野蛮冲撞施法段。</summary>
    internal static bool IsDashCollisionAction(QueuedAction action)
    {
        return action != null
               && action.Action == MirAction.Spell
               && action.Params != null
               && action.Params.Count > 0
               && action.Params[0] is Spell spell
               && spell == Spell.野蛮冲撞;
    }

    /// <summary>野蛮冲撞是否已入队/正在入队：此时跑动输入不能再覆盖它。</summary>
    private static bool IsDashCollisionPending()
    {
        if (User == null) return false;
        return IsDashCollisionAction(User.QueuedAction) || IsDashCollisionAction(User.NextAction);
    }

    /// <summary>
    /// 随攻击直线技能必须落在角色当前朝向的 8 向格线上。
    /// Functions.InRange 是切比雪夫距离，(2,1) 也算 2 格，但服务端只做 PointMove(dir,1/2)，必然劈空。
    /// </summary>
    internal static bool IsNextAttackLineTarget(Point from, Point to, int range)
    {
        if (range <= 0) return false;

        MirDirection dir = Functions.DirectionFromPoint(from, to);
        for (int step = 1; step <= range; step++)
        {
            if (Functions.PointMove(from, dir, step) == to)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>自动战斗已排好随攻击技能的这一刀：不能被下一帧追击/移动指令覆盖。</summary>
    private static bool IsNextAttackPending()
    {
        if (User == null || User.QueuedAction == null) return false;
        if (User.QueuedAction.Action != MirAction.Attack1) return false;
        return User.PendingNextAttackSpell != Spell.无;
    }

    public void UseMagic(ClientMagic magic, UserObject actor)
    {
        if (actor.Poison.HasFlag(PoisonType.Stun))
        {
            actor.ClearMagic();
            return;
        }

        // 冲撞这一击必须是纯冲撞：自动战斗刚挑好的攻杀/刺杀预备技能若还挂着，
        // 会被 ApplyAttackSpell 借到同一次攻击上，表现成"按了野蛮却打出刺杀/攻杀"。
        if (magic.Spell == Spell.野蛮冲撞)
        {
            actor.PendingNextAttackSpell = Spell.无;
        }

        // 野蛮冲撞是位移技能：绕过全局 SpellTime/公共CD，否则跑动中按下去只会被本地静默吞掉。
        // 技能自身冷却仍由下面的 CastTime+Delay 和服务端 CD 控制。
        if (magic.Spell != Spell.野蛮冲撞 && CMain.Time < GameScene.SpellTime)
        {
            actor.ClearMagic();
            return;
        }

        // 原始传奇公共CD：刚放过技能（commonCd=1）时，850ms 内所有技能都放不出来。
        if (magic.Spell != Spell.野蛮冲撞 && GameScene.InCommonCD)
        {
            actor.ClearMagic();
            return;
        }

        // 原始传奇 useSkill 的 _attackCd 闸门：攻击和施法共用同一个攻击间隔（attIntval，最低 1 秒）。
        // 上一刀平A还在节奏里时不能立刻接技能，保证"每秒一个动作"的基本节奏。
        if (magic.Spell != Spell.野蛮冲撞 && CMain.Time <= GameScene.AttackTime)
        {
            actor.ClearMagic();
            return;
        }

        if ((CMain.Time <= magic.CastTime + magic.Delay))
        {
            if (CMain.Time >= OutputDelay)
            {
                OutputDelay = CMain.Time + 1000;
                GameScene.Scene.OutputMessage(LanguageMgr.Get("CannotCastSpellSeconds", magic.Name,
                    ((magic.CastTime + magic.Delay) - CMain.Time - 1) / 1000 + 1));
            }

            actor.ClearMagic();
            return;
        }

        int cost = magic.BaseCost;

        if (magic.Spell == Spell.瞬间移动 || magic.Spell == Spell.无 || magic.Spell == Spell.无)
        {
            if (actor.Stats[Stat.TeleportManaPenaltyPercent] > 0)
            {
                cost += (cost * actor.Stats[Stat.TeleportManaPenaltyPercent]) / 100;
            }
        }

        if (actor.Stats[Stat.ManaPenaltyPercent] > 0)
        {
            cost += (cost * actor.Stats[Stat.ManaPenaltyPercent]) / 100;
        }

        if (cost > actor.MP)
        {
            if (CMain.Time >= OutputDelay)
            {
                OutputDelay = CMain.Time + 1000;
                GameScene.Scene.OutputMessage(LanguageMgr.Get("LowMana"));
            }
            actor.ClearMagic();
            return;
        }

        //bool isTargetSpell = true;

        MapObject target = null;

        //Targeting
        switch (magic.Spell)
        {
            case Spell.火球术: // 火球术
            case Spell.大火球: // 大火球
            case Spell.施毒术: // 施毒术
            case Spell.雷电术: // 雷电术
            case Spell.灭天火: // 灭天火
            case Spell.灵魂火符: // 灵魂火符
            case Spell.寒冰掌: // 寒冰掌
            case Spell.噬血术: // 噬血术
            case Spell.心灵启示: // 心灵启示
            case Spell.治愈术: // 治愈术
            case Spell.爆裂火焰: // 爆裂火焰
            case Spell.集体隐身术: // 集体隐身术
            case Spell.火墙: // 火墙
            case Spell.困魔咒_13111: // 困魔咒
            case Spell.流星火雨: // 流星火雨
                if (MapObject.CanAttackTargetObject != null && !MapObject.CanAttackTargetObject.Dead &&
                    MapObject.CanAttackTargetObject.Race != ObjectType.Item && MapObject.CanAttackTargetObject.Race != ObjectType.Merchant)
                    target = MapObject.CanAttackTargetObject;
                break;
            case Spell.玄冰刃: // 陷阱
                if (MapObject.CanAttackTargetObject != null && !MapObject.CanAttackTargetObject.Dead &&
                    MapObject.CanAttackTargetObject.Race != ObjectType.Item && MapObject.CanAttackTargetObject.Race != ObjectType.Merchant)
                    target = MapObject.CanAttackTargetObject;
                break;
            case Spell.十步一杀: // 十步一杀
                // 旧版用 Level<=1 表示"没学会"，但 0 级已学会（MaxLevel>0）正在攒熟练度也要能突进。
                // 改用 IsLearned()：只有真正未解锁（MaxLevel=0）才取消施法。
                if (!magic.IsLearned() && actor.IsDashAttack() == false)
                {
                    actor.ClearMagic();
                    return;
                }
                break;
            case Spell.野蛮冲撞: // 野蛮冲撞
                // 点地面后 CanAttackTargetObject 仍保留给手动施法，但 bAutoAttackSelectTarget=false
                // 表示玩家已经取消选中；此时冲撞方向只认按键瞬间的鼠标方向，不能撞向残留目标。
                if (MapObject.bAutoAttackSelectTarget && MapObject.CanAttackTargetObject != null && !MapObject.CanAttackTargetObject.Dead &&
                    MapObject.CanAttackTargetObject.Race != ObjectType.Item && MapObject.CanAttackTargetObject.Race != ObjectType.Merchant)
                {
                    target = MapObject.CanAttackTargetObject;
                }
                break;
            default:
                // 原始传奇技能（灵魂火符等）：统一取"可攻击对象"。
                if ((int)magic.Spell > 218 && MapObject.CanAttackTargetObject != null && !MapObject.CanAttackTargetObject.Dead &&
                    MapObject.CanAttackTargetObject.Race != ObjectType.Item && MapObject.CanAttackTargetObject.Race != ObjectType.Merchant)
                    target = MapObject.CanAttackTargetObject;
                break;
        }

        // 攻击类技能必须先点击选中目标：未选中则提示并取消，不发包、不记 CD。
        if (RequiresSelectedTarget(magic) && target == null)
        {
            GameScene.Scene.OutputMessage("请先选中目标");
            actor.ClearMagic();
            return;
        }

        MirDirection dir = (target == null || target == User) ? actor.NextMagicDirection : Functions.DirectionFromPoint(actor.CurrentLocation, target.CurrentLocation);

        Point location = target != null ? target.CurrentLocation : actor.NextMagicLocation;

        uint targetID = target != null ? target.ObjectID : 0;

        // 自身增益/召唤类（魔法盾/魔法盾类 targetType=3）的 target 必须锁定施法者自己，
        // 否则 UseMagic 默认分支会把“当前选中的怪”或鼠标位置当成目标点，
        // 命中特效就跑到鼠标区域也播一遍。
        if (magic.TargetType == 3)
        {
            target = null;
            targetID = 0;
            location = actor.CurrentLocation;
        }

        if (magic.Spell == Spell.十步一杀)
            dir = actor.Direction;

        if ((magic.Range != 0) && (!Functions.InRange(actor.CurrentLocation, location, magic.Range)))
        {
            if (CMain.Time >= OutputDelay)
            {
                OutputDelay = CMain.Time + 1000;
                GameScene.Scene.OutputMessage(LanguageMgr.Get("TargetTooFar"));
            }
            actor.ClearMagic();
            return;
        }

        GameScene.LogTime = CMain.Time + Globals.LogDelay;

        // 野蛮冲撞的服务端分支在通用尾部之前 return，以前客户端 CastTime 不更新，
        // 按住技能键时每 100ms 就会再发一次。这里先本地锁 CD，随后服务端 global::Web_Mir2.Shared.Protocol.sc_MagicCast 再校准。
        if (magic.Spell == Spell.野蛮冲撞)
        {
            magic.CastTime = CMain.Time;
        }

        if (actor == User)
        {
            User.QueuedAction = new QueuedAction { Action = MirAction.Spell, Direction = dir, Location = User.CurrentLocation, Params = new List<object>() };
            User.QueuedAction.Params.Add(magic.Spell);
            User.QueuedAction.Params.Add(targetID);
            User.QueuedAction.Params.Add(location);
            User.QueuedAction.Params.Add(magic.Level);
        }
        else
        {
            Network.Enqueue(new global::Web_Mir2.Shared.Protocol.cs_UseSkill { ObjectID = actor.ObjectID, Spell = (int)(magic.Spell), Direction = (int)(dir), TargetID = targetID, Location = ProtoConv.PPoint(location), SpellTargetLock = CMain.SpellTargetLock });
        }

        // 施法已入队/已发包，立即消费掉 NextMagic；否则 CheckInput 会在动作真正执行前
        // 每帧重复进入 UseMagic 覆盖 QueuedAction，手动技能表现为"按一次卡住/重复施法"。
        actor.ClearMagic();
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
            UseMagic(picked, User);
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
