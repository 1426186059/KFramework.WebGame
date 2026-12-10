using KFramework.MonoGame;

public static partial class ExcelTableMgr
{
    //Crystal 移植过来的配置表
    public static List<ItemInfoTable> _items;
    public static Dictionary<int, ItemInfoTable> _itemsByIndex;
    public static List<MonsterInfoTable> _monsters;
    public static Dictionary<int, MonsterInfoTable> _monstersByImage;
    public static Dictionary<int, MonsterInfoTable> _monstersByIndex;
    private static Dictionary<int, QuestInfoTable> _questsByIndex;
    private static Dictionary<int, NPCInfoTable> _npcsByIndex;
    private static Dictionary<int, GuildBuffInfo> _guildBuffsByIndex;
    public static GuildBaseTable GuildBase { get; private set; }
    public static IReadOnlyList<GuildLevelTable> GuildLevels { get; private set; }
    public static IReadOnlyCollection<GuildBuffInfo> AllGuildBuffs { get { return _guildBuffsByIndex?.Values; } }
    public static Dictionary<int, StatConfigTable> StatConfigs { get; private set; }


    // ── 原始传奇 预加载的 config 分片 ──
    // 0config / 2config / 5config：直接整文件反序列化为 DTO，避免逐条二次解析
    public static OriginMir2Config0 _config0;
    public static OriginMir2Config2 _config2;
    public static OriginMir2Config5 _config5;   // 5config.effect：数据驱动施法特效

    /// <summary>任务表是否已加载。</summary>
    public static bool QuestsReady { get { return _questsByIndex != null; } }

    /// <summary>NPC 表是否已加载。</summary>
    public static bool NPCsReady { get { return _npcsByIndex != null; } }





    public static IReadOnlyCollection<QuestInfoTable> AllQuests { get { return _questsByIndex?.Values; } }
    public static IReadOnlyCollection<NPCInfoTable> AllNPCs { get { return _npcsByIndex?.Values; } }


    /// <summary>与 LoadItemsAsync / LoadMonstersAsync 一起，在 InitializeAsync 中加载任务表和 NPC 表。</summary>
    internal static async System.Threading.Tasks.Task LoadQuestsAndNPCsAsync(System.Threading.CancellationToken ct)
    {
        await LoadQuestsAsync(ct).ConfigureAwait(false);
        await LoadNPCsAsync(ct).ConfigureAwait(false);
    }

    private static async System.Threading.Tasks.Task LoadQuestsAsync(System.Threading.CancellationToken ct)
    {
        if (_questsByIndex != null) return;
        try
        {
            byte[] bytes = await Mir2OriginResource.GetBytesAsync("MyRes/ExcelConfig/QuestInfo.json", EResLoadPriority.User, ct).ConfigureAwait(false);
            if (bytes == null || bytes.Length == 0)
            {
                PrintTool.LogError("[ExcelTableMgr] QuestInfo.json 为空");
                return;
            }
            var json = System.Text.Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
            var list = JsonTool.FromJson<List<QuestInfoTable>>(
                json, AppJsonContext.Default.QuestInfoTableList);
            var byIndex = new Dictionary<int, QuestInfoTable>(list?.Count ?? 0);
            if (list != null)
            {
                foreach (var q in list)
                {
                    if (q != null && !byIndex.ContainsKey(q.Index))
                    {
                        byIndex[q.Index] = q;
                    }
                }
            }
            _questsByIndex = byIndex;
            PrintTool.Log($"[ExcelTableMgr] QuestInfoTable 加载完成 {byIndex.Count} 项");
        }
        catch (System.Exception ex)
        {
            PrintTool.LogError($"[ExcelTableMgr] QuestInfoTable 加载失败：{ex}");
        }
    }

