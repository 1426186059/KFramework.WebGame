using Client.MirControls;
using Client.MirGraphics;
using Client.MirScenes;
using WebGame.Mir2.MonoGame.Client;
using Web_Mir2.Shared.Protocol;
namespace Client.MirObjects
{
    public partial class NPCObject : MapObject
    {
        public override ObjectType Race
        {
            get { return ObjectType.Merchant; }
        }
        public override bool Blocking
        {
            get { return true; }
        }

        public FrameSet Frames;
        public Frame Frame;

        public int BaseIndex, FrameIndex, FrameInterval,
            EffectFrameIndex, EffectFrameInterval;

        // 策划表 NPC 索引（跨地图/多摆放实例稳定），任务面板按它匹配发放/交付 NPC。
        public int ConfigIndex;

        public ushort Image;
        public Color Colour = CommonColor.White;
        /// <summary>原始页游 NPC 显示缩放（来自 ObjectNPC.Scale，即 NPCInfo.OriginSettings.ScalePercent/100）。</summary>
        public float Scale = 1f;

        /// <summary>非零 = NPCInfo.Image 是原始传奇 model 号，走 Mir2OriginObjectLibrary 的独立图集。</summary>
        private int _originModel;

        /// <summary>经典兜底诊断去重：每个 origin model 只打一次日志，定位“名字在、精灵没有”的根因。</summary>
        private static readonly System.Collections.Generic.Dictionary<int, int> _npcFallbackLogged = new();
        /// <summary>1827/1910 绘制诊断去重：CDN 资源确认存在，记录实际绘制屏幕矩形与脚点，确认是否被推到屏幕外。</summary>
        private static readonly System.Collections.Generic.Dictionary<int, int> _npcDrawDiag = new();

        /// <summary>后台懒预取：把自己当前动作的各方向暖好（低优先级，空闲才下）。</summary>
        public QuestIcon QuestIcon = QuestIcon.None;

        // ===== NPC 头顶任务标记（原始传奇 effect 499 / model 10102 循环特效）=====
        // 原始传奇 JS：TaskData.mainTaskUpate 里，仅当"当前任务 Finish(完成待交) 且该 NPC 是 tnpc(交付NPC)"
        // 时调 npc.setTask(true) → addEntityEffect(npc, 499, 270, 120, -1, 0) 循环特效；其它状态一律不显示。
        private const int TaskEffectId = 499;
        private bool _taskEffectActive;
        private int _taskEffectModel, _taskEffectAction, _taskEffectDir, _taskEffectIntval;
        private int _taskEffectFrame;
        private long _taskEffectNextFrame;

        private bool _canChangeDir = true;

        public bool CanChangeDir
        {
            get { return _canChangeDir; }
            set
            {
                _canChangeDir = value;
                if (value == false) Direction = 0;
            }
        }

        public List<ClientQuestInfoRunItem> Quests;


        public NPCObject(uint objectID) : base(objectID)
        {
        }

