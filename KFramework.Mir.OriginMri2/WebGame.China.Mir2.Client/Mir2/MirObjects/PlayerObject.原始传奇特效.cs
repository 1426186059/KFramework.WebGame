// ============================================================================
// 原始传奇（fugu_20201203）技能特效处理（客户端）
// 数据来自 5config.skillEffects：skills_condition[skill][level].effLevelID → skillEffects。
// 全部特效/音效客户端本地按配置时序播放，服务端施法包只带伤害数据。
// type 分派（严格对齐原始传奇 JS initEffects / playTargetEffects）：
//   type=0 起手特效：addEffect(effect, null, caster.x, caster.y, ..., caster.dir)，画在施法者，方向跟随施法者朝向；
//   type=1 命中特效：addEffect(effect, target, targetX, targetY-e, ..., void 0)，画在目标，方向固定用 effect.dir；
//   type=2 飞行子弹：addSkillBullet(...)，飞抵终点后由 flyComplete 触发 type=1 命中特效。
// pos 字段不是"挂施法者还是挂目标"，它只是 addEffect 的 layer（1→5，否则→3）。
// efftype=0 走这里的 skillEffects；efftype=1 走 bufferEffects（buff 持续特效，由 global::Web_Mir2.Shared.Protocol.sc_ObjectEffect 驱动）。
// ============================================================================
using Client.MirSounds;
using WebGame.Mir2.MonoGame.Client;

namespace Client.MirObjects
{
    public partial class PlayerObject : MapObject
    {
        private static bool TryGetOriginSteps(Spell spell, int level, out List<SkillEffectTable> steps)
        {
            steps = null;
            // 原始传奇口径：skills_condition[skill][level].effLevelID → skillEffects[effLevelID]；
            // 等级 0 在 ExcelTableMgr 内部按 1 级取。
            return ExcelTableMgr.TryGetSkillEffects((int)spell, level, out steps) && steps != null && steps.Count > 0;
        }

        /// <summary>起手特效(type=0)：施法瞬间在施法者身上播放。
        /// 原始 JS initEffects 对 type=0 调 addEffect(effect, null, t.x, t.y, ..., t.dir)：
        /// 画在施法者坐标、方向传施法者朝向 t.dir（totaldir<=1 的特效内部回退 effect.dir）。
        /// pos 对它只是 layer（1→5，否则→3），不是"挂谁"。在施法动作起始帧调用。</summary>
        private bool PlayOriginCastEffects(Spell spell, int level)
        {
            if (!TryGetOriginSteps(spell, level, out var steps))
            {
                return false;
            }

            // 诊断：同一刀若被重复调用，日志会出现多行同 spell 且时间极近；用于定位"技能特效播两次"。
            {
                var desc = new System.Text.StringBuilder();
                for (int i = 0; i < steps.Count; i++)
                {
                    desc.Append(steps[i].type).Append(':').Append(steps[i].effect).Append(' ');
                }
                PrintTool.Log($"[刀光诊断] spell={(int)spell} lv={level} steps=[{desc}] act={CurrentAction} frame={FrameIndex} t={CMain.Time}");
            }

            // JS: SkillBase.release() 里 initEffects() 在技能状态进入时立即执行，delaytime 从这一刻起算。
            _originCastSpell = spell;
            _originCastTime = CMain.Time;

            bool any = false;
            // 原始 JS initEffects：type0 addEffect(..., t.dir) 传施法者朝向；
            // totaldir<=1 的特效由 OriginEffect 内部回退到 effect.dir。所有职业一律传 Direction。
            bool followDir = Class == MirClass.Warrior;
            int dir = (int)Direction;
            foreach (var s in steps)
            {
                if (s.type != 0 || s.effect <= 0)
                {
                    continue;
                }

                // 原始传奇 ActionSound 把特效/音效绑定到角色动画的 o.frame 帧触发。
                // 刀光配置 frame=1，即挥刀动画播到第 1 帧才出现；之前只读 delaytime(=0)，
                // 导致刀光/音效在动作起始瞬间就播放，比挥刀动画快了一整帧。
                int frameInterval = Frame != null && Frame.Interval > 0 ? Frame.Interval : 100;
                long frameDelay = (long)Math.Max(0, s.frame) * frameInterval;
                long start = CMain.Time + Math.Max(0, s.delaytime) + frameDelay;
                // 原始传奇 JS：addEffect(effect, null, t.x, t.y, ..., u.x, u.y) —— 起手特效画在施法者坐标，
                // 只加 skillEffects 自身的 x/y 像素偏移（配置里通常是 0），不做额外抬升（yOffset=0）。
                int xOffset = s.x, yOffset = -s.y;  // OriginEffect 的 yOffset 语义是“向上”，配置 y 是“向下”
                Effects.Add(new OriginEffect(s.effect, this, starttime: start,
                                             xOffset: xOffset, yOffset: yOffset,
                                             direction: dir, front: followDir ? s.front : 0,
                                             pos: s.pos));
                if (s.sound > 0)
                {
                    // 原始传奇 JS initEffects 对 type=0 起手音有性别分流：
                    //   t.fighterObject && 2==sex(女) && 6==sound → sound=7
                    // 对应数据：攻杀剑术(11021) effLevelID 1102101 的 sound=6，女角色改播 7（audio/7.mp3）。
                    // 其余 type=1/2 音效 JS 不做性别分支，这里保持原样。
                    // SoundManager.PlayOriginSound 第二参数是 loop 不是 delay，不能传 frameDelay
                    // （非0会被当成循环播放）。音效提前 frameDelay 毫秒不明显，保持即时播放。
                    int sound = s.sound;
                    if (Gender == MirGender.Female && sound == 6)
                    {
                        sound = 7;
                    }
                    SoundManager.PlayOriginSound(sound);
                }

                any = true;
            }
            return any || steps.Any(x => x.type == 1 || x.type == 2);
        }