    private static async System.Threading.Tasks.Task LoadNPCsAsync(System.Threading.CancellationToken ct)
    {
        if (_npcsByIndex != null) return;
        try
        {
            byte[] bytes = await Mir2OriginResource.GetBytesAsync("MyRes/ExcelConfig/NPCInfo.json", EResLoadPriority.User, ct).ConfigureAwait(false);
            if (bytes == null || bytes.Length == 0)
            {
                PrintTool.LogError("[ExcelTableMgr] NPCInfo.json 为空");
                return;
            }
            // NPCInfo.json 带 UTF-8 BOM，Encoding.UTF8.GetString 会保留 \uFEFF 导致 JsonSerializer 抛 0xEF 异常
            var json = System.Text.Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
            var list = JsonTool.FromJson<List<NPCInfoTable>>(
                json, AppJsonContext.Default.NPCInfoTableList);
            var byIndex = new Dictionary<int, NPCInfoTable>(list?.Count ?? 0);
            if (list != null)
            {
                foreach (var n in list)
                {
                    if (n != null && !byIndex.ContainsKey(n.Index))
                    {
                        byIndex[n.Index] = n;
                    }
                }
            }
            _npcsByIndex = byIndex;
            PrintTool.Log($"[ExcelTableMgr] NPCInfoTable 加载完成 {byIndex.Count} 项");
        }
        catch (System.Exception ex)
        {
            PrintTool.LogError($"[ExcelTableMgr] NPCInfoTable 加载失败：{ex}");
        }
    }

    private static async System.Threading.Tasks.Task LoadGuildTablesAsync(System.Threading.CancellationToken ct)
    {
        try
        {
            byte[] baseBytes = await Mir2OriginResource.GetBytesAsync("MyRes/ExcelConfig/GuildBase.json", EResLoadPriority.User, ct).ConfigureAwait(false);
            if (baseBytes != null && baseBytes.Length > 0)
            {
                string json = System.Text.Encoding.UTF8.GetString(baseBytes).TrimStart('\uFEFF');
                GuildBase = JsonTool.FromJson<GuildBaseTable>(json, AppJsonContext.Default.GuildBaseTable);
            }

            byte[] levelBytes = await Mir2OriginResource.GetBytesAsync("MyRes/ExcelConfig/GuildLevel.json", EResLoadPriority.User, ct).ConfigureAwait(false);
            if (levelBytes != null && levelBytes.Length > 0)
            {
                string json = System.Text.Encoding.UTF8.GetString(levelBytes).TrimStart('\uFEFF');
                var list = JsonTool.FromJson<List<GuildLevelTable>>(json, AppJsonContext.Default.GuildLevelTableList);
                GuildLevels = list == null ? new List<GuildLevelTable>() : list.OrderBy(x => x.Level).ToList();
            }

            byte[] buffBytes = await Mir2OriginResource.GetBytesAsync("MyRes/ExcelConfig/GuildBuff.json", EResLoadPriority.User, ct).ConfigureAwait(false);
            if (buffBytes != null && buffBytes.Length > 0)
            {
                string json = System.Text.Encoding.UTF8.GetString(buffBytes).TrimStart('\uFEFF');
                var list = JsonTool.FromJson<List<GuildBuffTable>>(json, AppJsonContext.Default.GuildBuffTableList);
                var byIndex = new Dictionary<int, GuildBuffInfo>();
                if (list != null)
                {
                    foreach (var table in list)
                    {
                        if (table == null || byIndex.ContainsKey(table.Id)) continue;
                        GuildBuffInfo info = GuildBuffInfo.FromTable(table);
                        if (info != null) byIndex[table.Id] = info;
                    }
                }
                _guildBuffsByIndex = byIndex;
                PrintTool.Log($"[ExcelTableMgr] GuildBuff 加载完成 {byIndex.Count} 项");
            }
        }
        catch (System.Exception ex)
        {
            PrintTool.LogError($"[ExcelTableMgr] 公会配置表加载失败：{ex}");
        }
    }

