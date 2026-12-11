using System.Drawing;
using Server.MirDatabase;
using Server.MirEnvir;
using System.Text.RegularExpressions;
using Server.MirDatabase;

namespace Server.MirObjects
{
    public class NPCScript
    {
        protected static Envir Envir
        {
            get { return Envir.Main; }
        }

        protected static MessageQueue MessageQueue
        {
            get { return MessageQueue.Instance; }
        }

        public static NPCScript Get(int index)
        {
            return Envir.Scripts[index];
        }

        public static NPCScript GetOrAdd(uint loadedObjectID, string fileName, NPCScriptType type)
        {
            var script = Envir.Scripts.SingleOrDefault(x => x.Value.FileName.Equals(fileName, StringComparison.OrdinalIgnoreCase) && x.Value.LoadedObjectID == loadedObjectID).Value;

            if (script != null)
            {
                return script;
            }

            return new NPCScript(loadedObjectID, fileName, type);
        }

        public readonly int ScriptID;
        public readonly uint LoadedObjectID;
        public readonly NPCScriptType Type;
        public readonly string FileName;

        public const string
            MainKey = "[@MAIN]",
            BuyKey = "[@BUY]",
            SellKey = "[@SELL]",
            BuySellKey = "[@BUYSELL]",
            RepairKey = "[@REPAIR]",
            SRepairKey = "[@SREPAIR]",
            RefineKey = "[@REFINE]",
            RefineCheckKey = "[@REFINECHECK]",
            RefineCollectKey = "[@REFINECOLLECT]",
            ReplaceWedRingKey = "[@REPLACEWEDDINGRING]",
            BuyBackKey = "[@BUYBACK]",
            StorageKey = "[@STORAGE]",
            ConsignKey = "[@CONSIGN]",
            MarketKey = "[@MARKET]",
            CraftKey = "[@CRAFT]",

            GuildCreateKey = "[@CREATEGUILD]",
            RequestWarKey = "[@REQUESTWAR]",
            SendParcelKey = "[@SENDPARCEL]",
            CollectParcelKey = "[@COLLECTPARCEL]",
            AwakeningKey = "[@AWAKENING]",
            DisassembleKey = "[@DISASSEMBLE]",
            DowngradeKey = "[@DOWNGRADE]",
            ResetKey = "[@RESET]",
            PearlBuyKey = "[@PEARLBUY]",
            BuyUsedKey = "[@BUYUSED]",
            BuyNewKey = "[@BUYNEW]",
            BuySellNewKey = "[@BUYSELLNEW]",

            TradeKey = "[TRADE]",
            RecipeKey = "[RECIPE]",
            TypeKey = "[TYPES]",
            UsedTypeKey = "[USEDTYPES]",
            QuestKey = "[QUESTS]",
            SpeechKey = "[SPEECH]",
            GuildTerritoryKey = "[@GUILDTERRITORY]";


        public List<ItemType> Types = new List<ItemType>();
        public List<ItemType> UsedTypes = new List<ItemType>();
        public List<UserItem> Goods = new List<UserItem>();
        public List<RecipeInfo> CraftGoods = new List<RecipeInfo>();

        public List<NPCPage> NPCSections = new List<NPCPage>();
        public List<NPCPage> NPCPages = new List<NPCPage>();

        private NPCScript(uint loadedObjectID, string fileName, NPCScriptType type)
        {
            ScriptID = ++Envir.ScriptIndex;

            LoadedObjectID = loadedObjectID;
            FileName = fileName;
            Type = type;

            Load();

            Envir.Scripts.Add(ScriptID, this);
        }

        public void Load()
        {
            LoadInfo();
            LoadGoods();
        }

        public float PriceRate(PlayerObject player, bool baseRate = false)
        {
            var callingNPC = Envir.NPCs.SingleOrDefault(x => x.ObjectID == player.NPCObjectID);

            if (callingNPC == null)
            {
                return 1F;
            }

            if (callingNPC.Conq == null || baseRate)
            {
                return callingNPC.Info.Rate / 100F;
            }

            if (player.MyGuild != null && player.MyGuild.Guildindex == callingNPC.Conq.GuildInfo.Owner)
            {
                return callingNPC.Info.Rate / 100F;
            }
            else
            {
                return (((callingNPC.Info.Rate / 100F) * callingNPC.Conq.GuildInfo.NPCRate) + callingNPC.Info.Rate) / 100F;
            }
        }


        public void LoadInfo()
        {
            ClearInfo();

            // 内嵌配置的 NPC 没有脚本文件，直接跳过，避免刷 Script Not Found。
            if (string.IsNullOrEmpty(FileName)) return;

            if (!Directory.Exists(Settings.NPCPath)) return;

            string fileName = Path.Combine(Settings.NPCPath, FileName + ".txt");

            if (File.Exists(fileName))
            {
                List<string> lines = File.ReadAllLines(fileName).ToList();

                lines = ParseInsert(lines);
                lines = ParseInclude(lines);

                switch (Type)
                {
                    case NPCScriptType.Normal:
                    default:
                        ParseScript(lines);
                        break;
                    case NPCScriptType.AutoPlayer:
                    case NPCScriptType.AutoMonster:
                    case NPCScriptType.Robot:
                        ParseDefault(lines);
                        break;
                }
            }
            else
                MessageQueue.Enqueue(string.Format("Script Not Found: {0}", FileName));
        }
        public void ClearInfo()
        {
            Goods = new List<UserItem>();
            Types = new List<ItemType>();
            UsedTypes = new List<ItemType>();
            NPCPages = new List<NPCPage>();
            CraftGoods = new List<RecipeInfo>();

            if (Type == NPCScriptType.AutoPlayer)
            {
                Envir.CustomCommands.Clear();
            }
        }
        public void LoadGoods()
        {
            var loadedNPC = NPCObject.Get(LoadedObjectID);

            // 原始传奇内嵌配置 NPC（Index 复用旧表 1..840）不读旧的 Goods/*.msd 商店存档，
            // 否则会把旧表 NPC 的回购/寄售数据串到同名不同人的 NPC 上。
            if (loadedNPC?.Info?.OriginSettings != null) return;

            if (loadedNPC != null)
            {
                loadedNPC.UsedGoods.Clear();

                string path = Path.Combine(Settings.GoodsPath, loadedNPC.Info.Index.ToString() + ".msd");

                if (!File.Exists(path)) return;

                using (FileStream stream = File.OpenRead(path))
                {
                    using (BinaryReader reader = new BinaryReader(stream))
                    {
                        int version = reader.ReadInt32();
                        int count = version;
                        int customversion = Envir.LoadCustomVersion;
                        if (version == 9999)//the only real way to tell if the file was made before or after version code got added: assuming nobody had a config option to save more then 10000 sold items
                        {
                            version = reader.ReadInt32();
                            customversion = reader.ReadInt32();
                            count = reader.ReadInt32();
                        }
                        else
                            version = Envir.LoadVersion;

                        for (int k = 0; k < count; k++)
                        {
                            UserItem item = new UserItem(reader, version, customversion);
                            if (Envir.BindItem(item))
                                loadedNPC.UsedGoods.Add(item);
                        }
                    }
                }
            }
        }

