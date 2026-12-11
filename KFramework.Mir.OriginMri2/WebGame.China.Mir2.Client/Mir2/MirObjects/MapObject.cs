using Client.MirControls;
using Client.MirGraphics;
using Client.MirScenes;
using Client.MirSounds;
using WebGame.Mir2.MonoGame.Client;

namespace Client.MirObjects
{
    /// <summary>
    /// 地图对象基类（partial，按对象种类拆文件）：
    ///   • MapObject.cs（本文件）——两类共用的骨架：身份 / 选中 / 格子与屏幕坐标 / 绘制基准 / 头顶名字；
    ///   • MapObject.非静止.cs——会动的对象（玩家 / 怪物 / NPC / 法术）才有的动画与动作：动作队列、帧状态、
    ///     帧节拍、统一动画口径，以及特效 / 聊天 / 血条 / 毒 / 伤害飘字等表现；
    ///   • MapObject.静止物体.cs——静止物体（地面掉落物、地图装饰）共用的静态锚点计算。
    ///
    /// 三者是同一个类的 partial 声明，成员互相可见；拆分只按职责归文件，不改变运行行为。
    /// </summary>
    public abstract partial class MapObject
    {
        public static List<MirLabel> LabelList = new List<MirLabel>();

        public static UserObject User;
        public static MapObject MouseObject, TargetObject, MagicObject;
        // 脚底选中环的"当前选中对象"：点击任意可交互实体（NPC/怪物/玩家）即设为它，
        // 单一变量天然互斥（新选中覆盖旧选中）；对象离场时由 Remove() 清理。
        public static MapObject SelectionTarget;

        private static uint mouseObjectID;
        public static uint MouseObjectID
        {
            get => mouseObjectID;
            set
            {
                if (mouseObjectID == value) return;
                mouseObjectID = value;
                MouseObject = MapControl.Objects.TryGetValue(value, out var obj) ? obj : null;
            }
        }

        private static uint lastTargetObjectId;
        private static uint targetObjectID;
        public static uint TargetObjectID
        {
            get => targetObjectID;
            set
            {
                if (targetObjectID == value) return;
                lastTargetObjectId = value;
                targetObjectID = value;
                TargetObject = MapControl.Objects.TryGetValue(value, out var obj) ? obj : null;
            }
        }

        /// <summary>
        /// 可攻击对象：此字段【一定是可攻击实体】——可攻击的怪物、其他玩家、卫士(守卫/弓卫)等敌对实体，
        /// 也包括召唤物/宠物等能被攻击的对象；绝不会是 NPC / 物品 / 自己 / 尸体。
        /// 普通攻击和所有攻击法术统一以它为目标；选中 NPC 时它必为 null（见 SelectTarget），
        /// 永不把 NPC 塞进来。与 MouseObject（鼠标悬停、移到 UI 即 null）不同，它一旦选中就持续保持。
        /// 后端就是 TargetObject/TargetObjectID。
        /// </summary>
        public static MapObject CanAttackTargetObject
        {
            get => TargetObject;
            set => TargetObjectID = value != null ? value.ObjectID : 0;
        }

        /// <summary>
        /// 是否攻击/追击当前选中的目标（b=bool 前缀，遵循项目命名习惯）。
        /// 点中可攻击对象时由 SelectTarget 置 true；点地面时置 false（仅停止自动攻击与追击，不清空 CanAttackTargetObject）。
        /// 与"是否选中目标"解耦：目标可以一直保持选中，但玩家点地面后不再自动打它/走向它。
        /// 【只管自动普攻/追击】施法（雷电术/灵魂火符等）不受此开关影响：UseMagic 只读 CanAttackTargetObject，
        /// 所以点地面后仍可手动施法攻击选中的目标。
        /// </summary>
        public static bool bAutoAttackSelectTarget;