        public void Load(global::Web_Mir2.Shared.Protocol.sc_ObjectNPC info)
        {
            ConfigIndex = info.TableID;

            // 名字/NameUI/模型/缩放都是 NPCInfo.json 配置数据，按 ConfigIndex 查本地表，协议不再下发。
            ExcelTableMgr.TryGetNPC(ConfigIndex, out NPCInfoTable npcConfig);
            if (npcConfig == null)
            {
                Name = string.Empty;
                Image = 0;
                Scale = 1f;
            }
            else
            {
                Name = string.IsNullOrEmpty(npcConfig.NameUI) ? npcConfig.Name : npcConfig.NameUI;
                Image = npcConfig.Image;
                Scale = npcConfig.OriginSettings != null && npcConfig.OriginSettings.ScalePercent > 0
                    ? npcConfig.OriginSettings.ScalePercent / 100f
                    : 1f;
            }

            // 服务端 NPC 名字颜色固定为绿色（Color.Lime），属于约定而不是运行期数据，本地直接给。
            NameColour = CommonColor.Lime;
            CurrentLocation = (info.Location).ToDrawingPoint();
            Direction = (MirDirection)(info.Direction);
            Movement = (info.Location).ToDrawingPoint();
            MapLocation = (info.Location).ToDrawingPoint();
            GameScene.Scene.MapControl.AddObject(this);

            // 不能用运行时 ObjectID 匹配任务：同一策划表 NPC（如老兵 10011）有多张地图的摆放实例，
            // 服务端下发的 StartNpcObjectID 会选错实例，导致当前地图的 NPC 匹配不到任何任务。
            // 服务端已在 global::Web_Mir2.Shared.Protocol.sc_ObjectNPC.QuestIDs 下发该 NPC 绑定的任务 Index 列表，按 Index 查才可靠。
            Quests = info.QuestIDs
                .Select(qid => UserQuestModel.GetQuestInfo(qid))
                .Where(c => c != null)
                .ToList();

            Colour = KFramework.MonoGame.Color.FromArgb(info.Colour);

            // 换成原始传奇 NPC 表后 Image 就是页游 model 号（如 医师=1078）；旧表只有 0~185，
            // 用 1000 作阈值区分，两套表都能安全运行，CDN 资源就绪后自动生效。
            _originModel = Image >= 1000 ? (int)Image : 0;
            if (_originModel > 0)
                Mir2OriginObjectLibrary.Request(Mir2ObjectKind.NPC, _originModel,
                                                Mir2OriginObjectLibrary.ActionStand,
                                                Mir2OriginObjectLibrary.GetDir(Mir2OriginObjectLibrary.NPCTotalDir, 0), EResLoadPriority.Visible);

            LoadLibrary();

            // BodyLibrary 可能为 null：Image 越界，或浏览器端资源库尚未异步加载完成。
            // 直接 BodyLibrary.Frames 会 NullReferenceException（?? 只能兜住 Frames 为 null），
            // 这里与 MonsterObject 保持一致，先判空再回退默认帧集。
            Frames = (BodyLibrary != null ? BodyLibrary.Frames : null) ?? FrameSet.DefaultNPC;

            Light = 10;
            BaseIndex = 0;

            SetAction(true);
        }

        public void LoadLibrary()
        {
            if (Image < Libraries.NPCs.Length)
                BodyLibrary = Libraries.NPCs[Image];
            else if (Image >= 1000 && Image < 1100)
                BodyLibrary = Libraries.Flags[Image - 1000];
        }

        public override void Process()
        {
            bool update = CMain.Time >= NextMotion || GameScene.CanMove;

            ProcessFrames();
            ProcessTaskEffect();

            if (update)
            {
                UpdateBestQuestIcon();
            }

            if (Frame == null)
            {
                DrawFrame = 0;
                DrawWingFrame = 0;
            }
            else
            {
                DrawFrame = Frame.Start + (Frame.OffSet * (byte)Direction) + FrameIndex;
                DrawWingFrame = Frame.EffectStart + (Frame.EffectOffSet * (byte)Direction) + EffectFrameIndex;
            }

            DrawY = CurrentLocation.Y;

            DrawLocation = new Point((Movement.X - User.Movement.X + MapControl.OffSetX) * MapControl.CellWidth, (Movement.Y - User.Movement.Y + MapControl.OffSetY) * MapControl.CellHeight);
            DrawLocation.Offset(User.OffSetMove);
            DrawLocation.Offset(GlobalDisplayLocationOffset);

            if (BodyLibrary != null)
                FinalDrawLocation = DrawLocation.Add(BodyLibrary.GetOffSet(DrawFrame));

            if (BodyLibrary != null && update)
            {
                FinalDrawLocation = DrawLocation.Add(BodyLibrary.GetOffSet(DrawFrame));
                DisplayRectangle = new Rectangle(DrawLocation, BodyLibrary.GetTrueSize(DrawFrame).ToPoint());
            }

            for (int i = 0; i < Effects.Count; i++)
                Effects[i].Process();

            Color colour = DrawColour;

            switch (Poison)
            {
                case PoisonType.None:
                    DrawColour = CommonColor.White;
                    break;
                case PoisonType.Green:
                    DrawColour = CommonColor.Green;
                    break;
                case PoisonType.Red:
                    DrawColour = CommonColor.Red;
                    break;
                case PoisonType.Bleeding:
                    DrawColour = CommonColor.DarkRed;
                    break;
                case PoisonType.Slow:
                    DrawColour = CommonColor.Purple;
                    break;
                case PoisonType.Stun:
                case PoisonType.Dazed:
                    DrawColour = CommonColor.Yellow;
                    break;
                case PoisonType.Blindness:
                    DrawColour = CommonColor.MediumVioletRed;
                    break;
                case PoisonType.Frozen:
                    DrawColour = CommonColor.Blue;
                    break;
                case PoisonType.Paralysis:
                case PoisonType.LRParalysis:
                    //case PoisonType.FlamingMutantWeb:
                    DrawColour = CommonColor.Gray;
                    break;
            }


            if (colour != DrawColour) GameScene.Scene.MapControl.TextureValid = false;

        }
        public virtual void ProcessFrames()
        {
            if (Frame == null) return;

            switch (CurrentAction)
            {
                case MirAction.Standing:
                case MirAction.Harvest:
                    if (CMain.Time >= NextMotion)
                    {
                        GameScene.Scene.MapControl.TextureValid = false;

                        if (SkipFrames) UpdateFrame();

                        if (UpdateFrame() >= Frame.Count)
                        {
                            FrameIndex = Frame.Count - 1;
                            SetAction();
                        }
                        else
                        {
                            NextMotion += FrameInterval;
                        }
                    }

                    if(EffectFrameInterval > 0)
                        if (CMain.Time >= NextMotion2)
                        {
                            GameScene.Scene.MapControl.TextureValid = false;

                            if (SkipFrames) UpdateFrame2();

                            if (UpdateFrame2() >= Frame.EffectCount)
                                EffectFrameIndex = Frame.EffectCount - 1;
                            else
                                NextMotion2 += EffectFrameInterval;
                        }
                    break;

            }

        }
        public int UpdateFrame()
        {
            if (Frame == null) return 0;

            if (Frame.Reverse) return Math.Abs(--FrameIndex);

            return ++FrameIndex;
        }

