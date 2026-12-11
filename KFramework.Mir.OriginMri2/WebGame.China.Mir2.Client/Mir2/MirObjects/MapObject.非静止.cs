using Client.MirControls;
using Client.MirGraphics;
using Client.MirScenes;
using Client.MirSounds;
using WebGame.Mir2.MonoGame.Client;

namespace Client.MirObjects
{
    /// <summary>
    /// MapObject 的「非静止」部分（partial）：玩家 / 怪物 / NPC / 法术这些会动的对象才用到的成员。
    ///
    /// 内容分三块：
    ///   1) 动作队列与当前动作（ActionFeed / NextAction / CurrentAction）；
    ///   2) 动画帧状态与节拍（Frame / FrameIndex / FrameInterval / NextMotion / FrameLoop）,
    ///      以及统一动画口径（AnimOriginModel / AnimTotalDir / TryGetOriginAnim / ActionFrameCount / ApplyAtlasFrameInterval，
    ///      子类只 override AnimOriginModel 与 AnimTotalDir，禁止各自再拼 GetDir + intval + 帧数）；
    ///   3) 表现（特效 / Buff / 聊天 / 血条 / 毒标 / 伤害飘字）与投射物。
    ///
    /// 静止物体（地面掉落物 ItemObject、地图装饰 DecoObject）的共同计算见 MapObject.静止物体.cs。
    /// 两者是同一个 partial 类，成员互相可见，拆分只改文件归属、不改行为。
    /// </summary>
    public abstract partial class MapObject
    {
        public static Font ChatFont = FontConst.F10;

        public MirLabel ChatLabel;
        public long ChatTime;

        // 原始传奇 startarr/stoparr/endarr 的受击方向索引：0=默认，1=攻击者在右，2=攻击者在左。
        public int LastDamageSide;
        public PoisonType Poison;
        public long DeadTime;
        public byte AI;
        public bool InTrapRock;
        public int JumpDistance;
        public long BlindTime;
        public byte BlindCount;
        public int StruckWeapon;

        // 服务端 global::Web_Mir2.Shared.Protocol.sc_ObjectHealth 下发的精确血量（血条 "当前/总" 文本用）。
        public int HP, MaxHP;

        // 血条百分比从精确 HP/MaxHP 实时计算。UserObject 隐藏了基类 HP 字段，玩家要取派生类的 HP。
        public byte PercentHealth
        {
            get
            {
                int cur = this is UserObject user ? user.HP : HP;
                long max = this is UserObject maxUser && maxUser.Stats != null ? maxUser.Stats[Stat.HP] : MaxHP;
                return max > 0 ? (byte)Math.Max(0, Math.Min(100, cur * 100L / max)) : (byte)0;
            }
        }
        public long HealthTime;

        private byte percentMana;
        public virtual byte PercentMana
        {
            get { return percentMana; }
            set
            {
                if (percentMana == value) return;

                percentMana = value;
            }
        }

        /// <summary>
        /// 对象的动作队列（FIFO）：服务端下发的 Walk/Run/Attack/Hit/Dash 等动作先入队，
        /// 由各对象的 ProcessFrames 逐个取出播放，保证动画与位置同步。
        /// 与 MapControl.NextAction（全局动作冷却时间戳）是两个不同的东西，别混淆。
        /// </summary>
        public List<QueuedAction> ActionFeed = new List<QueuedAction>();

        /// <summary>
        /// 队首动作（ActionFeed[0]），即"当前正在等待播放的下一个动作"；队列为空时返回 null。
        /// SetAction 用它判断动作是否已经被占用，ProcessFrames 播放完成后从 ActionFeed 移除。
        /// </summary>
        public QueuedAction NextAction
        {
            get { return ActionFeed.Count > 0 ? ActionFeed[0] : null; }
        }

        public List<Effect> Effects = new List<Effect>();
        public List<BuffType> Buffs = new List<BuffType>();

        public long NextMotion, NextMotion2;
        public MirAction CurrentAction;
        public byte CurrentActionLevel;
        public bool SkipFrames;
        public FrameLoop FrameLoop = null;
        public int Light;

