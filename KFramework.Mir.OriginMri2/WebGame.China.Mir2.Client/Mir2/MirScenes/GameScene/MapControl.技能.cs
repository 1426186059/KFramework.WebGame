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
            QueueManualCastRetry(magic, actor);
            actor.ClearMagic();
            return;
        }

        // 原始传奇公共CD：刚放过技能（commonCd=1）时，850ms 内所有技能都放不出来。
        if (magic.Spell != Spell.野蛮冲撞 && GameScene.InCommonCD)
        {
            QueueManualCastRetry(magic, actor);
            actor.ClearMagic();
            return;
        }

        // 原始传奇 useSkill 的 _attackCd 闸门：攻击和施法共用同一个攻击间隔（attIntval，最低 1 秒）。
        // 上一刀平A还在节奏里时不能立刻接技能，保证"每秒一个动作"的基本节奏。
        if (magic.Spell != Spell.野蛮冲撞 && CMain.Time <= GameScene.AttackTime)
        {
            QueueManualCastRetry(magic, actor);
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
}