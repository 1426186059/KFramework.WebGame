using KFramework.MonoGame;

public static partial class ExcelTableMgr
{
    // ── 预加载的 config 分片 ──
    // 0config / 2config / 5config：直接整文件反序列化为 DTO，避免逐条二次解析
    public static OriginMir2Config0 _config0;
    public static OriginMir2Config2 _config2;
    public static OriginMir2Config5 _config5;   // 5config.effect：数据驱动施法特效

    // ── 已加载的表（直接从 config DTO 派生，无需在 InitializeAsync 里单独赋值）──
    // Maps 与 0config 的 map 表完全一致，直接返回。
    public static Dictionary<int, MapTable> Maps
    {
        get
        {
            return _config0?.map ?? new Dictionary<int, MapTable>();
        }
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

    // ── 物品表（独立于 config 分片，从本地 MyRes/ExcelConfig/ItemInfo.json 加载）──
    // GM 面板等需要全量物品的场合直接取 ExcelTableMgr.Items，不再各自异步拉表。
    public static List<ItemInfoTable> _items;
    public static Dictionary<int, ItemInfoTable> _itemsByIndex;   // Index → ItemInfoTable 索引（查原始 uint 图标号、OriginModel 模型号等）
    public static List<ItemInfoTable> Items
    {
        get
        {
            return _items ?? new List<ItemInfoTable>();
        }
    }
    public static bool ItemsReady
    {
        get
        {
            return _items != null;
        }
    }

    /// <summary>按物品 Index 查本地表的 ItemInfoTable。用于补全被网络协议截断的字段
    ///（Image 协议传输曾是 ushort，换表后 46% 图标号 >65535 被截断；本地表存原始 uint）与 OriginModel 外观模型号。</summary>
    public static bool TryGetItem(int index, out ItemInfoTable item)
    {
        item = null;
        return _itemsByIndex != null && _itemsByIndex.TryGetValue(index, out item) && item != null;
    }

    // ── 怪物表（独立于 config 分片，从本地 MyRes/ExcelConfig/MonsterInfo.json 加载）──
    // 完整映射服务端 MonsterInfo（2773 项），MonsterObject 按 Image 查怪物专属音效等。
    public static List<MonsterInfoTable> _monsters;
    public static Dictionary<int, MonsterInfoTable> _monstersByImage;   // Image(模型号) → 记录
    public static List<MonsterInfoTable> Monsters => _monsters ?? new List<MonsterInfoTable>();
    public static bool MonstersReady => _monsters != null;

    /// <summary>按怪物 Image(模型号) 查 MonsterInfoTable（用于取 walk/attack/die audio）。</summary>
    public static bool TryGetMonster(int image, out MonsterInfoTable info)
    {
        info = null;
        return _monstersByImage != null && _monstersByImage.TryGetValue(image, out info) && info != null;
    }

    // ── 技能表（本地 MyRes/ExcelConfig/MagicInfo.json，214 项，含 Passive/CD）──
    // 服务端 S.Magic.Spell 下发的是原始传奇 skill id（如攻杀剑术=11021），按 OriginId 建索引。
    public static List<MagicInfoTable> _magics;
    public static Dictionary<int, MagicInfoTable> _magicsByOriginId;
    public static List<MagicInfoTable> Magics => _magics ?? new List<MagicInfoTable>();
    public static bool MagicsReady => _magics != null;

    /// <summary>按原始传奇 skill id 查技能配置（Passive/CD 等）。</summary>
    public static bool TryGetMagicByOriginId(int originId, out MagicInfoTable info)
    {
        info = null;
        return _magicsByOriginId != null && _magicsByOriginId.TryGetValue(originId, out info) && info != null;
    }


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
            // 4) 技能表独立加载（含 Passive/CD，按 OriginId 建索引，供普攻借用技能表现）
            await LoadMagicsAsync(ct).ConfigureAwait(false);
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
            byte[] bytes = await BrowserResource.GetBytesAsync("MyRes/ExcelConfig/ItemInfo.json", EResLoadPriority.User, ct).ConfigureAwait(false);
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
            byte[] bytes = await BrowserResource.GetBytesAsync("MyRes/ExcelConfig/MonsterInfo.json", EResLoadPriority.User, ct).ConfigureAwait(false);
            if (bytes == null || bytes.Length == 0)
            {
                PrintTool.Log("[ExcelTableMgr] MonsterInfo.json 为空（检查 127.0.0.1:5080/MyRes/ExcelConfig/）");
                return;
            }
            _monsters = JsonTool.FromJson<List<MonsterInfoTable>>(
                System.Text.Encoding.UTF8.GetString(bytes),
                AppJsonContext.Default.MonsterInfoList);
            var byImage = new Dictionary<int, MonsterInfoTable>(_monsters?.Count ?? 0);
            if (_monsters != null)
                foreach (var m in _monsters)
                    if (m != null && m.Image > 0 && !byImage.ContainsKey(m.Image))
                        byImage[m.Image] = m;
            _monstersByImage = byImage;
            PrintTool.Log($"[ExcelTableMgr] MonsterInfo 加载完成 {(_monsters?.Count ?? 0)} 项，Image 索引 {byImage.Count} 条");
        }
        catch (Exception ex)
        {
            PrintTool.LogError($"[ExcelTableMgr] MonsterInfo 加载失败：{ex}");
        }
    }

    /// <summary>从本地资源服务器加载 MyRes/ExcelConfig/MagicInfo.json（214 项技能，含 Passive/CD）。
    /// 按 OriginId 建索引，供普攻按"最近主动技能→被动技能CD→普攻"优先级选技能表现。</summary>
    private static async Task LoadMagicsAsync(CancellationToken ct)
    {
        if (_magics != null) return;
        try
        {
            PrintTool.Log("[ExcelTableMgr] 开始加载 MagicInfo.json");
            byte[] bytes = await BrowserResource.GetBytesAsync("MyRes/ExcelConfig/MagicInfo.json", EResLoadPriority.User, ct).ConfigureAwait(false);
            if (bytes == null || bytes.Length == 0)
            {
                PrintTool.Log("[ExcelTableMgr] MagicInfo.json 为空（检查 127.0.0.1:5080/MyRes/ExcelConfig/）");
                return;
            }
            _magics = JsonTool.FromJson<List<MagicInfoTable>>(
                System.Text.Encoding.UTF8.GetString(bytes),
                AppJsonContext.Default.MagicInfoTableList);
            var byOriginId = new Dictionary<int, MagicInfoTable>(_magics?.Count ?? 0);
            if (_magics != null)
            {
                foreach (var m in _magics)
                {
                    if (m != null && m.OriginId > 0 && !byOriginId.ContainsKey(m.OriginId))
                    {
                        byOriginId[m.OriginId] = m;
                    }
                }
            }
            _magicsByOriginId = byOriginId;
            PrintTool.Log($"[ExcelTableMgr] MagicInfo 加载完成 {(_magics?.Count ?? 0)} 项，OriginId 索引 {byOriginId.Count} 条");
        }
        catch (Exception ex)
        {
            PrintTool.LogError($"[ExcelTableMgr] MagicInfoTable 加载失败：{ex}");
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