        // ===== 统一动画口径：帧状态（玩家 / 怪物 / NPC 共用，原先各自声明一份） =====
        // 帧数 / 帧间隔单点实现在 ActionFrameCount / ApplyAtlasFrameInterval，
        // 子类只需 override AnimOriginModel（origin 模型号）与 AnimTotalDir（modelInfo 缺省方向数），
        // 这样任何动画时长问题的修复都只改一处，不会再出现三个对象口径走散。
        public Frame Frame;
        public int FrameIndex, FrameInterval;
        public int EffectFrameIndex, EffectFrameInterval;

        public static List<MirLabel> DamageLabelList = new List<MirLabel>();
        public List<Damage> Damages = new List<Damage>();

        /// <summary>
        /// 参与 origin 动画口径的模型号（玩家身体 / 怪物 / NPC 的 CDN model）；0 表示非 origin，
        /// 动画帧数与间隔回落到 FrameSet 占位帧表（经典 .Lib 对象）。
        /// </summary>
        protected virtual int AnimOriginModel => 0;

        /// <summary>2config.modelInfo 查不到该动作时使用的方向数（NPC 为 1，玩家/怪物为 5）。</summary>
        protected virtual int AnimTotalDir => Mir2OriginObjectLibrary.DefaultTotalDir;

        /// <summary>按统一动画口径取当前动作的 帧数 / 逐帧毫秒 / 实际取图方向 / 是否水平翻转。</summary>
        protected bool TryGetOriginAnim(out int frameCount, out int interval, out int loadDir, out bool flip)
        {
            if (AnimOriginModel > 0)
            {
                return Mir2OriginObjectLibrary.TryGetAnimInfo(
                    AnimOriginModel, Mir2OriginObjectLibrary.MapAction(CurrentAction), (int)Direction,
                    out frameCount, out interval, out loadDir, out flip, AnimTotalDir);
            }

            frameCount = 0;
            interval = 0;
            loadDir = (int)Direction;
            flip = false;
            return false;
        }

        /// <summary>
        /// 当前动作实际要播的帧数（统一动画口径，与绘制同一套 totaldir 映射）：
        /// origin 图集未就绪或非 origin 对象时回落 Frame.Count（FrameSet 写死值/占位）。
        /// 例如 9170/9180/9992 等装备模型 action4 只有 4 帧，按 6 帧播会把图集播 1.5 遍，挥刀看起来偏快。
        /// </summary>
        protected virtual int ActionFrameCount()
        {
            if (TryGetOriginAnim(out int count, out _, out _, out _) && count > 0)
            {
                return count;
            }
            return Frame == null ? 0 : Frame.Count;
        }

        /// <summary>
        /// 按统一动画口径覆盖 FrameInterval / EffectFrameInterval：
        /// 逐帧毫秒只来自 2config.modelInfo[model][action].intval（原始传奇 JS AnimationLoader 同源），
        /// 查不到时保留 Frame 自带值。攻击/施法的全局速度倍率仍由调用方在其后叠加。
        /// </summary>
        protected virtual void ApplyAtlasFrameInterval()
        {
            if (Frame == null) return;

            FrameInterval = Frame.Interval;
            if (TryGetOriginAnim(out _, out int interval, out _, out _) && interval > 0)
            {
                FrameInterval = interval;
            }
            EffectFrameInterval = Frame.EffectInterval;
        }

        protected void LoopFrame(int start, int frameCount, int frameInterval, int duration)
        {
            if (FrameLoop == null)
            {
                FrameLoop = new FrameLoop
                {
                    Start = start,
                    End = start + frameCount - 1,
                    Loops = (duration / (frameInterval * frameCount)) - 1 //Remove 1 count as we've already done a loop before this is checked
                };
            }
        }