        public int UpdateFrame2()
        {
            if (Frame == null) return 0;

            if (Frame.Reverse) return Math.Abs(--EffectFrameIndex);

            return ++EffectFrameIndex;
        }

        public virtual void SetAction(bool randomStartFrame = false)
        {
            if (ActionFeed.Count == 0)
            {
                // 原始页游 NPC（走 CDN 独立图集）：只播待机，避免随机切到 Harvest→Attack 图集缺失/未预取导致整段消失。
                if (_originModel > 0)
                    CurrentAction = MirAction.Standing;
                else if (CMain.Random.Next(2) == 0 && Frames.Count > 1)
                    CurrentAction = MirAction.Harvest;
                else
                    CurrentAction = MirAction.Standing;

                Frames.TryGetValue(CurrentAction, out Frame);

                if (randomStartFrame)
                {
                    var frameIndex = new Random().Next(Frame.Count);

                    FrameIndex = frameIndex;
                    EffectFrameIndex = Math.Min(Frame.EffectCount, frameIndex);
                }
                else
                {
                    FrameIndex = 0;
                    EffectFrameIndex = 0;
                }

                if (MapLocation != CurrentLocation)
                {
                    GameScene.Scene.MapControl.RemoveObject(this);
                    MapLocation = CurrentLocation;
                    GameScene.Scene.MapControl.AddObject(this);
                }

                if (Frame == null) return;

                FrameInterval = Frame.Interval;
                // 跟随原始传奇：用该 NPC 模型该动作的 intval（逐模型逐动作每帧毫秒）覆盖帧间隔；
                // 非 origin NPC/缺失动作时回落 Frame.Interval。
                if (_originModel > 0 && Mir2OriginObjectLibrary.TryGetInterval(_originModel, Mir2OriginObjectLibrary.MapAction(CurrentAction), out int oiv) && oiv > 0)
                    FrameInterval = oiv;
                EffectFrameInterval = Frame.EffectInterval;
            }
            else
            {
                QueuedAction action = ActionFeed[0];
                ActionFeed.RemoveAt(0);

                CurrentAction = action.Action;
                CurrentLocation = action.Location;

                //if(CanChangeDir)
                //    Direction = action.Direction;

                FrameIndex = 0;
                EffectFrameIndex = 0;

                if (Frame == null) return;

                FrameInterval = Frame.Interval;
                // 跟随原始传奇：用该 NPC 模型该动作的 intval（逐模型逐动作每帧毫秒）覆盖帧间隔；
                // 非 origin NPC/缺失动作时回落 Frame.Interval。
                if (_originModel > 0 && Mir2OriginObjectLibrary.TryGetInterval(_originModel, Mir2OriginObjectLibrary.MapAction(CurrentAction), out int oiv) && oiv > 0)
                    FrameInterval = oiv;
                EffectFrameInterval = Frame.EffectInterval;
            }

            NextMotion = CMain.Time + FrameInterval;
            NextMotion2 = CMain.Time + EffectFrameInterval;

            GameScene.Scene.MapControl.TextureValid = false;

        }
        public override void Draw()
        {
            // 换表后 Image 多为原始传奇 model 号（1000+），走 CDN 独立图集；但部分 NPC 的 Image 仍是经典 .Lib 索引
            // （如 1827）被误当 origin 号，导致 origin 精灵缺失而不显示。故 origin 缺失时回落 .Lib 经典图集，保证 NPC 始终可见。
            // 2config.modelInfo 里 NPC 待机动作 totaldir=1，方向一律折叠到 NONE(=4)。
            bool drawnByCdn = false;
            int action = Mir2OriginObjectLibrary.MapAction(CurrentAction);
            int dir = Mir2OriginObjectLibrary.GetDir(Mir2OriginObjectLibrary.NPCTotalDir, (int)Direction);
            if (_originModel > 0)
            {
                Mir2OriginObjectLibrary.Request(Mir2ObjectKind.NPC, _originModel, action, dir, EResLoadPriority.Visible);
                // 自定义阴影（Custom 档）：NPC 半透明贴地阴影，在身体层之前画。
                if (OriginShadowRemover.ShouldDrawCustom)
                    Mir2OriginObjectLibrary.DrawCustomShadow(Mir2ObjectKind.NPC, _originModel, action, dir, FrameIndex,
                        DrawLocation.X, DrawLocation.Y, scale: Scale);
                drawnByCdn = Mir2OriginObjectLibrary.DrawAnchored(Mir2ObjectKind.NPC, _originModel, action, dir,
                                                                   FrameIndex, DrawLocation.X, DrawLocation.Y, DrawColour, scale: Scale);
                // 回退：当前动作帧未就绪时改画已就绪的待机帧，保证 NPC 始终可见（仍走 origin，非 .Lib）。
                if (!drawnByCdn)
                    drawnByCdn = Mir2OriginObjectLibrary.DrawAnchored(Mir2ObjectKind.NPC, _originModel,
                                                                      Mir2OriginObjectLibrary.ActionStand, dir, 0,
                                                                      DrawLocation.X, DrawLocation.Y, DrawColour, scale: Scale);

                // 鼠标命中框/血条定位用：必须与“模型实际绘制”用完全相同的参数（同 action / 同帧），否则命中框偏到模型旁。
                // 名字定位已改到 MapObject.DrawName 里相对脚底基准 DrawLocation 固定定位，不依赖此处。
                if (Mir2OriginObjectLibrary.TryGetDrawRect(Mir2ObjectKind.NPC, _originModel, action, dir, FrameIndex,
                        DrawLocation.X, DrawLocation.Y, out var nrect, Scale))
                {
                    DisplayRectangle = new Rectangle(nrect.X, nrect.Y, nrect.Width, nrect.Height);
                    DrawRectangleMarker(DisplayRectangle);
                    // 调试：1827/1910 资源已确认在 CDN 上存在（含版本目录与图集），此处记录实际绘制屏幕矩形与脚点，确认是否被推到屏幕外。
                    if ((_originModel == 1827 || _originModel == 1910) && !_npcDrawDiag.ContainsKey(_originModel))
                    {
                        _npcDrawDiag[_originModel] = 1;
                        CMain.SaveError($"[NPC1827诊断] model={_originModel} drawnByCdn={drawnByCdn} nrect=({nrect.X},{nrect.Y},{nrect.Width},{nrect.Height}) DrawLoc=({DrawLocation.X},{DrawLocation.Y}) Scale={Scale}");
                    }
                }
                // 调试：在脚底基准 DrawLocation 画红圈，核对模型是否偏移。
                DrawLocationMarker(DrawLocation);
            }

            // origin 没画出来时回落 .Lib 经典图集，保证 NPC 始终可见。
            // 不再用 IsPending 卡门：origin 请求若挂起（既不 404 也不完成）会永久挡住兜底而整只不显示；
            // 直接“origin 没画就落经典”，origin 真正就绪的那一帧 drawnByCdn 会先置 true 跳过此处（仅加载期可能短暂闪一下）。
            if (!drawnByCdn && BodyLibrary != null)
            {
                if (!_npcFallbackLogged.ContainsKey(_originModel))
                {
                    _npcFallbackLogged[_originModel] = 1;
                    bool missing = Mir2OriginObjectLibrary.IsMissing(Mir2ObjectKind.NPC, _originModel, action, dir)
                                || Mir2OriginObjectLibrary.IsMissing(Mir2ObjectKind.NPC, _originModel, Mir2OriginObjectLibrary.ActionStand, dir);
                    bool pending = Mir2OriginObjectLibrary.IsPending(Mir2ObjectKind.NPC, _originModel, action, dir)
                                || Mir2OriginObjectLibrary.IsPending(Mir2ObjectKind.NPC, _originModel, Mir2OriginObjectLibrary.ActionStand, dir);
                    CMain.SaveError($"[NPC兜底] 名={Name} model={_originModel} Image={Image} NPCsLen={Libraries.NPCs.Length} 落Flags={Image >= Libraries.NPCs.Length} missing={missing} pending={pending} DrawFrame={DrawFrame}");
                }
                BodyLibrary.Draw(DrawFrame, DrawLocation, DrawColour, false);
                drawnByCdn = true;
            }

            // 原始传奇头顶任务特效（effect 499 / model 10102）：完成待交时循环播放，
            // 锚点对齐 NPC 脚底并向上抬到名字上方；DrawAnchored 用 model 自身 stand(315,266) 定位。
            // 激活时不再画经典 .Lib 图标，两套标记互斥。
            if (_taskEffectActive && _taskEffectModel > 0)
            {
                // JS: addEntityEffect(npc, 499, 270, 120, -1, 0) → p.x=270, p.y=120，
                // NormalEffect.initDisplay 把帧的 stand(315,266) 对齐到 animation 原点，
                // animation 挂在 entity.display（原点=NPC 脚点）。所以特效 stand 点 = 脚点 + (270,120)，
                // 特效图案主体（在 stand 上方）因此落在 NPC 头顶。之前误用 (0,-96) 导致严重偏离。
                const int TaskEffectOffsetX = 270;
                const int TaskEffectOffsetY = 120;
                Mir2OriginObjectLibrary.DrawAnchored(
                    Mir2ObjectKind.Monster, _taskEffectModel, _taskEffectAction, _taskEffectDir, _taskEffectFrame,
                    DrawLocation.X + TaskEffectOffsetX, DrawLocation.Y + TaskEffectOffsetY, CommonColor.White);
                return;
            }
        }