        /// <summary>
        /// 统一"选中"入口（脚底环 SelectionTarget + 攻击目标 CanAttackTargetObject + 法术目标 MagicObjectID）。
        /// 【参数 target 只是"被点选的对象"，不要求可攻击】——NPC、物品也会传进来。
        /// 只有可攻击对象（怪物/玩家，排除 NPC/物品/死亡）才写入 CanAttackTargetObject；
        /// 传 NPC/物品/null/死亡对象时，脚底环可以留在它身上，但 CanAttackTargetObject 一律置 null，
        /// 从而保证 CanAttackTargetObject 永远只装可攻击对象。
        /// 所有点击选中处都应走这里。
        /// </summary>
        public static void SelectTarget(MapObject target)
        {
            if (target == null || target.Dead)
            {
                SelectionTarget = null;
                CanAttackTargetObject = null;
                MagicObjectID = 0;
                bAutoAttackSelectTarget = false;
                return;
            }

            SelectionTarget = target;

            if (target.Race == ObjectType.Item || target.Race == ObjectType.Merchant || target is NPCObject)
            {
                CanAttackTargetObject = null;
                MagicObjectID = 0;
                bAutoAttackSelectTarget = false;
                return;
            }

            CanAttackTargetObject = target;
            bAutoAttackSelectTarget = true; // 点中可攻击对象 → 允许自动攻击/追击它

            if (target is MonsterObject monster && monster.AI != 6)
            {
                MagicObjectID = target.ObjectID;
            }
            else
            {
                MagicObjectID = 0;
            }

        }

        private static uint magicObjectID;
        public static uint MagicObjectID
        {
            get => magicObjectID;
            set
            {
                if (magicObjectID == value) return;
                magicObjectID = value;
                MagicObject = MapControl.Objects.TryGetValue(value, out var obj) ? obj : null;
            }
        }

        /// <summary>
        /// 场景销毁（退出到选人界面）时清空所有跨场景残留的静态选中状态。
        /// 脚底选中环由 MapControl.DrawSelectionRing 每帧跟随 SelectionTarget/TargetObject 绘制，
        /// 这些是 static 字段；Dispose 只把 MapControl=null 不会清它们，导致重进游戏后旧环仍被画出来。
        /// 这里直接置字段与内部 ID，绕过各 ID setter 对 MapControl.Objects 的依赖（此时 MapControl 可能为 null）。
        /// </summary>
        public static void ClearSceneSelection()
        {
            SelectionTarget = null;
            MouseObject = null;
            TargetObject = null;
            MagicObject = null;
            mouseObjectID = 0;
            targetObjectID = 0;
            lastTargetObjectId = 0;
            magicObjectID = 0;
            bAutoAttackSelectTarget = false;
        }

        public abstract ObjectType Race { get; }
        public abstract bool Blocking { get; }

        public uint ObjectID;
        public string Name = string.Empty;
        public Point CurrentLocation, MapLocation;
        public MirDirection Direction;
        public bool Dead, Hidden, SitDown, Sneaking;

        public bool Blend = true;

        public MLibrary BodyLibrary;
        public Color DrawColour = CommonColor.White, NameColour = CommonColor.White, LightColour = CommonColor.White;
        public MirLabel NameLabel, GuildLabel;
        public int DrawFrame, DrawWingFrame;
        public Point DrawLocation, Movement, FinalDrawLocation, OffSetMove;
        public Rectangle DisplayRectangle;
        public int DrawY;

        public MirLabel TempLabel;

        public uint LastTargetObjectId => lastTargetObjectId;

        protected Point GlobalDisplayLocationOffset
        {
            get { return new Point(0, 0); }
        }

        protected MapObject() { }

        protected MapObject(uint objectID)
        {
            ObjectID = objectID;

            if (MapControl.Objects.TryGetValue(ObjectID, out var existingObject))
                existingObject.Remove();

            MapControl.Objects[ObjectID] = this;
            MapControl.ObjectsList.Add(this);
            RestoreTargetStates();
        }

        public void Remove()
        {
            if (MouseObject == this) MouseObjectID = 0;
            if (TargetObject == this)
            {
                TargetObjectID = 0;
                lastTargetObjectId = ObjectID;
            }
            if (MagicObject == this) MagicObjectID = 0;
            if (SelectionTarget == this) SelectionTarget = null;

            MapControl.Objects.Remove(ObjectID);
            MapControl.ObjectsList.Remove(this);
            GameScene.Scene.MapControl.RemoveObject(this);

            if (ObjectID != GameScene.NPCID) return;

            GameScene.NPCID = 0;
            GameScene.Scene.NPCDialog.Hide();
            GameScene.Scene.NPCTeleporterDialog.Hide();
        }

        public abstract void Process();
        public abstract void Draw();
        public abstract bool MouseOver(Point p);