        public void AddBuffEffect(BuffType type)
        {
            for (int i = 0; i < Effects.Count; i++)
            {
                if (!(Effects[i] is BuffEffect)) continue;
                if (((BuffEffect)(Effects[i])).BuffType == type) return;
            }

            PlayerObject ob = null;

            if (Race == ObjectType.Player)
            {
                ob = (PlayerObject)this;
            }

            switch (type)
            {
                case BuffType.Fury:
                    Effects.Add(new BuffEffect(Libraries.Magic3, 190, 7, 1400, this, true, type) { Repeat = true });
                    break;
                case BuffType.ImmortalSkin:
                    Effects.Add(new BuffEffect(Libraries.Magic3, 570, 5, 1400, this, true, type) { Repeat = true });
                    break;
                case BuffType.SwiftFeet:
                    if (ob != null) ob.Sprint = true;
                    break;
                case BuffType.MoonLight:
                case BuffType.DarkBody:
                    if (ob != null) ob.Sneaking = true;
                    break;
                case BuffType.VampireShot:
                    Effects.Add(new BuffEffect(Libraries.Magic3, 2110, 6, 1400, this, true, type) { Repeat = false });
                    break;
                case BuffType.PoisonShot:
                    Effects.Add(new BuffEffect(Libraries.Magic3, 2310, 7, 1400, this, true, type) { Repeat = false });
                    break;
                case BuffType.EnergyShield:
                    BuffEffect effect;

                    Effects.Add(effect = new BuffEffect(Libraries.Magic2, 1880, 9, 900, this, true, type) { Repeat = false });
                    SoundManager.PlaySound(20000 + (ushort)Spell.无 * 10 + 0);

                    effect.Complete += (o, e) =>
                    {
                        Effects.Add(new BuffEffect(Libraries.Magic2, 1900, 2, 800, this, true, type) { Repeat = true });
                    };
                    break;
                case BuffType.MagicBooster:
                    Effects.Add(new BuffEffect(Libraries.Magic3, 90, 6, 1200, this, true, type) { Repeat = true });
                    break;
                case BuffType.PetEnhancer:
                    Effects.Add(new BuffEffect(Libraries.Magic3, 230, 6, 1200, this, true, type) { Repeat = true });
                    break;
                case BuffType.GameMaster:
                    Effects.Add(new BuffEffect(Libraries.CHumEffect[5], 0, 1, 1200, this, true, type) { Repeat = true });
                    break;
                case BuffType.GeneralMeowMeowShield:
                    Effects.Add(new BuffEffect(Libraries.Monsters[(ushort)Monster.GeneralMeowMeow], 529, 7, 700, this, true, type) { Repeat = true, Light = 1 });
                    MirSounds.SoundManager.PlaySound(8322);
                    break;
                case BuffType.PowerBeadBuff:
                    Effects.Add(new BuffEffect(Libraries.Monsters[(ushort)Monster.PowerUpBead], 64, 6, 600, this, true, type) { Blend = true, Repeat = true });
                    break;
                case BuffType.HornedArcherBuff:
                    Effects.Add(effect = new BuffEffect(Libraries.Monsters[(ushort)Monster.HornedArcher], 468, 6, 600, this, true, type) { Repeat = false });
                    effect.Complete += (o, e) =>
                    {
                        Effects.Add(new BuffEffect(Libraries.Monsters[(ushort)Monster.HornedArcher], 474, 3, 1000, this, true, type) { Blend = true, Repeat = true });
                    };
                    break;
                case BuffType.ColdArcherBuff:
                    Effects.Add(effect = new BuffEffect(Libraries.Monsters[(ushort)Monster.HornedArcher], 477, 7, 700, this, true, type) { Repeat = false });
                    effect.Complete += (o, e) =>
                    {
                        Effects.Add(new BuffEffect(Libraries.Monsters[(ushort)Monster.HornedArcher], 484, 3, 1000, this, true, type) { Blend = true, Repeat = true });
                    };
                    break;
                case BuffType.HornedWarriorShield:
                    Effects.Add(new BuffEffect(Libraries.Monsters[(ushort)Monster.HornedWarrior], 912, 18, 1800, this, true, type) { Repeat = true });
                    break;
                case BuffType.HornedCommanderShield:
                    Effects.Add(effect = new BuffEffect(Libraries.Monsters[(ushort)Monster.HornedCommander], 1173, 1, 100, this, true, type) { Repeat = false, Light = 1 });
                    effect.Complete += (o, e) =>
                    {
                        Effects.Add(new BuffEffect(Libraries.Monsters[(ushort)Monster.HornedCommander], 1174, 16, 1600, this, true, type) { Repeat = true, Light = 1 });
                    };
                    break;
            }
        }
        public void RemoveBuffEffect(BuffType type)
        {
            PlayerObject ob = null;

            if (Race == ObjectType.Player)
            {
                ob = (PlayerObject)this;
            }

            for (int i = 0; i < Effects.Count; i++)
            {
                if (!(Effects[i] is BuffEffect)) continue;
                if (((BuffEffect)(Effects[i])).BuffType != type) continue;
                Effects[i].Repeat = false;
            }

            switch (type)
            {
                case BuffType.SwiftFeet:
                    if (ob != null) ob.Sprint = false;
                    break;
                case BuffType.MoonLight:
                case BuffType.DarkBody:
                    if (ob != null) ob.Sneaking = false;
                    break;
            }
        }