        /// <summary>
        /// 命中/飞行特效(type=1/2)：在施法释放帧(Cast)调用，全部客户端本地播放——与原始传奇 JS 一致：
        /// 所有技能都由本地 skillEffects 时序驱动特效，服务端施法包只带伤害数据。
        /// type=2：JS addSkillBullet 建飞行物，飞抵终点后 flyComplete 触发 type=1 命中；这里用 OriginMissile 实现。
        /// type=1：JS playTargetEffects 用 addEffect(effect, target, targetX, targetY-e, ..., void 0)——
        ///         画在目标坐标、方向固定用 effect.dir（不跟随施法者）；pos 只决定 layer。
        /// 灵魂火符符纸/火焰时序调校过，这里显式跳过，由施法动作释放帧单独处理。
        /// </summary>
        private bool PlayOriginHitEffects(Spell spell, int level, MapObject target, Point targetPoint)
        {
            if (!TryGetOriginSteps(spell, level, out var steps))
            {
                return false;
            }

            // 灵魂火符符纸/火焰时序调校过，由施法动作释放帧单独处理，不在此重复。
            if (spell == Spell.灵魂火符)
            {
                return false;
            }

            var fly = steps.FirstOrDefault(s => s.type == 2 && s.effect > 0);
            var hits = steps.Where(s => s.type == 1 && s.effect > 0).ToList();

            if (fly == null)
            {
                // 原始传奇 JS：无子弹技能 playTargetEffects(0) → addEffect(..., targetX, targetY-0, ..., a.delaytime)。
                // 命中特效画在目标坐标 + 配置 x/y 偏移，不额外抬升（雷电术落雷在目标脚底）。
                // delaytime 从 PlayOriginCastEffects 记录的施法起始时刻起算；这里已经晚于它就直接播放，
                // 不再从动画结束帧重新加 400ms（之前因此施放到命中多等了一截）。
                long baseTime = _originCastSpell == spell && _originCastTime > 0 ? _originCastTime : CMain.Time;
                bool any = false;
                bool followDir = Class == MirClass.Warrior;
                int dir = followDir ? (int)Direction : -1;
                foreach (var s in hits)
                {
                    long start = Math.Max(CMain.Time, baseTime + Math.Max(0, s.delaytime));
                    // 原始 JS playTargetEffects：所有 type=1 都用 addEffect(effect, target, targetX, targetY-e)，
                    // pos 只是 addEffect 的 layer 参数（1→5，否则→3），不是“挂自己还是挂目标”。
                    // 之前按 pos==0 挂施法者是错的，狂雷紫电/范围技能命中特效因此看不到。
                    MapObject owner = target ?? this;
                    int hitX = s.x, hitY = -s.y;
                    if (target == null && (targetPoint.X > 0 || targetPoint.Y > 0))
                    {
                        Point delta = targetPoint - CurrentLocation;
                        hitX += delta.X * MapControl.CellWidth;
                        hitY -= delta.Y * MapControl.CellHeight;
                    }

                    owner.Effects.Add(new OriginEffect(s.effect, owner, starttime: start,
                                                       xOffset: hitX, yOffset: hitY,
                                                       direction: dir, front: followDir ? s.front : 0,
                                                       pos: s.pos));
                    if (s.sound > 0)
                    {
                        SoundManager.PlayOriginSound(s.sound);
                    }

                    any = true;
                }

                // buff 持续特效（efftype=1）：原始 JS 命中包 bufferList → addBuff →
                // cm.bufferEffects[buff.buffeffect] → addEntityEffect(目标实体, ..., -1 循环)。
                // 链路：skill.params → buff.buffeffect → bufferEffects → effect。全 5config 仅狂雷紫电
                // 走此链，这里按配置通用反查，不硬编码技能号/特效号。落雷画在目标（或落点）身上，
                // 与 type1 命中闪光同一位置；方向用 effect 配置固定值，pos 只决定 layer。
                if (ExcelTableMgr.TryGetSkillBufferEffects((int)spell, out var bufferSteps, out int buffTotalTime) && buffTotalTime > 0)
                {
                    long now = CMain.Time;
                    foreach (var b in bufferSteps)
                    {
                        if (b.effect <= 0)
                        {
                            continue;
                        }

                        long start = now + Math.Max(0, b.delaytime);
                        long until = now + buffTotalTime;
                        if (until <= start)
                        {
                            until = start + 1;
                        }

                        MapObject owner = target ?? this;
                        int bx = b.x, by = -b.y;
                        if (target == null && (targetPoint.X > 0 || targetPoint.Y > 0))
                        {
                            Point delta = targetPoint - CurrentLocation;
                            bx += delta.X * MapControl.CellWidth;
                            by -= delta.Y * MapControl.CellHeight;
                        }

                        OriginEffect be = new OriginEffect(b.effect, owner, starttime: start,
                                                           xOffset: bx, yOffset: by,
                                                           direction: -1, pos: b.pos)
                        {
                            Repeat = true,
                            RepeatUntil = until
                        };
                        owner.Effects.Add(be);
                        if (b.sound > 0)
                        {
                            SoundManager.PlayOriginSound(b.sound);
                        }

                        any = true;
                    }
                }
                return any || steps.Any(x => x.type == 0);
            }

            // 严格照灵魂火符(SoulFireBall)已验证正常的模式：
            //   · 子弹仅用自己 model 的 stand，不做覆盖（火球子弹 485 / 命中 537 本来不同，灵魂火符 485/530 也不同却正常）
            //   · 终点用目标 CurrentLocation（格子坐标），由 OriginMissile 内部按起点抬 60、终点脚底处理
            //   · 命中特效 new OriginEffect(effect, owner)，yOffset=0（灵魂火符就是这样），不额外抬 60
            if (fly.sound > 0)
            {
                SoundManager.PlayOriginSound(fly.sound);
            }

            Point dest = target != null ? target.CurrentLocation : targetPoint;
            OriginMissile missile = new OriginMissile(fly.effect, this, target, dest,
                                                      flightDuration: Math.Max(1, fly.delaytime));
            bool followDirHit = Class == MirClass.Warrior;
            int hitDir = followDirHit ? (int)Direction : -1;
            foreach (var s in hits)
            {
                int hitEffect = s.effect, hitSound = s.sound;
                int hitFront = followDirHit ? s.front : 0;
                int hitPos = s.pos;
                MapObject hitOwner = target ?? this;
                missile.Complete += (o, e) =>
                {
                    if (hitOwner.CurrentAction == MirAction.Dead)
                    {
                        return;
                    }

                    hitOwner.Effects.Add(new OriginEffect(hitEffect, hitOwner,
                                                          direction: hitDir, front: hitFront, pos: hitPos));
                    if (hitSound > 0)
                    {
                        // 经典 SoundManager.PlaySound(int) 已停用（空实现），这里必须走 CDN 音效，
                        // 否则所有飞行技能(灵魂火符/雷电等)的命中音都是哑的。
                        SoundManager.PlayOriginSound(hitSound);
                    }
                };
            }
            Effects.Add(missile);
            return true;
        }
    }
}