        public override bool MouseOver(Point p)
        {
            // CDN 渲染的 NPC（_originModel>0）：图没（未就绪/缺失）直接不可点击；
            // 有图时用精灵实际绘制矩形精确命中（与 DrawAnchored 同公式，对齐显示像素）。
            if (_originModel > 0)
            {
                int action = Mir2OriginObjectLibrary.MapAction(CurrentAction);
                int dir = Mir2OriginObjectLibrary.GetDir(Mir2OriginObjectLibrary.NPCTotalDir, (int)Direction);
                if (Mir2OriginObjectLibrary.TryGetDrawRect(Mir2ObjectKind.NPC, _originModel, action, dir, FrameIndex,
                                                          DrawLocation.X, DrawLocation.Y, out KFramework.MonoGame.Rectangle krect, Scale)
                    && p.X >= krect.X && p.X < krect.X + krect.Width
                    && p.Y >= krect.Y && p.Y < krect.Y + krect.Height)
                    return true;
                // origin 未就绪/缺失（回落经典 .Lib）时，用经典图集做命中检测，保证可见即可点击。
                if (BodyLibrary != null)
                    return BodyLibrary.VisiblePixel(DrawFrame, p.Subtract(FinalDrawLocation), false);
                return false;
            }

            if (MapControl.MapLocation == CurrentLocation) return true;
            return BodyLibrary != null && BodyLibrary.VisiblePixel(DrawFrame, p.Subtract(FinalDrawLocation), false);
        }