    private static async System.Threading.Tasks.Task LoadStatConfigsAsync(System.Threading.CancellationToken ct)
    {
        try
        {
            byte[] bytes = await Mir2OriginResource.GetBytesAsync("MyRes/ExcelConfig/StatConfigTable.json", EResLoadPriority.User, ct).ConfigureAwait(false);
            if (bytes == null || bytes.Length == 0) return;
            string json = System.Text.Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
            StatConfigs = JsonTool.FromJson<Dictionary<int, StatConfigTable>>(json, AppJsonContext.Default.StatConfigDictionary);
            PrintTool.Log($"[ExcelTableMgr] StatConfigTable 加载完成 {StatConfigs?.Count ?? 0} 项");
        }
        catch (System.Exception ex)
        {
            PrintTool.LogError($"[ExcelTableMgr] StatConfigTable 加载失败：{ex}");
        }
    }

    public static bool TryGetStatConfig(Stat stat, out StatConfigTable info)
    {
        info = null;
        return StatConfigs != null && StatConfigs.TryGetValue((int)stat, out info) && info != null;
    }

    public static bool TryGetGuildBuff(int id, out GuildBuffInfo buff)
    {
        buff = null;
        return _guildBuffsByIndex != null && _guildBuffsByIndex.TryGetValue(id, out buff) && buff != null;
    }
    public static bool TryGetQuest(int index, out QuestInfoTable quest)
    {
        quest = null;
        return _questsByIndex != null && _questsByIndex.TryGetValue(index, out quest) && quest != null;
    }

    public static bool TryGetNPC(int index, out NPCInfoTable npc)
    {
        npc = null;
        return _npcsByIndex != null && _npcsByIndex.TryGetValue(index, out npc) && npc != null;
    }


    // ── 已加载的表（直接从 config DTO 派生，无需在 InitializeAsync 里单独赋值）──
    // Maps：从 0config.map（ExcelConfig.OriginMapTable，string 键，字段名与原表一致）转成
    // 客户端 MapTable（int 键，地图逻辑沿用）。服务端 DTO 的 img/data 是 JsonElement（数字/字符串混用），
    // 这里按 int 解析；解析失败保留 0，不静默吞异常——地图表数值异常应能后续定位。
    private static Dictionary<int, MapTable> _mapsCache;
    public static Dictionary<int, MapTable> Maps
    {
        get
        {
            if (_mapsCache != null) return _mapsCache;
            var result = new Dictionary<int, MapTable>();
            if (_config0?.map != null)
            {
                foreach (var kv in _config0.map)
                {
                    if (!int.TryParse(kv.Key, out int mapId)) continue;
                    if (kv.Value == null) continue;
                    result[mapId] = new MapTable
                    {
                        id = kv.Value.id,
                        name = kv.Value.name,
                        img = JsonElementToInt(kv.Value.img),
                        data = JsonElementToInt(kv.Value.data),
                        width = kv.Value.width,
                        height = kv.Value.height,
                        cls = kv.Value.cls,
                        condition = kv.Value.condition,
                        showText = kv.Value.showText,
                        safe = kv.Value.safe,
                        homeXY = kv.Value.homeXY,
                        deathDrop = kv.Value.deathDrop
                    };
                }
            }
            _mapsCache = result;
            return result;
        }
    }

    private static int JsonElementToInt(System.Text.Json.JsonElement el)
    {
        if (el.ValueKind == System.Text.Json.JsonValueKind.Number) return el.GetInt32();
        if (el.ValueKind == System.Text.Json.JsonValueKind.String && int.TryParse(el.GetString(), out int v)) return v;
        return 0;
    }
    // 模型枢轴/帧间隔/方向数/动作清单等查询见 partial 类 ExcelTableMgr.Func.cs（按 model+action 二维查询，
    // 不再用 (long)model*1000+action 一维 long 键 hack）。
    public static bool IsReady
    {
        get
        {
            return _config0 != null && _config2 != null;
        }
    }
    
    public static List<ItemInfoTable> Items
    {
        get { return _items ?? new List<ItemInfoTable>(); }
    }

    public static bool ItemsReady
    {
        get { return _items != null; }
    }
        