        public virtual Missile CreateProjectile(int baseIndex, MLibrary library, bool blend, int count, int interval, int skip, int lightDistance = 6, bool direction16 = true, Color? lightColour = null, uint targetID = 0)
        {
            return null;
        }

        /// <summary>头顶聊天文字【底部】相对脚底的上移像素。层级：名字(36) → 血条(BloodYOffset) → 称号/会员 → 聊天。</summary>
        protected virtual int ChatYOffset => BloodYOffset + 50;

        public void Chat(string text)
        {
            if (ChatLabel != null && !ChatLabel.IsDisposed)
            {
                ChatLabel.Dispose();
                ChatLabel = null;
            }

            const int chatWidth = 200;
            List<string> chat = new List<string>();

            int index = 0;
            for (int i = 1; i < text.Length; i++)
                if (TextRenderer.MeasureText(text.Substring(index, i - index), ChatFont, new Size(int.MaxValue, int.MaxValue)).Width > chatWidth)
                {
                    chat.Add(text.Substring(index, i - index - 1));
                    index = i - 1;
                }
            chat.Add(text.Substring(index, text.Length - index));

            text = chat[0];
            for (int i = 1; i < chat.Count; i++)
                text += string.Format("\n{0}", chat[i]);

            ChatLabel = new MirLabel
            {
                AutoSize = true,
                BackColour = CommonColor.FromArgb(150, 12, 12, 12),
                ForeColour = CommonColor.DeepSkyBlue,
                OutLine = true,
                OutLineColour = CommonColor.Black,
                UnderLine = true,
                DrawFormat = new TextStyle(TextAnchor.UpperCenter),
                Text = text,
            };
            ChatTime = CMain.Time + 5000;
        }

        public virtual void DrawChat()
        {
            if (ChatLabel == null || ChatLabel.IsDisposed) return;

            if (CMain.Time > ChatTime)
            {
                ChatLabel.Dispose();
                ChatLabel = null;
                return;
            }

            ChatLabel.ForeColour = Dead ? CommonColor.Gray : CommonColor.DeepSkyBlue;
            // 与名字一致：只用 DrawLocation（脚底逻辑坐标）+ 固定偏移，不依赖逐帧变化的 DisplayRectangle。
            ChatLabel.Location = new Point(
                DrawLocation.X - ChatLabel.Size.Width / 2,
                DrawLocation.Y - ChatYOffset - ChatLabel.Size.Height - (Dead ? 35 : 0));
            ChatLabel.Draw();
        }

        public void DrawDamages()
        {
            for (int i = Damages.Count - 1; i >= 0; i--)
            {
                Damage info = Damages[i];
                if (CMain.Time > info.ExpireTime)
                {
                    if (info.DamageLabel != null)
                    {
                        info.DamageLabel.Dispose();
                    }

                    Damages.RemoveAt(i);
                }
                else
                {
                    // 伤害飘字与名字同源：用脚底 DrawLocation 作基准，避免转向/换帧时飘字跳动。
                    info.Draw(DrawLocation);
                }
            }
        }

        public virtual bool ShouldDrawHealth()
        {
            return false;
        }