        public override void DrawBehindEffects(bool effectsEnabled)
        {
        }

        public override void DrawEffects(bool effectsEnabled)
        {
            if (!effectsEnabled) return;

            if (BodyLibrary == null) return;

            if (DrawWingFrame > 0)
                BodyLibrary.DrawBlend(DrawWingFrame, DrawLocation, CommonColor.White, true);
        }

        public override void DrawName()
        {
            if (!Name.Contains("_"))
            {
                base.DrawName();
                return;
            }

            string[] splitName = Name.Split('_');

            // 名字中心 = 脚底 - NameYOffset（身体中段），多行以中心为基准上下排开。
            int nameCenterY = DrawLocation.Y - NameYOffset + (Dead ? 35 : 0);

            for (int s = 0; s < splitName.Length; s++)
            {
                CreateNPCLabel(splitName[s], s);
                TempLabel.Location = new Point(DrawLocation.X - TempLabel.Size.Width / 2, nameCenterY - TempLabel.Size.Height / 2 - (((splitName.Length - 1) * 10) / 2) + (s * 12));
                TempLabel.Draw();
            }
        }

        public void CreateNPCLabel(string word, int wordOrder)
        {
            TempLabel = null;
            var setForeColour = (wordOrder == 0 ? NameColour : CommonColor.White);
            for (int i = 0; i < LabelList.Count; i++)
            {
                if (LabelList[i].Text != word || LabelList[i].ForeColour != setForeColour) continue;
                TempLabel = LabelList[i];
                break;
            }

            if (TempLabel != null && !TempLabel.IsDisposed) return;

            TempLabel = new MirLabel
            {
                AutoSize = true,
                BackColour = CommonColor.Transparent,
                ForeColour = setForeColour,
                OutLine = true,
                OutLineColour = CommonColor.Black,
                Text = word,
            };

            TempLabel.Disposing += (o, e) => LabelList.Remove(TempLabel);
            LabelList.Add(TempLabel);
        }


