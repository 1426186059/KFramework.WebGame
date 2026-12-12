// partial 文件：Envir 配置表统一加载入口。
// LoadExcelConfig → LoadMyExcelConfig（我们自己的 ExcelConfig/*.json）
//                → LoadOriginMir2Configs（原始传奇 0config~5config 六个分片，先全加载再派生索引）
//                → PostLoadExcelConfig。只由运行时实例调用。
using Web_Mir2.Shared;
using Server.MirDatabase;
using Server.MirObjects;
using Shared.Helpers;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace Server.MirEnvir
{
    public partial class Envir
    {
        public bool LoadExcelConfig()
        {
            lock (LoadLock)
            {
                return LoadExcelConfigFromJson();
            }
        }


        // ===== 配置表从本地 JSON 加载（替代旧的 .db 二进制加载；不再从 Web 下载，避免依赖 5082 资源服务器） =====
        private bool LoadExcelConfigFromJson()
        {
            try
            {
                // 本地配置表目录：Web_Mir2.Server.Version/ExcelConfig/（ItemInfoRunItem/MonsterInfoRunItem/.../Meta 等 *.json）
                string baseDir = Settings.ExcelConfigPath;
                if (!Directory.Exists(baseDir))
                {
                    MessageQueue.Enqueue("从本地加载配置表失败：配置目录不存在 " + baseDir);
                    return false;
                }

                var meta = LoadConfig<ConfigMeta>(baseDir, "Meta.json");
                LoadVersion = meta.version;
                LoadCustomVersion = meta.customVersion;

                if (LoadVersion < MinVersion)
                {
                    MessageQueue.Enqueue(string.Format("Cannot load a database version {0}. Mininum supported is {1}.", LoadVersion, MinVersion));
                    return false;
                }
                else if (LoadVersion > Version)
                {
                    MessageQueue.Enqueue(string.Format("Cannot load a database version {0}. Maximum supported is {1}.", LoadVersion, Version));
                    return false;
                }

                // 两类配置分开加载：先我们自己的 ExcelConfig 表，再原始传奇 0~5config 分片。
                LoadMyExcelConfig(baseDir);
                LoadOriginMir2Configs(baseDir);

                PostLoadExcelConfig();
                return true;
            }
            catch (Exception ex)
            {
                MessageQueue.Enqueue("从本地加载配置表失败: " + ex.Message);
                return false;
            }
        }

        /// <summary>加载我们自己的 ExcelConfig/*.json 表（Item/Monster/NPC/Quest/Magic/Shop 等）。</summary>
        private void LoadMyExcelConfig(string baseDir)
        {
            // 分层：JSON 只反序列化到静态 Table（反序列化后只读，绝不回填），
            // 运行时数据/反向引用/解析结果全部放在 *RunItem 里，由 RunItem 构造函数建立。
            var mapConfigs = JsonTool.FromJson<List<MapInfoTable>>(
                NormalizeMapInfoJson(File.ReadAllText(Path.Combine(Settings.MapPath, "MapInfo_Fix.json"))), MapInfoJsonOptions) ?? new List<MapInfoTable>();
            MapInfoList = mapConfigs.Select(config => new MapInfoRunItem(config)).ToList();

            ItemInfoList = LoadConfigList<ItemInfoTable>(baseDir, "ItemInfo.json")
                .Select(config => new ItemInfoRunItem(config)).ToList();
            MonsterInfoList = LoadConfigList<MonsterInfoTable>(baseDir, "MonsterInfo.json")
                .Select(config => new MonsterInfoRunItem(config)).ToList();
            NPCInfoList = LoadConfigList<NPCInfoTable>(baseDir, "NPCInfo.json")
                .Select(config => new NPCInfoRunItem(config)).ToList();

            QuestInfoList = LoadConfigList<QuestInfoTable>(baseDir, "QuestInfo.json")
                .Select(config => new QuestInfoRunItem(config)).ToList();
            // JSON 只提供静态配置，运行数据由 QuestInfoRunItem.LoadInfo() 重建。
            foreach (var quest in QuestInfoList) quest.LoadInfo();

            DragonInfoRunItem = new DragonInfoRunItem(LoadConfig<DragonInfoTable>(baseDir, "DragonInfo.json"));
            // 技能表不再读 MagicInfo.json：由 LoadOriginMir2Configs 直接持有原始 5config.skill 记录。
            // 技能书映射也不再读 SkillBookInfo.json，改由 LoadOriginMir2Configs 从 1config.item + 2config.skills_condition 派生。

            if (LoadVersion >= 63)
                GameShopList = LoadConfigList<GameShopItemTable>(baseDir, "GameShopItem.json")
                    .Select(config => new GameShopItemRunItem(config)).ToList();
            if (LoadVersion >= 66)
                ConquestInfoList = LoadConfigList<ConquestInfoTable>(baseDir, "ConquestInfo.json")
                    .Select(config => new ConquestInfoRunItem(config)).ToList();
            if (LoadVersion > 67)
                RespawnTick = new RespawnTimerRunItem(LoadConfig<RespawnTimerTable>(baseDir, "RespawnTimer.json"));
        }

        /// <summary>
        /// 统一加载原始传奇全部静态配置（0config~5config），全部存进对应强类型字段，
        /// 使用方直接读字段，不再派生任何运行时索引字典。
        /// </summary>
        private void LoadOriginMir2Configs(string baseDir)
        {
            OriginConfig0 = null;
            OriginConfig1 = null;
            OriginConfig2 = null;
            OriginConfig3 = null;
            OriginConfig4 = null;
            OriginConfig5 = null;

            try
            {
                OriginConfig0 = LoadOriginConfig<OriginMir2Config0>(baseDir, 0, AppJsonContext.Default.OriginMir2Config0);
                OriginConfig1 = LoadOriginConfig<OriginMir2Config1>(baseDir, 1, AppJsonContext.Default.OriginMir2Config1);
                OriginConfig2 = LoadOriginConfig<OriginMir2Config2>(baseDir, 2, AppJsonContext.Default.OriginMir2Config2);
                OriginConfig3 = LoadOriginConfig<OriginMir2Config3>(baseDir, 3, AppJsonContext.Default.OriginMir2Config3);
                OriginConfig4 = LoadOriginConfig<OriginMir2Config4>(baseDir, 4, AppJsonContext.Default.OriginMir2Config4);
                OriginConfig5 = LoadOriginConfig<OriginMir2Config5>(baseDir, 5, AppJsonContext.Default.OriginMir2Config5);

                // 技能提示是运行时只读索引，直接从强类型字段派生，不回填配置表。
                SkillTips.Build(OriginConfig0, OriginConfig2, OriginConfig5);
                // 技能表：直接持有原始 5config.skill 记录（废弃 MagicInfo.json）。
                BuildMagicInfoListFromOrigin(OriginConfig5);
                // 技能书映射：物品 id → 技能/目标等级，直接从 1config.item + 2config.skills_condition 派生。
                SkillBookInfoRunItem.BuildIndex(OriginConfig1, OriginConfig2);

                // 奖励包的 items 串在这里解析一次；Rewards 是 DTO 的 [JsonIgnore] 派生字段，不属于 JSON 数据。
                if (OriginConfig2?.box != null)
                    foreach (var box in OriginConfig2.box.Values)
                        box.ParseRewards();

                int loadedShards = (OriginConfig0 == null ? 0 : 1) + (OriginConfig1 == null ? 0 : 1) +
                                   (OriginConfig2 == null ? 0 : 1) + (OriginConfig3 == null ? 0 : 1) +
                                   (OriginConfig4 == null ? 0 : 1) + (OriginConfig5 == null ? 0 : 1);
                MessageQueue.Enqueue($"[{InstanceTag}] 原始传奇配置表: {loadedShards}/6 分片 / 技能提示 {SkillTips.Count}");
            }
            catch (Exception ex)
            {
                MessageQueue.Enqueue("加载原始传奇配置表失败: " + ex.Message);
            }
        }

        /// <summary>加载单个分片根类并返回；文件不存在或解析失败只记日志，不影响其它分片。</summary>
        private T LoadOriginConfig<T>(string baseDir, int index, JsonTypeInfo<T> typeInfo) where T : class
        {
            string file = Directory.GetFiles(baseDir, index + "config*.json").FirstOrDefault();
            if (file == null)
            {
                MessageQueue.Enqueue($"原始传奇配置表未找到 {index}config*.json（ExcelConfig 目录）");
                return null;
            }
            return JsonTool.FromJson<T>(File.ReadAllText(file), typeInfo);
        }

        private void PostLoadExcelConfig()
        {
            for (int i = 0; i < ItemInfoList.Count; i++)
            {
                if (ItemInfoList[i] != null && ItemInfoList[i].RandomStatsId < Settings.RandomItemStatsList.Count)
                    ItemInfoList[i].RandomStats = Settings.RandomItemStatsList[ItemInfoList[i].RandomStatsId];
            }
            if (LoadVersion >= 63)
            {
                for (int i = 0; i < GameShopList.Count; i++)
                    Main.BindGameShop(GameShopList[i]);
            }
            Settings.LinkGuildCreationItems(ItemInfoList);
        }

        /// <summary>
        /// 判断玩家是否满足原始传奇 npcstore.showCondition（忠实复刻 Logic.checkCondition/checkACondition）。
        /// showCondition 是条件 id 列表（用 & 或 | 组合，原始传奇 splitCondition 按“或”分组、“与”组内）。
        /// 我们游戏没有 VIP/转生/充值等系统，这类条件一律判为不满足（普通玩家看不到高级商品，与原始传奇一致）。
        /// 支持：condType 1=等级≥ / 2=等级≤ / 34=等级区间 / 9=开服天数(按 Settings.OpenServerDate 计算，未配置则放行)。空条件视为满足。
        /// </summary>
        public bool CheckOriginShowCondition(PlayerObject player, string showCondition)
        {
            if (string.IsNullOrWhiteSpace(showCondition)) return true;
            var conditions = OriginConfig0?.conditions;
            if (conditions == null || conditions.Count == 0) return true; // 条件表没加载时不误伤，保持全显示

            // splitCondition：原始传奇按“&”拆组（组内“与”），这里简化为整体“与”+“|”“或”
            var idTokens = showCondition.Replace("&", "|").Split('|', StringSplitOptions.RemoveEmptyEntries);
            bool any = false;
            foreach (var token in idTokens)
            {
                if (!int.TryParse(token.Trim(), out int condId)) continue;
                if (!conditions.TryGetValue(condId.ToString(), out var cond) || cond == null) continue;

                bool ok = false;
                switch (cond.conditionType)
                {
                    case 1: // 等级 >= param
                        ok = player != null && player.Info.Level >= ParseFirstInt(cond.conditionParam, 0);
                        break;
                    case 2: // 等级 < param
                        ok = player != null && player.Info.Level < ParseFirstInt(cond.conditionParam, int.MaxValue);
                        break;
                    case 34: // 等级区间 param="min#max#..."（原始传奇 34 型：level<min 或 level>max 都不满足的写法各异，这里取 [min,max]）
                        {
                            var p = cond.conditionParam?.Split('#') ?? Array.Empty<string>();
                            int lo = p.Length > 0 ? ParseFirstInt(p[0], 0) : 0;
                            int hi = p.Length > 1 ? ParseFirstInt(p[1], int.MaxValue) : int.MaxValue;
                            ok = player != null && player.Info.Level >= lo && player.Info.Level <= hi;
                            break;
                        }
                    case 9: // 开服天数（如 90007=开服第7天）：按 Settings.OpenServerDate 真正计算
                        {
                            int needDay = ParseFirstInt(cond.conditionParam, 1);
                            if (string.IsNullOrWhiteSpace(Settings.OpenServerDate))
                            {
                                ok = true; // 未配置开服日期 → 不限制（视为开服已久）
                            }
                            else if (DateTime.TryParse(Settings.OpenServerDate, out var openDate))
                            {
                                // 开服当天记为第 1 天
                                int openDays = (DateTime.Today.Date - openDate.Date).Days + 1;
                                ok = openDays >= needDay;
                            }
                            else
                            {
                                ok = true; // 日期格式非法 → 不误伤，放行
                            }
                            break;
                        }
                    default:
                        // VIP/转生/开服天数/充值/拥有物品等我们没有的系统，判为不满足 → 过滤掉高级商品
                        ok = false;
                        break;
                }
                if (ok) { any = true; break; }
            }
            return any;
        }

        private static int ParseFirstInt(string text, int fallback)
            => int.TryParse(text, out int v) ? v : fallback;

        /// <summary>
        /// 按原始传奇 Logic.splitCondition/checkCondition 的严格语义判定条件串：
        /// “|”分组（任一组满足即通过）、“&amp;”组内全部满足。
        /// 用于展示类内容（如 NPC 传送点列表）：不满足只影响显示/置灰，不做静默过滤。
        /// </summary>
        public bool CheckOriginConditionStrict(PlayerObject player, string condition)
        {
            if (string.IsNullOrWhiteSpace(condition)) return true;
            var conditions = OriginConfig0?.conditions;
            if (conditions == null || conditions.Count == 0) return true; // 条件表没加载时不误伤

            foreach (string group in condition.Split('|', StringSplitOptions.RemoveEmptyEntries))
            {
                bool groupOk = true;
                foreach (string token in group.Split('&', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!int.TryParse(token.Trim(), out int condId)) continue;
                    if (!conditions.TryGetValue(condId.ToString(), out var cond) || cond == null) continue;
                    if (!CheckOriginConditionEntry(player, cond))
                    {
                        groupOk = false;
                        break;
                    }
                }
                if (groupOk) return true;
            }
            return false;
        }

        /// <summary>单个原始传奇条件（checkACondition）：不认识的类型一律判为不满足。</summary>
        private bool CheckOriginConditionEntry(PlayerObject player, OriginConditionTable cond)
        {
            switch (cond.conditionType)
            {
                case 1: // 等级 >= param
                    return player != null && player.Info.Level >= ParseFirstInt(cond.conditionParam, 0);
                case 2: // 等级 < param
                    return player != null && player.Info.Level < ParseFirstInt(cond.conditionParam, int.MaxValue);
                case 34: // 等级区间 param="min#max#..."
                    {
                        var p = cond.conditionParam?.Split('#') ?? Array.Empty<string>();
                        int lo = p.Length > 0 ? ParseFirstInt(p[0], 0) : 0;
                        int hi = p.Length > 1 ? ParseFirstInt(p[1], int.MaxValue) : int.MaxValue;
                        return player != null && player.Info.Level >= lo && player.Info.Level <= hi;
                    }
                case 9: // 开服天数 >= param（未配置开服日期视为放行）
                    {
                        int openDays = GetOriginOpenDays();
                        return openDays == 0 || openDays >= ParseFirstInt(cond.conditionParam, 1);
                    }
                case 10: // 开服天数 <= param
                    {
                        int openDays = GetOriginOpenDays();
                        return openDays == 0 || openDays <= ParseFirstInt(cond.conditionParam, int.MaxValue);
                    }
                case 72: // 性别 == param（0=男 1=女）
                    return player != null && (int)player.Gender == ParseFirstInt(cond.conditionParam, 0);
                default:
                    return false;
            }
        }

        /// <summary>开服天数（开服当天记为第 1 天）；未配置或格式非法返回 0 表示不限。</summary>
        private static int GetOriginOpenDays()
        {
            if (string.IsNullOrWhiteSpace(Settings.OpenServerDate)) return 0;
            if (!DateTime.TryParse(Settings.OpenServerDate, out var openDate)) return 0;
            return (DateTime.Today.Date - openDate.Date).Days + 1;
        }

        /// <summary>
        /// 按原始传奇 StoreId 生成可下发的商品列表。item 的 "物品id#数量" 按 Index 映射到我们 ItemInfo。
        /// 价格沿用我们 ItemInfo.Price（转换器已从 1config col22 映射），原版 cost 仅作参考未覆盖。
        /// </summary>
        public List<UserItem> GetOriginStoreGoods(int storeId, PlayerObject player = null)
        {
            var result = new List<UserItem>();
            if (OriginConfig4?.npcstore == null || !OriginConfig4.npcstore.TryGetValue(storeId, out var storeItems) || storeItems == null) return result;
            var list = storeItems.Values.OrderBy(x => x.id);

            foreach (var rec in list)
            {
                // 原始传奇 showCondition：玩家不满足条件则不显示（如修复油 8153 需 999 级）。
                // player 为 null（购买兜底查找）时不过滤，保证能按 UniqueID 找到已展示的商品。
                if (player != null && !CheckOriginShowCondition(player, rec.showCondition)) continue;

                if (string.IsNullOrEmpty(rec.item)) continue;
                var itemParts = rec.item.Split('#');
                if (!int.TryParse(itemParts[0], out int itemIndex)) continue;

                // 原始传奇商店条目渲染走 BoxUtil.getItemOrBox：物品 col21==2 且命中 box 时按玩家职业/性别
                // 展开成奖励包里的那一件（如 115000"技能书" → 11011/12011/13011 三职业各一本），
                // 展示为单个商品条目。不展开就会把"技能书"占位物（图标 712 宝箱）直接显示出来。
                if (player != null && OriginConfig2?.box != null && OriginConfig2.box.TryGetValue(itemIndex.ToString(), out var box) && box != null && box.Rewards.Count > 0)
                {
                    int career = (int)player.Class + 1;   // MirClass 0-based → box 1战/2法/3道
                    int sex = (int)player.Gender;         // 0=男 1=女（原版 gd.player.sex）
                    var picked = box.Rewards.FirstOrDefault(r =>
                        r.ItemId != 4 && r.ItemId != 1 && r.ItemId != 499 &&
                        (r.Career <= 0 || r.Career == career) &&
                        (r.Sex <= 0 || r.Sex == sex));
                    if (picked != null)
                    {
                        var rewardInfo = GetItemInfo(picked.ItemId);
                        if (rewardInfo != null)
                        {
                            UserItem rewardItem = CreateShopItem(rewardInfo, (ulong)(storeId * 100000L + rec.id));
                            rewardItem.Count = (ushort)Math.Min(Math.Max(1, picked.Count), ushort.MaxValue);
                            ApplyOriginStoreCost(rewardItem, rec.cost);
                            result.Add(rewardItem);
                            continue;
                        }
                    }
                    continue;
                }

                ItemInfoRunItem info = GetItemInfo(itemIndex);
                if (info == null) continue;

                UserItem item = CreateShopItem(info, (ulong)(storeId * 100000L + rec.id));
                if (itemParts.Length > 1 && int.TryParse(itemParts[1], out int count) && count > 0)
                    item.Count = (ushort)Math.Min(count, ushort.MaxValue);

                ApplyOriginStoreCost(item, rec.cost);

                result.Add(item);
            }

            return result;
        }

        // 原始传奇 cost = 货币物品id#价格。货币映射：1/499=金币(0)，6=元宝(1，价/100)，41=传奇币(2)。
        private static void ApplyOriginStoreCost(UserItem item, string cost)
        {
            var costParts = cost?.Split('#');
            if (costParts == null || costParts.Length < 2 ||
                !int.TryParse(costParts[0], out int currencyId) ||
                !int.TryParse(costParts[1], out int price)) return;

            switch (currencyId)
            {
                case 6: // 元宝，原始传奇单位是分
                    item.ShopCurrencyType = 1;
                    item.ShopPrice = (uint)Math.Max(0, price / 100);
                    break;
                case 41: // 传奇币
                    item.ShopCurrencyType = 2;
                    item.ShopPrice = (uint)Math.Max(0, price);
                    break;
                default: // 金币(1/499)及其它特殊货币，暂按金币显示与扣费
                    item.ShopCurrencyType = 0;
                    item.ShopPrice = (uint)Math.Max(0, price);
                    break;
            }
        }

        private T LoadConfig<T>(string baseDir, string fileName) where T : class
            => JsonTool.FromJson<T>(File.ReadAllText(Path.Combine(baseDir, fileName)), JsonTool.ConfigOptions);

        private List<T> LoadConfigList<T>(string baseDir, string fileName)
            => JsonTool.FromJson<List<T>>(File.ReadAllText(Path.Combine(baseDir, fileName)), JsonTool.ConfigOptions) ?? new List<T>();

        private sealed class ConfigMeta
        {
            public int version { get; set; }
            public int customVersion { get; set; }
        }

        // MapInfoRunItem 不再使用 ReferenceHandler.Preserve：SafeZoneInfo.Info 已用 [JsonIgnore] 排除，
        // 因此文件里不再出现 $id/$ref/$values 元数据（编辑器曾误把 $id 写成数字导致加载失败）。
        private static readonly JsonSerializerOptions MapInfoJsonOptions = new JsonSerializerOptions
        {
            TypeInfoResolver = new JsonConfigResolver(),
        };

        /// <summary>把旧的“引用信封”格式归一化为干净 JSON：递归删除 $id/$ref，并把 {"$values":[...]} 拆成数组。
        /// 这样旧的信封格式与新格式都能被无 Preserve 的 MapInfoJsonOptions 反序列化。</summary>
        private static string NormalizeMapInfoJson(string json)
        {
            JsonNode node = JsonNode.Parse(json);
            if (node == null) return json;
            JsonNode normalized = NormalizeNode(node);
            return normalized.ToJsonString();
        }

        private static JsonNode NormalizeNode(JsonNode node)
        {
            // 重建新树（不就地改），避免把已挂父节点的节点重复挂到新父节点抛出 "already has a parent"。
            if (node is JsonObject obj)
            {
                if (obj["$values"] is JsonArray vals) return NormalizeNode(vals);
                var result = new JsonObject();
                foreach (var p in obj)
                {
                    if (p.Key == "$id" || p.Key == "$ref") continue;
                    result[p.Key] = NormalizeNode(p.Value);
                }
                return result;
            }
            if (node is JsonArray arr)
            {
                var result = new JsonArray();
                foreach (var item in arr) result.Add(NormalizeNode(item));
                return result;
            }
            return node.DeepClone();
        }

    }
}