        // ===== 原始传奇头顶血条（EntityInfo.setBlood / red_blood + empty_blood）=====
        // JS 权威：血条底图 empty_blood、填充 red_blood，二者 x=-width/2 居中、y=-bloodY+1；
        // bloodY 默认 78（实体配置可覆盖）。填充按比例裁剪（NorMonsterBloodView: icon.width=220*pct）。
        // 图集来自 BloodFont（default.res.json subkeys：red_blood/yellow_blood/empty_blood）。
        private static int _originBloodRequested;

        // 血条数值文本按“文本内容”共享 label：同屏同血量的实体（如一群满血的鸡）共用一张已烘焙纹理，
        // 否则每个对象各持一个 MirLabel = 各一张 RenderTarget 纹理 = 每个实体多一次切段/draw call。
        // 与名字标签同一思路（名字按 文本+颜色 共享），这里文本本身就含 当前/最大，无需再比颜色/字体。
        private static readonly Dictionary<string, MirLabel> _sharedBloodLabels = new Dictionary<string, MirLabel>();

        private static void EnsureOriginBloodSheet()
        {
            if (System.Threading.Interlocked.Exchange(ref _originBloodRequested, 1) != 0) return;
            _ = Mir2AtlasLibrary.GetSheetAsync("BloodFont_json");
        }

        /// <summary>原始血条相对脚底 DrawLocation 的上移像素（JS EntityInfo._bloodY 默认 78）。</summary>
        protected virtual int BloodYOffset => 78;

        public void DrawHealth()
        {
            if (Dead)
            {
                return;
            }
            if (Race != ObjectType.Player && Race != ObjectType.Monster)
            {
                return;
            }

            if (CMain.Time >= HealthTime)
            {
                if (!ShouldDrawHealth()) return;
            }

            EnsureOriginBloodSheet();

            if (!Mir2AtlasLibrary.TryGetFrame("BloodFont_json", "empty_blood", out var bg) || bg?.Texture == null ||
                !Mir2AtlasLibrary.TryGetFrame("BloodFont_json", "red_blood", out var fill) || fill?.Texture == null)
                return; // 原始素材未就绪，本帧不画（图集异步加载，下一帧自然出现）

            // 以底图自然宽度为准；填充图按同一宽度、相同左边缘对齐，避免两者宽度不一致导致错位。
            int barW = Math.Max(1, (int)bg.SourceRectangle.Width);
            int barH = Math.Max(1, (int)bg.SourceRectangle.Height);
            int barX = DrawLocation.X - barW / 2;                 // JS: x = -width>>1
            int barY = DrawLocation.Y - BloodYOffset + 1;         // JS: y = -_bloodY + 1

            DXManager.Draw(bg.Texture, bg.SourceRectangle,
                           new Rectangle(barX, barY, barW, barH), CommonColor.White, MirBlend.Normal);

            // 玩家自己的血量走 global::Web_Mir2.Shared.Protocol.sc_HealthChanged，只更新 HP、不写 MaxHP 字段（那是 global::Web_Mir2.Shared.Protocol.sc_ObjectHealth 给怪物用的），
            // 所以玩家 MaxHP 恒为 0 → PercentHealth 恒为 0，血条永远空。玩家最大血取 Stats[Stat.HP]。
            // 注意：UserObject 自己声明了 HP 字段，隐藏了基类 MapObject.HP。基类里直接读 HP 拿到的是
            // 一直为 0 的基类字段，所以玩家血条必须显式读 user.HP（global::Web_Mir2.Shared.Protocol.sc_HealthChanged 更新的那个）。
            long maxHealth = this is UserObject user && user.Stats != null ? user.Stats[Stat.HP] : MaxHP;
            int curHealth = this is UserObject curUser ? curUser.HP : HP;
            float pct = maxHealth > 0 ? System.Math.Max(0f, System.Math.Min(1f, curHealth / (float)maxHealth)) : 0f;
            int fillW = (int)(barW * pct);
            if (fillW > 0)
            {
                // 填充从左侧裁剪，高度与底图对齐（原版 icon.width = 220 * pct）。
                Rectangle fillSrc = new Rectangle(fill.SourceRectangle.X, fill.SourceRectangle.Y,
                                                  Math.Min(fillW, fill.SourceRectangle.Width), fill.SourceRectangle.Height);
                DXManager.Draw(fill.Texture, fillSrc,
                               new Rectangle(barX, barY, fillW, barH), CommonColor.White, MirBlend.Normal);
            }

            // 数值 Label 在血条上方再抬高 10px
            DrawBloodLabel(barX + barW / 2, barY + barH / 2 - 10);
        }