        //Quests

        public void UpdateBestQuestIcon()
        {
            PClientQuestProgress quests = GetAvailableQuests(true).FirstOrDefault();
            QuestIcon bestIcon = QuestIcon.None;

            if (quests != null)
            {
                bestIcon = UserQuestModel.GetQuestIcon(quests);
            }

            QuestIcon = bestIcon;

            // 原始传奇头顶标记：只有"当前任务已完成待交(Taken && Completed) 且本 NPC 就是交付 NPC(tnpc)"
            // 才显示循环特效 499（JS: TaskData.mainTaskUpate → npc.setTask(true) → addEntityEffect(499)）。
            // 可接(NotAccepted)、进行中(Accepted) 都不显示。
            bool hasFinishQuest = User.CurrentQuests.Any(q =>
            {
                if (q == null || !q.Taken || !q.Completed || User.CompletedQuests.Contains(q.Id))
                {
                    return false;
                }
                ClientQuestInfoRunItem info = UserQuestModel.GetQuestInfo(q);
                return info != null && info.FinishNpcObjectID == ObjectID;
            });
            SetTaskEffect(hasFinishQuest);
        }

        /// <summary>开关 NPC 头顶任务循环特效（对齐原始传奇 setTask/inittask）。</summary>
        private void SetTaskEffect(bool active)
        {
            if (active == _taskEffectActive) return;
            _taskEffectActive = active;

            if (!active)
            {
                _taskEffectFrame = 0;
                return;
            }

            if (!ExcelTableMgr.TryGetEffect(TaskEffectId, out var effect))
            {
                _taskEffectActive = false;
                return;
            }
            _taskEffectModel = effect.model;
            _taskEffectAction = effect.action > 0 ? effect.action : 1;
            _taskEffectDir = effect.dir;
            _taskEffectIntval = effect.intval > 0 ? effect.intval : 100;
            _taskEffectFrame = 0;
            _taskEffectNextFrame = CMain.Time;

            if (_taskEffectModel > 0)
            {
                Mir2OriginObjectLibrary.Request(Mir2ObjectKind.Monster, _taskEffectModel, _taskEffectAction, _taskEffectDir,
                                                EResLoadPriority.Visible);
            }
        }