        /// <summary>
        /// 恢复跨包/跨场景后丢失的选中状态：MouseObject/TargetObject/MagicObject 的 ID 落在本对象上时重新指回自己。
        /// </summary>
        private void RestoreTargetStates()
        {
            if (MouseObjectID == ObjectID)
                MouseObject = this;

            if (TargetObjectID == ObjectID)
                TargetObject = this;

            if (MagicObjectID == ObjectID)
                MagicObject = this;

            if (!this.Dead &&
                TargetObject == null &&
                LastTargetObjectId == ObjectID)
            {
                switch (Race)
                {
                    case ObjectType.Player:
                    case ObjectType.Monster:
                        targetObjectID = ObjectID;
                        TargetObject = this;
                        break;
                }
            }
        }

        public Color ApplyDrawColour()
        {
            Color drawColour = DrawColour;
            if (drawColour == CommonColor.Gray)
            {
                drawColour = CommonColor.White;
                DXManager.SetGrayscale(true);
            }
            return drawColour;
        }

        public virtual void CreateLabel()
        {
            NameLabel = null;

            for (int i = 0; i < LabelList.Count; i++)
            {
                if (LabelList[i].Text != Name || LabelList[i].ForeColour != NameColour) continue;
                NameLabel = LabelList[i];
                break;
            }


            if (NameLabel != null && !NameLabel.IsDisposed) return;

            NameLabel = new MirLabel
            {
                AutoSize = true,
                BackColour = CommonColor.Transparent,
                ForeColour = NameColour,
                OutLine = true,
                OutLineColour = CommonColor.Black,
                Text = Name,
            };
            NameLabel.Disposing += (o, e) => LabelList.Remove(NameLabel);
            LabelList.Add(NameLabel);



        }
        /// <summary>名字【中心】相对脚底 DrawLocation 的上移像素。
        /// 原始传奇 EntityInfo：名字文本顶部 y = -(bloodY-48) = -30（相对脚底），血条 y = -bloodY=-78。
        /// 名字中心 ≈ 30 + 半字高(约7) = 37，取 36 忠实还原（之前 48 偏高）。改这一个常量即可整体升降名字。
        /// 名字只用实体逻辑坐标 + 固定偏移，不碰动画帧 offX/offY，故跑动不抖。各体型可重写。</summary>
        protected virtual int NameYOffset => 36;

        public virtual void DrawName()
        {
            CreateLabel();

            if (NameLabel == null) return;

            // 只用 DrawLocation（脚底逻辑坐标，随移动平滑变化），不依赖逐帧变化的动画矩形。
            NameLabel.Location = new Point(
                DrawLocation.X - NameLabel.Size.Width / 2,
                DrawLocation.Y - NameYOffset - NameLabel.Size.Height / 2 + (Dead ? 35 : 0));
            NameLabel.Draw();
        }

        // 调试可视化：在对象的 DrawLocation（模型参考点/脚底基准）画一个红色圆圈，
        // 便于核对“模型实际画出来的位置”是否偏离了这个基准点（用来查模型画歪/偏移）。
        public static bool DebugShowDrawLocation = false;
        public static void DrawLocationMarker(Point p)
        {
            if (!DebugShowDrawLocation) return;
            const int r = 7;
            const int seg = 28;
            var pts = new KFramework.MonoGame.Vector2[seg + 1];
            for (int i = 0; i <= seg; i++)
            {
                double a = i * 2.0 * Math.PI / seg;
                pts[i] = new KFramework.MonoGame.Vector2(p.X + (float)(r * Math.Cos(a)), p.Y + (float)(r * Math.Sin(a)));
            }
            DXManager.DrawLines(pts, 2f, CommonColor.Red);
        }

        // 调试可视化：把点击区域 DisplayRectangle 画成绿色矩形轮廓，便于核对命中框是否与模型贴合。
        public static void DrawRectangleMarker(Rectangle rect)
        {
            if (!DebugShowDrawLocation) return;
            if (rect.Width <= 0 || rect.Height <= 0) return;
            int x = rect.X, y = rect.Y, w = rect.Width, h = rect.Height;
            var pts = new KFramework.MonoGame.Vector2[]
            {
                new KFramework.MonoGame.Vector2(x, y),
                new KFramework.MonoGame.Vector2(x + w, y),
                new KFramework.MonoGame.Vector2(x + w, y + h),
                new KFramework.MonoGame.Vector2(x, y + h),
                new KFramework.MonoGame.Vector2(x, y),
            };
            DXManager.DrawLines(pts, 2f, CommonColor.Lime);
        }

        public virtual void DrawBlend()
        {
            DXManager.SetBlend(true, 0.3F); //0.8
            Draw();
            DXManager.SetBlend(false);
        }

        public abstract void DrawBehindEffects(bool effectsEnabled);

        public abstract void DrawEffects(bool effectsEnabled);
    }

}