        private void ParseDefault(List<string> lines)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (!lines[i].ToUpper().StartsWith("[@_")) continue;

                if (Type == NPCScriptType.AutoPlayer)
                {
                    if (lines[i].ToUpper().Contains("MAPCOORD"))
                    {
                        Regex regex = new Regex(@"\((.*?),([0-9]{1,3}),([0-9]{1,3})\)");
                        Match match = regex.Match(lines[i]);

                        if (!match.Success) continue;

                        Map map = Envir.MapList.FirstOrDefault(m => m.Info.FileName == match.Groups[1].Value);

                        if (map == null) continue;

                        Point point = new Point(Convert.ToInt16(match.Groups[2].Value), Convert.ToInt16(match.Groups[3].Value));

                        if (!map.Info.ActiveCoords.Contains(point))
                        {
                            map.Info.ActiveCoords.Add(point);
                        }
                    }

                    if (lines[i].ToUpper().Contains("CUSTOMCOMMAND"))
                    {
                        Regex regex = new Regex(@"\((.*?)\)");
                        Match match = regex.Match(lines[i]);

                        if (!match.Success) continue;

                        Envir.CustomCommands.Add(match.Groups[1].Value);
                    }
                }
                else if (Type == NPCScriptType.AutoMonster)
                {
                    MonsterInfoRunItem MobInfo;
                    if (lines[i].ToUpper().Contains("SPAWN"))
                    {
                        Regex regex = new Regex(@"\((.*?)\)");
                        Match match = regex.Match(lines[i]);

                        if (!match.Success) continue;
                        MobInfo = Envir.GetMonsterInfo(Convert.ToInt16(match.Groups[1].Value));
                        if (MobInfo == null) continue;
                        MobInfo.Info.HasSpawnScript = true;
                    }
                    if (lines[i].ToUpper().Contains("DIE"))
                    {
                        Regex regex = new Regex(@"\((.*?)\)");
                        Match match = regex.Match(lines[i]);

                        if (!match.Success) continue;
                        MobInfo = Envir.GetMonsterInfo(Convert.ToInt16(match.Groups[1].Value));
                        if (MobInfo == null) continue;
                        MobInfo.Info.HasDieScript = true;
                    }
                }
                else if (Type == NPCScriptType.Robot)
                {
                    if (lines[i].ToUpper().Contains("TIME"))
                    {
                        Robot.AddRobot(lines[i].ToUpper());
                    }
                }