        /// <summary>推进头顶任务特效帧（循环播放，JS 里 addEntityEffect loop=-1）。</summary>
        private void ProcessTaskEffect()
        {
            if (!_taskEffectActive || _taskEffectModel <= 0) return;
            if (CMain.Time < _taskEffectNextFrame) return;

            if (!Mir2OriginObjectLibrary.TryGetFrameCount(Mir2ObjectKind.Monster, _taskEffectModel, _taskEffectAction, _taskEffectDir, out int count) || count <= 0)
            {
                _taskEffectNextFrame = CMain.Time + 100; // 资源未就绪，稍后重试
                return;
            }

            _taskEffectFrame = (_taskEffectFrame + 1) % count;
            _taskEffectNextFrame = CMain.Time + _taskEffectIntval;
            GameScene.Scene.MapControl.TextureValid = false;
        }

        public List<PClientQuestProgress> GetAvailableQuests(bool returnFirst = false)
        {
            List<PClientQuestProgress> quests = new List<PClientQuestProgress>();

            foreach (PClientQuestProgress q in User.CurrentQuests)
            {
                ClientQuestInfoRunItem info = UserQuestModel.GetQuestInfo(q);
                if (info == null || User.CompletedQuests.Contains(info.Index))
                {
                    continue;
                }

                // 原始传奇 NPC 同一个策划表会在多张地图摆放多个实例，ObjectID 随登录地图变化。
                // 必须优先按策划表 Index 绑定，否则已完成待交任务会在这里漏掉，面板显示“继续”，点不出奖励。
                bool isFinishNpc = info.FinishNpcIndex > 0 && ConfigIndex > 0
                    ? info.FinishNpcIndex == ConfigIndex
                    : info.FinishNpcObjectID == ObjectID;
                bool isStartNpc = info.StartNpcIndex > 0 && ConfigIndex > 0
                    ? info.StartNpcIndex == ConfigIndex
                    : info.StartNpcObjectID == ObjectID;

                if (isFinishNpc)
                {
                    quests.Add(q);
                }
                else if (isStartNpc && info.SameFinishNPC)
                {
                    quests.Add(q);

                    if (returnFirst) return quests;
                }
            }

            foreach (ClientQuestInfoRunItem q in Quests)
            {
                if (q == null || !CanAccept(q) || User.CompletedQuests.Contains(q.Index))
                {
                    continue;
                }
                if (quests.Exists(p => UserQuestModel.GetQuestInfo(p)?.Index == q.Index))
                {
                    continue;
                }

                // 待接取任务：由本地表构造协议对象，Id/QuestIndex 都用表 Index，供后续接取/查表用。
                var progress = new PClientQuestProgress
                {
                    Id = q.Index,
                    TableID = q.Index,
                    Taken = User.CurrentQuests.Contains(q.Index),
                    Completed = false
                };
                quests.Add(progress);

                if (returnFirst) return quests;
            }

            return quests;
        }

        public bool CanAccept(ClientQuestInfoRunItem quest)
        {
            if (quest.MinLevelNeeded > User.Level || quest.MaxLevelNeeded < User.Level)
                return false;

            if (!quest.ClassNeeded.HasFlag(RequiredClass.None))
            {
                switch (User.Class)
                {
                    case MirClass.Warrior:
                        if (!quest.ClassNeeded.HasFlag(RequiredClass.Warrior))
                            return false;
                        break;
                    case MirClass.Wizard:
                        if (!quest.ClassNeeded.HasFlag(RequiredClass.Wizard))
                            return false;
                        break;
                    case MirClass.Taoist:
                        if (!quest.ClassNeeded.HasFlag(RequiredClass.Taoist))
                            return false;
                        break;
                    case MirClass.Assassin:
                        if (!quest.ClassNeeded.HasFlag(RequiredClass.Assassin))
                            return false;
                        break;
                    case MirClass.Archer:
                        if (!quest.ClassNeeded.HasFlag(RequiredClass.Archer))
                            return false;
                        break;
                }
            }

            //check against active quest list
            return quest.QuestNeeded <= 0 || User.CompletedQuests.Contains(quest.QuestNeeded);
        }

    }
}