        /// <summary>血条数值文本 "当前血/总血"（原始 txt_value = truehp/maxHp），一律用服务端下发的精确 HP/MaxHP。</summary>
        // 文本只由 hp/max 决定，按实例缓存：血条每帧绘制，但只在 HP/MaxHP 变化时才重新拼字符串。
        // 注意 UserObject 用 new 隐藏了基类 HP：玩家必须取 player.HP，其它对象取 ob.HP。
        private string _healthText;
        private int _healthTextHP, _healthTextMax;
        public static string GetHealthText(MapObject ob)
        {
            if (ob == null) return string.Empty;

            int hp, max;
            if (ob is UserObject player && player.Stats != null)
            {
                hp = player.HP;
                max = player.Stats[Stat.HP];
            }
            else
            {
                hp = ob.HP;
                max = ob.MaxHP;
            }

            if (ob._healthText != null && ob._healthTextHP == hp && ob._healthTextMax == max)
            {
                return ob._healthText;
            }

            if (max > 0)
            {
                ob._healthText = $"{hp}/{max}";
            }
            else
            {
                ob._healthText = $"{hp}";
            }
            ob._healthTextHP = hp;
            ob._healthTextMax = max;
            return ob._healthText;
        }

        private void DrawBloodLabel(int centerX, int centerY)
        {
            MirLabel label = GetSharedBloodLabel(GetHealthText(this));
            // AutoSize 在 Text 赋值时已算好宽高，直接按真实宽高居中定位。
            label.Location = new Point(centerX - label.Size.Width / 2, centerY - label.Size.Height / 2);
            label.Draw();
        }

        /// <summary>取（或新建）该文本对应的共享血量标签。文本首次出现才烘焙一次纹理，之后同文本复用。</summary>
        private static MirLabel GetSharedBloodLabel(string text)
        {
            if (_sharedBloodLabels.TryGetValue(text, out MirLabel label) && label != null && !label.IsDisposed)
            {
                return label;
            }

            label = new MirLabel
            {
                Font = FontConst.F9,
                AutoSize = true,
                BackColour = CommonColor.Transparent,
                ForeColour = CommonColor.White,
                OutLine = true,
                OutLineColour = CommonColor.Black,
                Text = text,
            };
            string key = text;
            label.Disposing += (o, e) => _sharedBloodLabels.Remove(key);
            _sharedBloodLabels[key] = label;
            return label;
        }