    public static List<MonsterInfoTable> Monsters
    {
        get { return _monsters ?? new List<MonsterInfoTable>(); }
    }
    public static bool MonstersReady
    {
        get { return _monsters != null; }
    }

    // 各表的调用方法按功能拆到 partial：ExcelTableMgr.物品表.cs / .怪物表.cs / .模型表.cs / .技能表.cs / .特效表.cs。

    /// <summary>
    /// 现阶段所有配置表统一在此串行加载完成，保证进游戏前全部就绪、结果确定。
    /// 1) config 分片（0=map，2=modelInfo，5=effect），整文件反序列化为 DTO，分片只下载一次；
    /// 2) 物品表 ItemInfo.json；
    /// 全程走源生成 + JsonTool，AOT 安全。失败仅记录日志，不抛出——配置表不是进游戏的硬前置。
    /// </summary>
    public static async Task InitializeAsync(CancellationToken ct = default)
    {
        try
        {
            if (!IsReady)
            {
                PrintTool.Log("[ExcelTableMgr] Start initializing");
                // 1) 预加载 config 分片（0=map，2=modelInfo，5=effect 特效）
                await PreLoadShardsAsync(new[] { 0, 2, 5 }, ct).ConfigureAwait(false);

                PrintTool.Log("[ExcelTableMgr] 配置表预加载完成");

                PrintTool.Log("[ExcelTableMgr] IsReady True");
            }
            // 2) 物品表独立加载（不并入 IsReady：config 已就绪后再次调用仍会补拉物品表）
            await LoadItemsAsync(ct).ConfigureAwait(false);
            // 3) 怪物表独立加载（含原始传奇 walk/attack/die audio，按 Image 建索引）
            await LoadMonstersAsync(ct).ConfigureAwait(false);
            // 4) 任务表 / NPC 表：服务端改为只下发配置 ID，客户端必须本地加载后按 ID 重建。
            await LoadQuestsAndNPCsAsync(ct).ConfigureAwait(false);
            await LoadGuildTablesAsync(ct).ConfigureAwait(false);
            await LoadStatConfigsAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            PrintTool.LogError($"[ExcelTableMgr] 配置表加载失败：{ex}");
        }
    }

    /// <summary>从本地资源服务器加载 MyRes/ExcelConfig/ItemInfo.json（12594 项物品）。
    /// 走源生成 JsonTool，AOT 安全。失败仅记录日志，不抛出。</summary>
    private static async Task LoadItemsAsync(CancellationToken ct)
    {
        if (_items != null) return;
        try
        {
            PrintTool.Log("[ExcelTableMgr] 开始加载 ItemInfo.json");
            byte[] bytes = await Mir2OriginResource.GetBytesAsync("MyRes/ExcelConfig/ItemInfo.json", EResLoadPriority.User, ct).ConfigureAwait(false);
            if (bytes == null || bytes.Length == 0)
            {
                PrintTool.Log("[ExcelTableMgr] ItemInfo.json 为空（检查 127.0.0.1:5080/MyRes/ExcelConfig/）");
                return;
            }
            _items = JsonTool.FromJson<List<ItemInfoTable>>(
                System.Text.Encoding.UTF8.GetString(bytes),
                AppJsonContext.Default.ItemInfoTableList);
            // 建 Index → ItemInfoTable 索引：补全协议截断字段与 OriginModel 外观模型号
            var byIdx = new Dictionary<int, ItemInfoTable>(_items?.Count ?? 0);
            if (_items != null)
                foreach (var it in _items)
                    if (it != null && it.Index > 0 && !byIdx.ContainsKey(it.Index))
                        byIdx[it.Index] = it;
            _itemsByIndex = byIdx;
            PrintTool.Log($"[ExcelTableMgr] ItemInfoTable 加载完成 {(_items?.Count ?? 0)} 项，索引 {byIdx.Count} 条");
        }
        catch (Exception ex)
        {
            PrintTool.LogError($"[ExcelTableMgr] ItemInfoTable 加载失败：{ex}");
        }
    }