                NPCPages.AddRange(ParsePages(lines, lines[i]));
            }
        }

        private void ParseScript(IList<string> lines)
        {
            NPCPages.AddRange(ParsePages(lines));

            ParseGoods(lines);
            ParseTypes(lines);
            ParseQuests(lines);
            ParseCrafting(lines);
            ParseSpeech(lines);
        }

        private List<string> ParseInsert(List<string> lines)
        {
            List<string> newLines = new List<string>();

            for (int i = 0; i < lines.Count; i++)
            {
                if (!lines[i].ToUpper().StartsWith("#INSERT")) continue;

                string[] split = lines[i].Split(' ');

                if (split.Length < 2) continue;

                string path = Path.Combine(Settings.EnvirPath, split[1].Substring(1, split[1].Length - 2));

                if (!File.Exists(path))
                    MessageQueue.Enqueue(string.Format("INSERT Script Not Found: {0}", path));
                else
                    newLines = File.ReadAllLines(path).ToList();

                lines.AddRange(newLines);
            }

            lines.RemoveAll(str => str.ToUpper().StartsWith("#INSERT"));

            return lines;
        }

        private List<string> ParseInclude(List<string> lines)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (!lines[i].ToUpper().StartsWith("#INCLUDE")) continue;

                string[] split = lines[i].Split(' ');

                string path = Path.Combine(Settings.EnvirPath, split[1].Substring(1, split[1].Length - 2));
                string page = ("[" + split[2] + "]").ToUpper();

                bool start = false, finish = false;

                var parsedLines = new List<string>();

                if (!File.Exists(path))
                {
                    MessageQueue.Enqueue(string.Format("INCLUDE Script Not Found: {0}", path));
                    return parsedLines;
                }

                IList<string> extLines = File.ReadAllLines(path);

                for (int j = 0; j < extLines.Count; j++)
                {
                    if (!extLines[j].ToUpper().StartsWith(page)) continue;

                    for (int x = j + 1; x < extLines.Count; x++)
                    {
                        if (extLines[x].Trim() == ("{"))
                        {
                            start = true;
                            continue;
                        }

                        if (extLines[x].Trim() == ("}"))
                        {
                            finish = true;
                            break;
                        }

                        parsedLines.Add(extLines[x]);
                    }
                }

                if (start && finish)
                {
                    lines.InsertRange(i + 1, parsedLines);
                    parsedLines.Clear();
                }
            }

            lines.RemoveAll(str => str.ToUpper().StartsWith("#INCLUDE"));

            return lines;
        }


        private List<NPCPage> ParsePages(IList<string> lines, string key = MainKey)
        {
            List<NPCPage> pages = new List<NPCPage>();
            List<string> buttons = new List<string>();

            NPCPage page = ParsePage(lines, key);
            pages.Add(page);

            buttons.AddRange(page.Buttons);

            for (int i = 0; i < buttons.Count; i++)
            {
                string section = buttons[i];

                bool match = pages.Any(t => t.Key.ToUpper() == section.ToUpper());

                if (match) continue;

                page = ParsePage(lines, section);
                buttons.AddRange(page.Buttons);

                pages.Add(page);
            }

            return pages;
        }

        private NPCPage ParsePage(IList<string> scriptLines, string sectionName)
        {
            bool nextPage = false, nextSection = false;

            List<string> lines = scriptLines.Where(x => !string.IsNullOrEmpty(x)).ToList();

            NPCPage Page = new NPCPage(sectionName);

            //Cleans arguments out of search page name
            string tempSectionName = Page.ArgumentParse(sectionName);

            //parse all individual pages in a script, defined by sectionName
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];

                if (line.StartsWith(";")) continue;

                if (!lines[i].ToUpper().StartsWith(tempSectionName.ToUpper())) continue;

                List<string> segmentLines = new List<string>();

                nextPage = false;

                //Found a page, now process that page and split it into segments
                for (int j = i + 1; j < lines.Count; j++)
                {
                    string nextLine = lines[j];

                    if (j < lines.Count - 1)
                        nextLine = lines[j + 1];
                    else
                        nextLine = "";

                    if (nextLine.StartsWith("[") && nextLine.EndsWith("]"))
                    {
                        nextPage = true;
                    }

                    else if (nextLine.StartsWith("#IF"))
                    {
                        nextSection = true;
                    }

                    if (nextSection || nextPage)
                    {
                    segmentLines.Add(lines[j]);

                        //end of segment, so need to parse it and put into the segment list within the page
                        if (segmentLines.Count > 0)
                        {
                            NPCSegment segment = ParseSegment(Page, segmentLines);

                            List<string> currentButtons = new List<string>();
                            currentButtons.AddRange(segment.Buttons);
                            currentButtons.AddRange(segment.ElseButtons);
                            currentButtons.AddRange(segment.GotoButtons);

                            Page.Buttons.AddRange(currentButtons);
                            Page.SegmentList.Add(segment);
                            segmentLines.Clear();

                            nextSection = false;
                        }

                        if (nextPage) break;

                        continue;
                    }

                    segmentLines.Add(lines[j]);
                }

                //bottom of script reached, add all lines found to new segment
                if (segmentLines.Count > 0)
                {
                    NPCSegment segment = ParseSegment(Page, segmentLines);

                    List<string> currentButtons = new List<string>();
                    currentButtons.AddRange(segment.Buttons);
                    currentButtons.AddRange(segment.ElseButtons);
                    currentButtons.AddRange(segment.GotoButtons);

                    Page.Buttons.AddRange(currentButtons);
                    Page.SegmentList.Add(segment);
                    segmentLines.Clear();
                }                

                return Page;
            }

            return Page;
        }

        private NPCSegment ParseSegment(NPCPage page, IEnumerable<string> scriptLines)
        {
            List<string>
                checks = new List<string>(),
                acts = new List<string>(),
                say = new List<string>(),
                buttons = new List<string>(),
                elseSay = new List<string>(),
                elseActs = new List<string>(),
                elseButtons = new List<string>(),
                gotoButtons = new List<string>();

            List<string> lines = scriptLines.ToList();
            List<string> currentSay = say, currentButtons = buttons;

            Regex regex = new Regex(@"<.*?/(\@.*?)>");

            for (int i = 0; i < lines.Count; i++)
            {
                if (string.IsNullOrEmpty(lines[i])) continue;

                if (lines[i].StartsWith(";")) continue;

                if (lines[i].StartsWith("#"))
                {
                    string[] action = lines[i].Remove(0, 1).ToUpper().Trim().Split(' ');
                    switch (action[0])
                    {
                        case "IF":
                            currentSay = checks;
                            currentButtons = null;
                            continue;
                        case "SAY":
                            currentSay = say;
                            currentButtons = buttons;
                            continue;
                        case "ACT":
                            currentSay = acts;
                            currentButtons = gotoButtons;
                            continue;
                        case "ELSESAY":
                            currentSay = elseSay;
                            currentButtons = elseButtons;
                            continue;
                        case "ELSEACT":
                            currentSay = elseActs;
                            currentButtons = gotoButtons;
                            continue;
                        default:
                            throw new NotImplementedException();
                    }
                }

                if (lines[i].StartsWith("[") && lines[i].EndsWith("]")) break;

                if (currentButtons != null)
                {
                    Match match = regex.Match(lines[i]);

                    while (match.Success)
                    {
                        string argu = match.Groups[1].Captures[0].Value;
                        argu = argu.Split('/')[0];

                        currentButtons.Add(string.Format("[{0}]", argu));
                        match = match.NextMatch();
                    }

                    //Check if line has a goto command
                    var parts = lines[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                    if (parts.Count() > 1)
                        switch (parts[0].ToUpper())
                        {
                            case "GOTO":
                            case "GROUPGOTO":
                                gotoButtons.Add(string.Format("[{0}]", parts[1].ToUpper()));
                                break;
                            case "TIMERECALL":
                            case "DELAYGOTO":
                            case "TIMERECALLGROUP":
                                if (parts.Length > 2)
                                    gotoButtons.Add(string.Format("[{0}]", parts[2].ToUpper()));
                                break;
                            case "ROLLDIE":
                            case "ROLLYUT":
                                buttons.Add(string.Format("[{0}]", parts[1].ToUpper()));
                                break;
                        }
                }

                currentSay.Add(lines[i].TrimEnd());
            }

            NPCSegment segment = new NPCSegment(page, say, buttons, elseSay, elseButtons, gotoButtons);

            for (int i = 0; i < checks.Count; i++)
                segment.ParseCheck(checks[i]);

            for (int i = 0; i < acts.Count; i++)
                segment.ParseAct(segment.ActList, acts[i]);

            for (int i = 0; i < elseActs.Count; i++)
                segment.ParseAct(segment.ElseActList, elseActs[i]);

            currentButtons = new List<string>();
            currentButtons.AddRange(buttons);
            currentButtons.AddRange(elseButtons);
            currentButtons.AddRange(gotoButtons);

            return segment;
        }

        private void ParseTypes(IList<string> lines)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (!lines[i].ToUpper().StartsWith(TypeKey)) continue;

                while (++i < lines.Count)
                {
                    if (String.IsNullOrEmpty(lines[i])) continue;

                    if (!int.TryParse(lines[i], out int index)) break;
                    Types.Add((ItemType)index);
                }
            }

            for (int i = 0; i < lines.Count; i++)
            {
                if (!lines[i].ToUpper().StartsWith(UsedTypeKey)) continue;

                while (++i < lines.Count)
                {
                    if (String.IsNullOrEmpty(lines[i])) continue;

                    if (!int.TryParse(lines[i], out int index)) break;
                    UsedTypes.Add((ItemType)index);
                }
            }
        }
        private void ParseGoods(IList<string> lines)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (!lines[i].ToUpper().StartsWith(TradeKey)) continue;

                while (++i < lines.Count)
                {
                    if (lines[i].StartsWith("[")) return;
                    if (String.IsNullOrEmpty(lines[i])) continue;

                    var data = lines[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                    ItemInfoRunItem info = Envir.GetItemInfo(data[0]);
                    if (info == null)
                        continue;

                    UserItem goods = Envir.CreateShopItem(info, (uint)i);

                    if (goods == null || Goods.Contains(goods))
                    {
                        MessageQueue.Enqueue(string.Format("Could not find Item: {0}, File: {1}", lines[i], FileName));
                        continue;
                    }

                    ushort count = 1;
                    if (data.Length == 2)
                        ushort.TryParse(data[1], out count);

                    goods.Count = count;

                    Goods.Add(goods);
                }
            }
        }
        private void ParseQuests(IList<string> lines)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (!lines[i].ToUpper().StartsWith(QuestKey)) continue;

                var loadedNPC = NPCObject.Get(LoadedObjectID);

                if (loadedNPC == null)
                {
                    return;
                }

                while (++i < lines.Count)
                {
                    if (lines[i].StartsWith("[")) return;
                    if (String.IsNullOrEmpty(lines[i])) continue;

                    int.TryParse(lines[i], out int index);

                    if (index == 0) continue;

                    // [Quests] 段每行一个任务索引，符号约定：
                    //   正数 -> 由本 NPC 发放（起始）：写入 QuestInfoRunItem.NpcObjectID（运行时）。
                    //   负数 -> 需在本 NPC 处交付（完成）：写入 QuestInfoRunItem.FinishNpcObjectID（运行时）。
                    QuestInfoRunItem info = Envir.GetQuestInfo(Math.Abs(index));

                    if (info == null) return;

                    if (index > 0)
                    {
                        // 运行时 ObjectID 只写 NpcObjectID；NpcIndex 始终是策划表 Index。
                        info.NpcObjectID = LoadedObjectID;
                        info.NpcInfo = loadedNPC.Info;
                    }
                    else
                        info.FinishNpcObjectID = LoadedObjectID;

                    if (loadedNPC.Quests.All(x => x != info))
                        loadedNPC.Quests.Add(info);

                }
            }
        }


        private void ParseSpeech(IList<string> lines)
        {
            var loadedNPC = NPCObject.Get(LoadedObjectID);

            if (loadedNPC == null)
            {
                return;
            }

            for (int i = 0; i < lines.Count; i++)
            {
                if (!lines[i].ToUpper().StartsWith(SpeechKey)) continue;

                while (++i < lines.Count)
                {
                    if (String.IsNullOrEmpty(lines[i])) continue;

                    var parts = lines[i].Split(' ');

                    if (parts.Length < 2 || !int.TryParse(parts[0], out int weight)) return;

                    loadedNPC.Speech.Add(new NPCSpeech { Weight = weight, Message = lines[i].Substring(parts[0].Length + 1) });
                }
            }
        }
        private void ParseCrafting(IList<string> lines)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (!lines[i].ToUpper().StartsWith(RecipeKey)) continue;

                while (++i < lines.Count)
                {
                    if (lines[i].StartsWith("[")) return;
                    if (String.IsNullOrEmpty(lines[i])) continue;

                    var data = lines[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                    ItemInfoRunItem info = Envir.GetItemInfo(data[0]);
                    if (info == null)
                        continue;

                    RecipeInfo recipe = Envir.RecipeInfoList.SingleOrDefault(x => x.MatchItem(info.Index));

                    if (recipe == null)
                    {
                        MessageQueue.Enqueue(string.Format("Could not find recipe: {0}, File: {1}", lines[i], FileName));
                        continue;
                    }

                    if (recipe.Ingredients.Count == 0)
                    {
                        MessageQueue.Enqueue(string.Format("Could not find ingredients: {0}, File: {1}", lines[i], FileName));
                        continue;
                    }

                    CraftGoods.Add(recipe);
                }
            }
        }

        public void Call(MonsterObject monster, string key)
        {
            key = key.ToUpper();

            for (int i = 0; i < NPCPages.Count; i++)
            {
                NPCPage page = NPCPages[i];
                if (!String.Equals(page.Key, key, StringComparison.CurrentCultureIgnoreCase)) continue;

                foreach (NPCSegment segment in page.SegmentList)
                {
                    if (page.BreakFromSegments)
                    {
                        page.BreakFromSegments = false;
                        break;
                    }

                    ProcessSegment(monster, page, segment);
                }
            }
        }
        public void Call(string key)
        {
            key = key.ToUpper();

            for (int i = 0; i < NPCPages.Count; i++)
            {
                NPCPage page = NPCPages[i];
                if (!String.Equals(page.Key, key, StringComparison.CurrentCultureIgnoreCase)) continue;

                foreach (NPCSegment segment in page.SegmentList)
                {
                    if (page.BreakFromSegments)
                    {
                        page.BreakFromSegments = false;
                        break;
                    }

                    ProcessSegment(page, segment);
                }
            }
        }
        public void Call(PlayerObject player, uint objectID, string key)
        {
            key = key.ToUpper();

            if (!player.NPCDelayed)
            {
                if (key != MainKey)
                {
                    if (player.NPCObjectID != objectID) return;

                    bool found = false;

                    foreach (NPCSegment segment in player.NPCPage.SegmentList)
                    {
                        if (!player.NPCSuccess.TryGetValue(segment, out bool result)) break; //no result for segment ?

                        if ((result ? segment.Buttons : segment.ElseButtons).Any(s => s.ToUpper() == key))
                        {
                            found = true;
                        }
                    }

                    // 原始传奇商店：点“购买”时 Response 故意抑制了 NPCResponse（客户端主对话框留在 Main），
                    // 但服务端 NPCPage 已推进到 BuySell 页。玩家关掉购买面板后再次点“购买”，
                    // 服务端当前页(BuySell)里没有 @BuySell 按钮，会被白名单拦截导致面板不再弹出。
                    // 这里对原始传奇商店的 BuySellKey 放行，允许重复打开商店（两端页状态不一致是设计如此）。
                    if (!found && string.Equals(key, BuySellKey, StringComparison.CurrentCultureIgnoreCase))
                    {
                        var buyNPC = NPCObject.Get(objectID);
                        if ((buyNPC?.Info?.OriginSettings?.StoreId ?? 0) > 0) found = true;
                    }

                    if (!found)
                    {
                        var npc = NPCObject.Get(objectID);
                        string npcName = npc?.Info?.GameName ?? npc?.Name ?? "Unknown";
                        MessageQueue.Enqueue(string.Format("Player: {0} was prevented access to NPC key: '{1}' on NPC: {2}", player.Name, key, npcName));
                        return;
                    }
                }
            }
            else
            {
                player.NPCDelayed = false;
            }

            if (key.StartsWith("[@@") && !player.NPCData.TryGetValue("NPCInputStr", out object _npcInputStr))
            {
                //send off packet to request input
                player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCRequestInput { NPCID = player.NPCObjectID, PageName = key });
                return;
            }

            bool matched = false;
            for (int i = 0; i < NPCPages.Count; i++)
            {
                NPCPage page = NPCPages[i];
                if (!String.Equals(page.Key, key, StringComparison.CurrentCultureIgnoreCase)) continue;
                matched = true;

                player.NPCSpeech = new List<string>();
                player.NPCSuccess.Clear();

                foreach (NPCSegment segment in page.SegmentList)
                {
                    if (page.BreakFromSegments)
                    {
                        page.BreakFromSegments = false;
                        break;
                    }

                    ProcessSegment(player, page, segment, objectID);
                }

                Response(player, page, objectID);
            }

            // 纯任务 NPC（如"被困的民兵"）没有对话脚本（FileName 为空、NPCPages 为空），
            // 点它本就不需要 NPC 对话文字。仅当该 NPC 对玩家确实有可接/可交任务时，
            // 才发一个空 NPCResponse 让客户端弹任务面板；否则什么都不做（无脚本无任务 = 无面板），
            // 更不会误伤有脚本 NPC 的正常对话（脚本页存在时 matched=true，走不到这里）。
            if (!matched && key == MainKey)
            {
                var questNPC = NPCObject.Get(objectID);
                bool hasQuest = questNPC != null && PlayerHasQuestAt(player, questNPC);
                if (hasQuest)
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCResponse { PageWritable = new List<string>(), OpenQuestPanel = TakeQuestPanelFlag(player) });
            }

            player.NPCData.Remove("NPCInputStr");
        }

        /// <summary>
        /// 该 NPC 对玩家是否有可接/可交任务（复刻客户端 NPCObject.GetAvailableQuests 的判定）：
        ///  - 可交：玩家进行中任务的交付 NPC 是这个 NPC（包括目标已达成待交的任务）；
        ///  - 可接：这个 NPC 关联的任务里有玩家可接（CanOffer）且未完成的。
        /// </summary>
        public static bool PlayerHasQuestAt(PlayerObject player, NPCObject npc)
        {
            // 可交：进行中任务的交付 NPC = 该 NPC。
            // 注意不能排除 progress.Completed —— 目标达成待交的任务正是要弹面板让玩家领奖的，
            // 只排除已领奖（CompletedQuests）的任务，与客户端 GetAvailableQuests 一致。
            foreach (var progress in player.CurrentQuests)
            {
                if (progress == null || progress.Info == null) continue;
                if (player.CompletedQuests.Contains(progress.Info.Index)) continue;

                var info = progress.Info;

                // 【关键】原始传奇任务必须优先按策划表 NPC Index（tnpc=起始NPC / fnpc=交付NPC）
                // 与 npc.Info.Index 比对，不能用 FinishNpcObjectID / NpcObjectID：
                //  - 这两个 ObjectID 是 ClientQuestInfo 上的全局单值，由 NPCObject.BindOriginQuests
                //    在每个摆放实例初始化时反复覆盖；
                //  - 同一个策划表 NPC（如"夏家店老板"10091）在比奇省/毒蛇山谷等多张地图各有实例，
                //    玩家点当前地图这个实例时，全局 ObjectID 已被最后一个实例改写，判定必然失败；
                //  - 因此先按策划表 Index 精确匹配，ObjectID 仅作为旧脚本/无 source 任务的兜底。
                if (npc.Info != null && !string.IsNullOrEmpty(info.source))
                {
                    if (info.tnpc > 0 && info.tnpc == npc.Info.Index) return true;
                    if (info.fnpc > 0 && info.fnpc == npc.Info.Index) return true;
                }

                if (info.FinishNpcObjectID == npc.ObjectID) return true;
                if (info.NpcObjectID == npc.ObjectID) return true;
            }

            // 可接：NPC 关联任务里可接的（等级/职业/前置任务/追踪条件都满足）
            if (npc.Quests != null)
            {
                foreach (var info in npc.Quests)
                {
                    if (info == null || player.CompletedQuests.Contains(info.Index)) continue;
                    if (!info.CanOffer(player)) continue;
                    if (!Envir.CheckOriginShowCondition(player, info.condition)) continue;
                    // 发放 NPC = 该 NPC 即为可接（客户端 GetAvailableQuests 只判 CanAccept，不看交付 NPC）。
                    // 不要求同 NPC 自交：任务19"解救民兵之二"发放=被困的民兵、交付=奋战的民兵，
                    // 点被困的民兵仍要能弹面板接取。
                    if (npc.Info != null && !string.IsNullOrEmpty(info.source) && info.fnpc > 0 && info.fnpc == npc.Info.Index) return true;
                    if (info.NpcObjectID == npc.ObjectID) return true;
                }
            }
            return false;
        }

        private void Response(PlayerObject player, NPCPage page, uint objectID)
        {
            // 原始传奇商店：点“购买”(@BuySell)时只弹商品列表，不把 NPC 面板换成 [@BuySell] 页
            // （那页内容是“买回/返回”，会覆盖掉主对话框的“购买/出售/离开”）。
            bool originStoreBuy = page.Key != null && page.Key.ToUpper() == BuySellKey;
            if (originStoreBuy)
            {
                var callingNPC = NPCObject.Get(player.NPCObjectID);
                originStoreBuy = callingNPC?.Info?.OriginSettings != null && callingNPC.Info.OriginSettings.StoreId > 0;
            }
            if (!originStoreBuy)
            {
                var packet = new global::Web_Mir2.Shared.Protocol.sc_NPCResponse
                {
                    PageWritable = player.NPCSpeech,
                    OpenQuestPanel = TakeQuestPanelFlag(player),
                };

                // 原始传奇 NpcDialog.showInfo：主对话页在正文下方渲染 npc.deliver 列表与 wayGet 行。
                // 功能页（商店/仓库等）不渲染，避免把传送列表带到别的页面上。
                bool isMainPage = page.Key != null && string.Equals(page.Key, MainKey, StringComparison.OrdinalIgnoreCase);
                if (isMainPage)
                {
                    var callingNPC = NPCObject.Get(objectID);
                    if (callingNPC?.Info != null)
                    {
                        packet.Deliver.AddRange(player.BuildOriginNpcDeliverEntries(callingNPC.Info));
                        packet.WayGetName = player.GetOriginNpcWayGetName(callingNPC.Info);
                    }
                }

                player.Enqueue(packet);
            }

            ProcessSpecial(player, page);
        }

        /// <summary>消费一次性「打开任务面板」标记（原始传奇 checknpcTaskDialog 的移植）。</summary>
        private static bool TakeQuestPanelFlag(PlayerObject player)
        {
            bool value = player.OpenQuestPanelOnNextNPCResponse;
            player.OpenQuestPanelOnNextNPCResponse = false;
            return value;
        }

        private void ProcessSegment(PlayerObject player, NPCPage page, NPCSegment segment, uint objectID)
        {
            player.NPCObjectID = objectID;
            player.NPCScriptID = ScriptID;
            player.NPCSuccess.Add(segment, segment.Check(player));
            player.NPCPage = page;
        }

        private void ProcessSegment(MonsterObject monster, NPCPage page, NPCSegment segment)
        {
            segment.Check(monster);
        }
        private void ProcessSegment(NPCPage page, NPCSegment segment)
        {
            segment.Check();
        }

        private void ProcessSpecial(PlayerObject player, NPCPage page)
        {
            List<UserItem> allGoods = new List<UserItem>();

            var key = page.Key.ToUpper();

            switch (key)
            {
                case BuyKey:
                case BuySellKey:
                    var sentGoods = new List<UserItem>(Goods);

                    for (int i = 0; i < Goods.Count; i++)
                        player.CheckItem(Goods[i]);

                    var storeNPC = NPCObject.Get(player.NPCObjectID);

                    if (Settings.GoodsOn)
                    {
                        if (storeNPC != null)
                        {
                            for (int i = 0; i < storeNPC.UsedGoods.Count; i++)
                                player.CheckItem(storeNPC.UsedGoods[i]);

                            sentGoods.AddRange(storeNPC.UsedGoods);
                        }
                    }

                    // 原始传奇商店：脚本无商品时，按 NPCInfo.OriginSettings.StoreId 从 4config.npcstore 生成商品
                    if (sentGoods.Count == 0 && storeNPC?.Info?.OriginSettings != null && storeNPC.Info.OriginSettings.StoreId > 0)
                    {
                        var originGoods = Envir.GetOriginStoreGoods(storeNPC.Info.OriginSettings.StoreId, player);
                        for (int i = 0; i < originGoods.Count; i++)
                            player.CheckItem(originGoods[i]);
                        sentGoods.AddRange(originGoods);
                    }

                    player.SendNPCGoods(sentGoods, PriceRate(player), PanelType.Buy, Settings.GoodsHideAddedStats);
                    break;
                case BuyNewKey:
                case BuySellNewKey:
                    sentGoods = new List<UserItem>(Goods);

                    for (int i = 0; i < Goods.Count; i++)
                        player.CheckItem(Goods[i]);

                    player.SendNPCGoods(sentGoods, PriceRate(player), PanelType.Buy, Settings.GoodsHideAddedStats);
                    break;
                case SellKey:
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCSell());
                    break;
                case RepairKey:
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCRepair { Rate = PriceRate(player) });
                    break;
                case SRepairKey:
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCSRepair { Rate = PriceRate(player) });
                    break;
                case CraftKey:
                    for (int i = 0; i < CraftGoods.Count; i++)
                        player.CheckItemInfo(CraftGoods[i].Item.Info);

                    player.SendNPCGoods((from x in CraftGoods where x.CanCraft(player) select x.Item).ToList(), PriceRate(player), PanelType.Craft);
                    break;
                case RefineKey:
                    if (player.Info.CurrentRefine != null)
                    {
                        player.ReceiveChat(LanguageMgr.Get("YouAreRefiningItem"), ChatType.System);
                        player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCRefine { Rate = (Settings.RefineCost), Refining = true });
                        break;
                    }
                    else
                        player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCRefine { Rate = (Settings.RefineCost), Refining = false });
                    break;
                case RefineCheckKey:
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCCheckRefine());
                    break;
                case RefineCollectKey:
                    player.CollectRefine();
                    break;
                case ReplaceWedRingKey:
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCReplaceWedRing { Rate = Settings.ReplaceWedRingCost });
                    break;
                case StorageKey:
                    player.ResetStorageUnlock();
                    player.SendStorage();
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCStorage());
                    break;
                case BuyBackKey:
                    {
                        if (Settings.GoodsOn)
                        {
                            var callingNPC = NPCObject.Get(player.NPCObjectID);

                            if (callingNPC != null)
                            {
                                if (!callingNPC.BuyBack.ContainsKey(player.Name)) callingNPC.BuyBack[player.Name] = new List<UserItem>();

                                for (int i = 0; i < callingNPC.BuyBack[player.Name].Count; i++)
                                {
                                    player.CheckItem(callingNPC.BuyBack[player.Name][i]);
                                }

                                player.SendNPCGoods(callingNPC.BuyBack[player.Name], PriceRate(player), PanelType.Buy);
                            }
                        }
                    }
                    break;
                case BuyUsedKey:
                    {
                        if (Settings.GoodsOn)
                        {
                            var callingNPC = NPCObject.Get(player.NPCObjectID);

                            if (callingNPC != null)
                            {
                                for (int i = 0; i < callingNPC.UsedGoods.Count; i++)
                                    player.CheckItem(callingNPC.UsedGoods[i]);

                                player.SendNPCGoods(callingNPC.UsedGoods, PriceRate(player), PanelType.BuySub, Settings.GoodsHideAddedStats);
                            }
                        }
                    }
                    break;
                case ConsignKey:
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCConsign());
                    break;
                case MarketKey:
                    player.UserMatch = false;
                    player.GetMarket(string.Empty, ItemType.Nothing);
                    break;
                case GuildCreateKey:
                    if (player.Info.Level < Settings.Guild_RequiredLevel)
                    {
                        player.ReceiveChat(LanguageMgr.Get("YouNeedLevelToCreateGuild", Settings.Guild_RequiredLevel), ChatType.System);
                    }
                    else if (player.MyGuild == null)
                    {
                        player.CanCreateGuild = true;
                        player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_GuildNameRequest());
                    }
                    else
                        player.ReceiveChat(LanguageMgr.Get("YouAreInGuild"), ChatType.System);
                    break;
                case RequestWarKey:
                    if (player.MyGuild != null)
                    {
                        if (player.MyGuildRank != player.MyGuild.Ranks[0])
                        {
                            player.ReceiveChat(LanguageMgr.Get("YouMustBeLeaderToRequestWar"), ChatType.System);
                            return;
                        }
                        player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_GuildRequestWar());
                    }
                    else
                    {
                        player.ReceiveChat(LanguageMgr.Get("NotInGuild"), ChatType.System);
                    }
                    break;
                case SendParcelKey:
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_MailSendRequest());
                    break;
                case CollectParcelKey:

                    sbyte result = 0;

                    if (player.GetMailAwaitingCollectionAmount() < 1)
                    {
                        result = -1;
                    }
                    else
                    {
                        foreach (var mail in player.Info.Mail)
                        {
                            if (mail.Parcel) mail.Collected = true;
                        }
                    }
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_ParcelCollected { Result = result });
                    player.GetMail();
                    break;
                case AwakeningKey:
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCAwakening());
                    break;
                case DisassembleKey:
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCDisassemble());
                    break;
                case DowngradeKey:
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCDowngrade());
                    break;
                case ResetKey:
                    player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_NPCReset());
                    break;
                case PearlBuyKey:
                    for (int i = 0; i < Goods.Count; i++)
                        player.CheckItem(Goods[i]);

                    global::Web_Mir2.Shared.Protocol.sc_NPCPearlGoods pearlPacket = new global::Web_Mir2.Shared.Protocol.sc_NPCPearlGoods { Rate = PriceRate(player), Type = (int)(PanelType.Buy) };
                    ProtoBatch.CopyUserItem(pearlPacket.List, Goods);
                    player.Enqueue(pearlPacket);
                    break;
                case GuildTerritoryKey:
                    player.GetGuildTerritories(0);
                    break;
            }
        }

        public void Buy(PlayerObject player, ulong index, ushort count)
        {
            UserItem goods = null;

            for (int i = 0; i < Goods.Count; i++)
            {
                if (Goods[i].UniqueID != index) continue;
                goods = Goods[i];
                break;
            }

            bool isUsed = false;
            bool isBuyBack = false;

            var callingNPC = NPCObject.Get(player.NPCObjectID);

            if (callingNPC != null)
            {
                if (goods == null)
                {
                    for (int i = 0; i < callingNPC.UsedGoods.Count; i++)
                    {
                        if (callingNPC.UsedGoods[i].UniqueID != index) continue;
                        goods = callingNPC.UsedGoods[i];
                        isUsed = true;
                        break;
                    }
                }

                if (goods == null)
                {
                    if (!callingNPC.BuyBack.ContainsKey(player.Name)) callingNPC.BuyBack[player.Name] = new List<UserItem>();
                    for (int i = 0; i < callingNPC.BuyBack[player.Name].Count; i++)
                    {
                        if (callingNPC.BuyBack[player.Name][i].UniqueID != index) continue;
                        goods = callingNPC.BuyBack[player.Name][i];
                        isBuyBack = true;
                        break;
                    }
                }
            }

            // 原始传奇商店商品：不在 Goods/UsedGoods/BuyBack 里，按 NPC 的 StoreId 重新生成并用 UniqueID 匹配
            if (goods == null && callingNPC?.Info?.OriginSettings != null && callingNPC.Info.OriginSettings.StoreId > 0)
            {
                // 必须传 player：box 类商品（如书店 115000）按玩家职业展开成真技能书，
                // 不传则生成宝箱占位物，UniqueID 虽匹配但 Info 错，购买后背包得到宝箱。
                var originGoods = Envir.GetOriginStoreGoods(callingNPC.Info.OriginSettings.StoreId, player);
                for (int i = 0; i < originGoods.Count; i++)
                {
                    if (originGoods[i].UniqueID != index) continue;
                    goods = originGoods[i];
                    break;
                }
            }

            if (goods == null || count == 0 || count > goods.Info.StackSize)
            {
                player.ReceiveOutputMessage("购买失败，该商品不存在或已下架。", OutputMessageType.Error);
                return;
            }

            if ((isBuyBack || isUsed) && count > goods.Count)
                count = goods.Count;
            else
                goods.Count = count;

            // 原始传奇商店价格：优先用 cost 解析出的 ShopPrice，否则回落 Info.Price
            uint unitPrice = goods.ShopPrice > 0 ? goods.ShopPrice : goods.Price();
            uint cost = (uint)(unitPrice * PriceRate(player)) * count;
            uint baseCost = (uint)(unitPrice * PriceRate(player, true)) * count;

            if (player.NPCPage.Key.ToUpper() == PearlBuyKey)//pearl currency
            {
                if (cost > player.Info.PearlCount) return;
            }
            else
            {
                switch (goods.ShopCurrencyType)
                {
                    case 1: // 元宝 Credit
                        if (cost > player.Info.Credit)
                        {
                            player.ReceiveOutputMessage("购买失败，元宝不足", OutputMessageType.Error);
                            return;
                        }
                        break;
                    case 2: // 传奇币 LegendCoin
                        if (cost > player.Info.LegendCoin)
                        {
                            player.ReceiveOutputMessage("购买失败，传奇币不足", OutputMessageType.Error);
                            return;
                        }
                        break;
                    default: // 金币
                        if (cost > player.Info.Gold)
                        {
                            player.ReceiveOutputMessage("购买失败，金币不足", OutputMessageType.Error);
                            return;
                        }
                        break;
                }
            }

            UserItem item = (isBuyBack || isUsed) ? goods : Envir.CreateFreshItem(goods.Info);
            item.Count = goods.Count;

            // 直接读原始传奇 1config.item：col33=1（获得时自动使用）+ col22="物品id#数量"。
            // 小飞鞋礼盒 8335 → "8015#100"：购买即展开，不把礼盒放进背包。价格和扣费仍按礼盒计算（上面已扣）。
            // 只走 col33+col22 这条（TryGetOriginAutoPurchaseRewards），药包这类礼包仍按普通物品进背包、右键使用。
            if (!isBuyBack && !isUsed && item.Info != null
                && Envir.TryGetOriginAutoPurchaseRewards(item.Info.Index, out List<(int ItemIndex, int Count)> originRewards))
            {
                List<UserItem> rewardItems = new List<UserItem>();
                foreach ((int rewardId, int rewardCount) in originRewards)
                {
                    ItemInfoRunItem rewardInfo = Envir.GetItemInfo(rewardId);
                    if (rewardInfo == null)
                    {
                        throw new InvalidOperationException($"[商店] 礼盒 {item.Info.Index} 的奖励物品 {rewardId} 不在物品表中");
                    }

                    UserItem rewardItem = Envir.CreateFreshItem(rewardInfo);
                    rewardItem.Count = (ushort)Math.Min(goods.Count * rewardCount, ushort.MaxValue);
                    rewardItems.Add(rewardItem);
                }
                foreach (UserItem rewardItem in rewardItems)
                {
                    if (!player.CanGainItem(rewardItem))
                    {
                        player.ReceiveOutputMessage("购买失败，背包空间不足，无法放入奖励物品。", OutputMessageType.Error);
                        return;
                    }
                }

                item = rewardItems[0];
                for (int i = 1; i < rewardItems.Count; i++)
                {
                    player.GainItem(rewardItems[i]);
                }
            }

            if (!player.CanGainItem(item))
            {
                player.ReceiveOutputMessage("购买失败，背包空间不足，无法放入物品。", OutputMessageType.Error);
                return;
            }

            if (player.NPCPage.Key.ToUpper() == PearlBuyKey)
            {
                player.IntelligentCreatureLosePearls((int)cost);
            }
            else
            {
                switch (goods.ShopCurrencyType)
                {
                    case 1: // 元宝
                        player.Info.Credit -= cost;
                        player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_LoseCredit { Credit = cost });
                        break;
                    case 2: // 传奇币
                        player.Info.LegendCoin -= cost;
                        player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_LoseLegendCoin { LegendCoin = cost });
                        break;
                    default: // 金币
                        player.Info.Gold -= cost;
                        player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_LoseGold { Gold = cost });
                        break;
                }

                if (callingNPC != null && callingNPC.Conq != null)
                {
                    callingNPC.Conq.GuildInfo.GoldStorage += (cost - baseCost);
                }
            }

            // 购买成功：先提示消耗“<红>消耗</红> 货币名 x数量”，“获得 xxx”由客户端 GainedItem 自动显示。
            // 珍珠购买不走三种货币，不提示消耗。Type 用 Normal 保证标签外的文字是白色。
            if (player.NPCPage.Key.ToUpper() != PearlBuyKey)
            {
                string currencyName;
                switch (goods.ShopCurrencyType)
                {
                    case 1: currencyName = "元宝"; break;
                    case 2: currencyName = "传奇币"; break;
                    default: currencyName = "金币"; break;
                }
                player.ReceiveOutputMessage($"<color={CommonColor.RedHex}>消耗</color> {currencyName} x{cost}", OutputMessageType.Normal);
            }

            player.GainItem(item);

            if (isUsed)
            {
                callingNPC.UsedGoods.Remove(goods); //If used or buyback will destroy whole stack instead of reducing to remaining quantity

                List<UserItem> newGoodsList = new List<UserItem>();
                newGoodsList.AddRange(Goods);
                newGoodsList.AddRange(callingNPC.UsedGoods);

                callingNPC.NeedSave = true;

                player.SendNPCGoods(newGoodsList, PriceRate(player), player.NPCPage.Key.ToUpper() == BuyUsedKey ? PanelType.BuySub : PanelType.Buy, Settings.GoodsHideAddedStats);
            }

            if (isBuyBack)
            {
                callingNPC.BuyBack[player.Name].Remove(goods); //If used or buyback will destroy whole stack instead of reducing to remaining quantity
                player.SendNPCGoods(callingNPC.BuyBack[player.Name], PriceRate(player), PanelType.Buy);
            }
        }
        public void Sell(PlayerObject player, UserItem item)
        {
            /* Handle Item Sale */
        }
        public void Craft(PlayerObject player, ulong index, ushort count, int[] slots)
        {
            global::Web_Mir2.Shared.Protocol.sc_CraftItem p = new global::Web_Mir2.Shared.Protocol.sc_CraftItem();

            RecipeInfo recipe = null;

            for (int i = 0; i < CraftGoods.Count; i++)
            {
                if (CraftGoods[i].Item.UniqueID != index) continue;
                recipe = CraftGoods[i];
                break;
            }

            UserItem goods = recipe.Item;

            if (goods == null || count == 0 || count > goods.Info.StackSize)
            {
                player.Enqueue(p);
                return;
            }

            if (player.Info.Gold < (recipe.Gold * count))
            {
                player.Enqueue(p);
                return;
            }

            bool hasItems = true;

            List<int> usedSlots = new List<int>();

            //Check Tools
            foreach (var tool in recipe.Tools)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    int slot = slots[i];

                    if (usedSlots.Contains(slot)) continue;

                    if (slot < 0 || slot > player.Info.Inventory.Length) continue;

                    UserItem item = player.Info.Inventory[slot];

                    if (item == null || item.Info != tool.Info) continue;

                    usedSlots.Add(slot);

                    if ((uint)Math.Floor(item.CurrentDura / 1000M) < count)
                    {
                        hasItems = false;
                        break;
                    }
                }

                if (!hasItems)
                {
                    break;
                }
            }

            //Check Ingredients
            foreach (var ingredient in recipe.Ingredients)
            {
                if (ingredient.Count * count > ingredient.Info.StackSize)
                {
                    player.Enqueue(p);
                    return;
                }

                ushort amount = (ushort)(ingredient.Count * count);

                for (int i = 0; i < slots.Length; i++)
                {
                    int slot = slots[i];

                    if (usedSlots.Contains(slot)) continue;

                    if (slot < 0 || slot > player.Info.Inventory.Length) continue;

                    UserItem item = player.Info.Inventory[slot];

                    if (item == null || item.Info != ingredient.Info) continue;

                    usedSlots.Add(slot);

                    if (ingredient.CurrentDura < ingredient.MaxDura && ingredient.CurrentDura > item.CurrentDura)
                    {
                        hasItems = false;
                        break;
                    }

                    if (amount > item.Count)
                    {
                        hasItems = false;
                        break;
                    }

                    amount = 0;
                    break;
                }

                if (amount > 0)
                {
                    hasItems = false;
                    break;
                }
            }

            if (!hasItems || usedSlots.Count != (recipe.Tools.Count + recipe.Ingredients.Count))
            {
                player.Enqueue(p);
                return;
            }

            if (count > (goods.Info.StackSize / goods.Count) || count < 1)
            {
                player.Enqueue(p);
                return;
            }

            UserItem craftedItem = Envir.CreateFreshItem(goods.Info);
            craftedItem.Count = (ushort)(goods.Count * count);

            if (!player.CanGainItem(craftedItem))
            {
                player.Enqueue(p);
                return;
            }

            List<int> usedSlots2 = new List<int>();

            //Use Tool Durability
            foreach (var tool in recipe.Tools)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    int slot = slots[i];

                    if (usedSlots2.Contains(slot)) continue;

                    if (slot < 0 || slot > player.Info.Inventory.Length) continue;

                    UserItem item = player.Info.Inventory[slot];

                    if (item == null || item.Info != tool.Info) continue;

                    usedSlots2.Add(slot);

                    player.DamageItem(item, (int)(count * 1000), true);

                    break;
                }
            }

            //Take Ingredients
            foreach (var ingredient in recipe.Ingredients)
            {
                ushort amount = (ushort)(ingredient.Count * count);

                for (int i = 0; i < slots.Length; i++)
                {
                    int slot = slots[i];

                    if (usedSlots2.Contains(slot)) continue;

                    if (slot < 0 || slot > player.Info.Inventory.Length) continue;

                    UserItem item = player.Info.Inventory[slot];

                    if (item == null || item.Info != ingredient.Info) continue;

                    usedSlots2.Add(slot);

                    if (item.Count > amount)
                    {
                        player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_DeleteItem { UniqueID = item.UniqueID, Count = amount });
                        player.Info.Inventory[slot].Count -= amount;
                        break;
                    }
                    else
                    {
                        player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_DeleteItem { UniqueID = item.UniqueID, Count = item.Count });
                        amount -= item.Count;
                        player.Info.Inventory[slot] = null;
                    }

                    break;
                }
            }

            //Take Gold
            player.Info.Gold -= (recipe.Gold * count);
            player.Enqueue(new global::Web_Mir2.Shared.Protocol.sc_LoseGold { Gold = (recipe.Gold * count) });

            if (Envir.Random.Next(100) >= recipe.Chance + player.Stats[Stat.CraftRatePercent])
            {
                player.ReceiveChat(LanguageMgr.Get("CraftingAttemptFailed"), ChatType.System);
            }
            else
            {
                //Give Item
                player.GainItem(craftedItem);
            }

            p.Success = true;
            player.Enqueue(p);
        }
    }

    public enum NPCScriptType
    {
        Normal,
        Called,
        AutoPlayer,
        AutoMonster,
        Robot
    }
}