        public void DrawPoison()
        {
            byte poisoncount = 0;
            if (Poison != PoisonType.None)
            {
                if (Poison.HasFlag(PoisonType.Green))
                {
                    DXManager.Draw(DXManager.PoisonDotBackground, new Rectangle(0, 0, 6, 6), new Vector3((float)(DisplayRectangle.X + 7 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 21), 0.0F), CommonColor.Black);
                    DXManager.Draw(DXManager.RadarTexture, new Rectangle(0, 0, 4, 4), new Vector3((float)(DisplayRectangle.X + 8 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 20), 0.0F), CommonColor.Green);
                    poisoncount++;
                }
                if (Poison.HasFlag(PoisonType.Red))
                {
                    DXManager.Draw(DXManager.PoisonDotBackground, new Rectangle(0, 0, 6, 6), new Vector3((float)(DisplayRectangle.X + 7 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 21), 0.0F), CommonColor.Black);
                    DXManager.Draw(DXManager.RadarTexture, new Rectangle(0, 0, 4, 4), new Vector3((float)(DisplayRectangle.X + 8 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 20), 0.0F), CommonColor.Red);
                    poisoncount++;
                }
                if (Poison.HasFlag(PoisonType.Bleeding))
                {
                    DXManager.Draw(DXManager.PoisonDotBackground, new Rectangle(0, 0, 6, 6), new Vector3((float)(DisplayRectangle.X + 7 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 21), 0.0F), CommonColor.Black);
                    DXManager.Draw(DXManager.RadarTexture, new Rectangle(0, 0, 4, 4), new Vector3((float)(DisplayRectangle.X + 8 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 20), 0.0F), CommonColor.DarkRed);
                    poisoncount++;
                }
                if (Poison.HasFlag(PoisonType.Slow))
                {
                    DXManager.Draw(DXManager.PoisonDotBackground, new Rectangle(0, 0, 6, 6), new Vector3((float)(DisplayRectangle.X + 7 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 21), 0.0F), CommonColor.Black);
                    DXManager.Draw(DXManager.RadarTexture, new Rectangle(0, 0, 4, 4), new Vector3((float)(DisplayRectangle.X + 8 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 20), 0.0F), CommonColor.Purple);
                    poisoncount++;
                }
                if (Poison.HasFlag(PoisonType.Stun) || Poison.HasFlag(PoisonType.Dazed))
                {
                    DXManager.Draw(DXManager.PoisonDotBackground, new Rectangle(0, 0, 6, 6), new Vector3((float)(DisplayRectangle.X + 7 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 21), 0.0F), CommonColor.Black);
                    DXManager.Draw(DXManager.RadarTexture, new Rectangle(0, 0, 4, 4), new Vector3((float)(DisplayRectangle.X + 8 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 20), 0.0F), CommonColor.Yellow);
                    poisoncount++;
                }
                if (Poison.HasFlag(PoisonType.Blindness))
                {
                    DXManager.Draw(DXManager.PoisonDotBackground, new Rectangle(0, 0, 6, 6), new Vector3((float)(DisplayRectangle.X + 7 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 21), 0.0F), CommonColor.Black);
                    DXManager.Draw(DXManager.RadarTexture, new Rectangle(0, 0, 4, 4), new Vector3((float)(DisplayRectangle.X + 8 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 20), 0.0F), CommonColor.MediumVioletRed);
                    poisoncount++;
                }
                if (Poison.HasFlag(PoisonType.Frozen))
                {
                    DXManager.Draw(DXManager.PoisonDotBackground, new Rectangle(0, 0, 6, 6), new Vector3((float)(DisplayRectangle.X + 7 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 21), 0.0F), CommonColor.Black);
                    DXManager.Draw(DXManager.RadarTexture, new Rectangle(0, 0, 4, 4), new Vector3((float)(DisplayRectangle.X + 8 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 20), 0.0F), CommonColor.Blue);
                    poisoncount++;
                }
                if (Poison.HasFlag(PoisonType.Paralysis) || Poison.HasFlag(PoisonType.LRParalysis))
                {
                    DXManager.Draw(DXManager.PoisonDotBackground, new Rectangle(0, 0, 6, 6), new Vector3((float)(DisplayRectangle.X + 7 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 21), 0.0F), CommonColor.Black);
                    DXManager.Draw(DXManager.RadarTexture, new Rectangle(0, 0, 4, 4), new Vector3((float)(DisplayRectangle.X + 8 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 20), 0.0F), CommonColor.Gray);
                    poisoncount++;
                }
                if (Poison.HasFlag(PoisonType.DelayedExplosion))
                {
                    DXManager.Draw(DXManager.PoisonDotBackground, new Rectangle(0, 0, 6, 6), new Vector3((float)(DisplayRectangle.X + 7 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 21), 0.0F), CommonColor.Black);
                    DXManager.Draw(DXManager.RadarTexture, new Rectangle(0, 0, 4, 4), new Vector3((float)(DisplayRectangle.X + 8 + (poisoncount * 5)), (float)(DisplayRectangle.Y - 20), 0.0F), CommonColor.Orange);
                    poisoncount++;
                }
            }
        }
    }

    /// <summary>动画片段循环信息（玩家/怪物动作的"原地循环若干次"）。只被非静止对象的帧推进使用。</summary>
    public class FrameLoop
    {
        public MirAction Action { get; set; }
        public int Start { get; set; }
        public int End { get; set; }
        public int Loops { get; set; }

        public int CurrentCount { get; set; }
    }
}