    /// <summary>从本地资源服务器加载 MyRes/ExcelConfig/MonsterInfo.json（2773 项怪物，含原始传奇音效 id）。
    /// 按 Image 建索引，供 MonsterObject 取 walk/attack/die audio。失败仅记录日志，不抛出。</summary>
    private static async Task LoadMonstersAsync(CancellationToken ct)
    {
        if (_monsters != null) return;
        try
        {
            PrintTool.Log("[ExcelTableMgr] 开始加载 MonsterInfo.json");
            byte[] bytes = await Mir2OriginResource.GetBytesAsync("MyRes/ExcelConfig/MonsterInfo.json", EResLoadPriority.User, ct).ConfigureAwait(false);
            if (bytes == null || bytes.Length == 0)
            {
                PrintTool.Log("[ExcelTableMgr] MonsterInfo.json 为空（检查 127.0.0.1:5080/MyRes/ExcelConfig/）");
                return;
            }
            _monsters = JsonTool.FromJson<List<MonsterInfoTable>>(
                System.Text.Encoding.UTF8.GetString(bytes),
                AppJsonContext.Default.MonsterInfoList);
            var byImage = new Dictionary<int, MonsterInfoTable>(_monsters?.Count ?? 0);
            var byIndex = new Dictionary<int, MonsterInfoTable>(_monsters?.Count ?? 0);
            if (_monsters != null)
            {
                foreach (var m in _monsters)
                {
                    if (m == null)
                    {
                        continue;
                    }
                    if (m.Image > 0 && !byImage.ContainsKey(m.Image))
                    {
                        byImage[m.Image] = m;
                    }
                    byIndex[m.Index] = m;
                }
            }
            _monstersByImage = byImage;
            _monstersByIndex = byIndex;
            PrintTool.Log($"[ExcelTableMgr] MonsterInfo 加载完成 {(_monsters?.Count ?? 0)} 项，Image 索引 {byImage.Count} 条，Index 索引 {byIndex.Count} 条");
        }
        catch (Exception ex)
        {
            PrintTool.LogError($"[ExcelTableMgr] MonsterInfo 加载失败：{ex}");
        }
    }

    private static async Task PreLoadShardsAsync(int[] shards, CancellationToken ct)
    {
        foreach (var shard in shards)
        {
            if (shard == 0)
            {
                if (_config0 != null) continue;
                PrintTool.Log("[ExcelTableMgr] PreLoadShardsAsync 0000");
                string text = await Mir2OriginResource.GetConfigShardTextAsync(shard, ct).ConfigureAwait(false);
                PrintTool.Log("[ExcelTableMgr] PreLoadShardsAsync 11111");
                if (string.IsNullOrEmpty(text)) continue;
                var info = AppJsonContext.Default.OriginMir2Config0;
                _config0 = JsonTool.FromJson<OriginMir2Config0>(text, info);
            }
            else if (shard == 2)
            {
                if (_config2 != null) continue;
                PrintTool.Log("[ExcelTableMgr] PreLoadShardsAsync 0000");
                string text = await Mir2OriginResource.GetConfigShardTextAsync(shard, ct).ConfigureAwait(false);
                PrintTool.Log("[ExcelTableMgr] PreLoadShardsAsync 11111");
                if (string.IsNullOrEmpty(text)) continue;
                var info = AppJsonContext.Default.OriginMir2Config2;
                _config2 = JsonTool.FromJson<OriginMir2Config2>(text, info);
            }
            else if (shard == 5)
            {
                if (_config5 != null) continue;
                string text = await Mir2OriginResource.GetConfigShardTextAsync(shard, ct).ConfigureAwait(false);
                if (string.IsNullOrEmpty(text)) continue;
                _config5 = JsonTool.FromJson<OriginMir2Config5>(text, AppJsonContext.Default.OriginMir2Config5);
            }
            else
            {
                
            }
        }
    }
}
