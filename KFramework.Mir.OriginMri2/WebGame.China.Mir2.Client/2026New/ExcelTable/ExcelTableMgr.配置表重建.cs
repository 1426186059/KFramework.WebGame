using KFramework.MonoGame;
using System.Collections.Generic;

// 服务端改为只下发配置表 ID，静态数据由客户端从本地 ExcelConfig/*.json 重建。
// 旧链路服务端逐条 new S.NewXxxInfo{ Info = 全量配置 }，登录 464 条任务 = 247KB；
// 现在一条包只带 4 字节 ID，本地一次加载整表后按 Index 查，带宽与 GC 压力都大幅下降。
public static partial class ExcelTableMgr
{
    private static Dictionary<int, QuestInfoTable> _questsByIndex;
    private static Dictionary<int, NPCInfoTable> _npcsByIndex;

    /// <summary>任务表是否已加载。</summary>
    public static bool QuestsReady => _questsByIndex != null;

    /// <summary>NPC 表是否已加载。</summary>
    public static bool NPCsReady => _npcsByIndex != null;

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
            byte[] bytes = await BrowserResource.GetBytesAsync("MyRes/ExcelConfig/QuestInfo.json", EResLoadPriority.User, ct).ConfigureAwait(false);
            if (bytes == null || bytes.Length == 0)
            {
                PrintTool.LogError("[ExcelTableMgr] QuestInfo.json 为空，任务信息将无法从 ID 重建");
                return;
            }
            var list = JsonTool.FromJson<List<QuestInfoTable>>(
                System.Text.Encoding.UTF8.GetString(bytes), AppJsonContext.Default.QuestInfoTableList);
            var byIndex = new Dictionary<int, QuestInfoTable>(list?.Count ?? 0);
            if (list != null)
                foreach (var q in list)
                    if (q != null && !byIndex.ContainsKey(q.Index))
                        byIndex[q.Index] = q;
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
            byte[] bytes = await BrowserResource.GetBytesAsync("MyRes/ExcelConfig/NPCInfo.json", EResLoadPriority.User, ct).ConfigureAwait(false);
            if (bytes == null || bytes.Length == 0)
            {
                PrintTool.LogError("[ExcelTableMgr] NPCInfo.json 为空，NPC 信息将无法从 ID 重建");
                return;
            }
            var list = JsonTool.FromJson<List<NPCInfoTable>>(
                System.Text.Encoding.UTF8.GetString(bytes), AppJsonContext.Default.NPCInfoTableList);
            var byIndex = new Dictionary<int, NPCInfoTable>(list?.Count ?? 0);
            if (list != null)
                foreach (var n in list)
                    if (n != null && !byIndex.ContainsKey(n.Index))
                        byIndex[n.Index] = n;
            _npcsByIndex = byIndex;
            PrintTool.Log($"[ExcelTableMgr] NPCInfoTable 加载完成 {byIndex.Count} 项");
        }
        catch (System.Exception ex)
        {
            PrintTool.LogError($"[ExcelTableMgr] NPCInfoTable 加载失败：{ex}");
        }
    }

    /// <summary>按任务配置 ID 重建 ClientQuestInfo（仅静态数据；NPC ObjectID 由客户端按 Index 反查）。</summary>
    public static ClientQuestInfo BuildQuestInfo(int index)
    {
        if (_questsByIndex == null || !_questsByIndex.TryGetValue(index, out QuestInfoTable q) || q == null) return null;

        string[] rewardParts = (q.reward ?? string.Empty).Split('#', 2);
        var result = new ClientQuestInfo
        {
            Index = q.Index,
            Name = q.Name ?? string.Empty,
            Group = q.Group ?? string.Empty,
            StartNpcIndex = q.fnpc,
            FinishNpcIndex = q.tnpc > 0 ? q.tnpc : q.fnpc,
            StartNpcName = q.fnpcName ?? string.Empty,
            MinLevelNeeded = q.RequiredMinLevel,
            MaxLevelNeeded = q.RequiredMaxLevel,
            QuestNeeded = q.RequiredQuest,
            ClassNeeded = q.RequiredClass,
            Type = q.Type,
            TimeLimitInSeconds = q.TimeLimitInSeconds,
            RewardGold = q.GoldReward,
            RewardExp = q.ExpReward,
            RewardCredit = q.CreditReward,
            Description = SplitLines(q.tip3),
            TaskDescription = SplitLines(string.IsNullOrEmpty(q.goalinfo) ? q.completeinfo : q.goalinfo),
            ReturnDescription = SplitLines(q.completeinfo),
            CompletionDescription = SplitLines(rewardParts.Length > 0 ? rewardParts[0] : string.Empty),
            PlayerTaskTalk = SplitLines(rewardParts.Length > 1 ? rewardParts[1] : string.Empty),
        };

        foreach (var originReward in q.OriginRewards ?? new List<OriginBoxRewardTable>())
        {
            if (originReward == null || originReward.ItemId == 4 || originReward.ItemId == 1 || originReward.ItemId == 499) continue;
            if (!TryGetItem(originReward.ItemId, out ItemInfoTable item) || item == null) continue;
            ushort count = (ushort)(originReward.Count > 65535 ? 65535 : (originReward.Count < 1 ? 1 : originReward.Count));
            result.RewardsFixedItem.Add(new QuestItemReward { Item = item, Count = count });
        }
        return result;
    }

    /// <summary>按怪物配置 ID 重建 ClientMonsterInfo。</summary>
    public static ClientMonsterInfo BuildMonsterInfo(int index)
    {
        if (_monsters == null) return null;
        for (int i = 0; i < _monsters.Count; i++)
        {
            MonsterInfoTable m = _monsters[i];
            if (m == null || m.Index != index) continue;

            // 与服务端 MonsterInfoRunItem.ClientInformation 完全等价：
            // GameName 用正则去掉名字里的数字和 '-'；Stats 只保留 tooltip 需要的 11 项子集。
            Stats source = m.Stats ?? new Stats();
            var tooltipStats = new Stats();
            tooltipStats[Stat.HP] = source[Stat.HP];
            tooltipStats[Stat.MinAC] = source[Stat.MinAC];
            tooltipStats[Stat.MaxAC] = source[Stat.MaxAC];
            tooltipStats[Stat.MinMAC] = source[Stat.MinMAC];
            tooltipStats[Stat.MaxMAC] = source[Stat.MaxMAC];
            tooltipStats[Stat.MinDC] = source[Stat.MinDC];
            tooltipStats[Stat.MaxDC] = source[Stat.MaxDC];
            tooltipStats[Stat.MinMC] = source[Stat.MinMC];
            tooltipStats[Stat.MaxMC] = source[Stat.MaxMC];
            tooltipStats[Stat.MinSC] = source[Stat.MinSC];
            tooltipStats[Stat.MaxSC] = source[Stat.MaxSC];

            return new ClientMonsterInfo
            {
                Index = m.Index,
                Name = m.Name ?? string.Empty,
                GameName = System.Text.RegularExpressions.Regex.Replace(m.Name ?? string.Empty, @"[\d-]", string.Empty),
                Image = (Monster)m.Image,
                AI = m.AI,
                Effect = m.Effect,
                Level = m.Level,
                ViewRange = m.ViewRange,
                CoolEye = m.CoolEye,
                Light = m.Light,
                AttackSpeed = m.AttackSpeed,
                MoveSpeed = m.MoveSpeed,
                Experience = m.Experience,
                CanPush = m.CanPush,
                CanTame = m.CanTame,
                AutoRev = m.AutoRev,
                Undead = m.Undead,
                CanRecall = m.CanRecall,
                Stats = tooltipStats,
            };
        }
        return null;
    }

    /// <summary>按 NPC 配置 ID 重建 ClientNPCInfo（ObjectID 为运行期，客户端从场景对象反查）。</summary>
    public static ClientNPCInfo BuildNPCInfo(int index)
    {
        if (_npcsByIndex == null || !_npcsByIndex.TryGetValue(index, out NPCInfoTable n) || n == null) return null;
        int icon = n.BigMapIcon;
        return new ClientNPCInfo
        {
            Index = n.Index,
            FileName = n.FileName ?? string.Empty,
            Name = n.Name ?? string.Empty,
            MapIndex = n.MapIndex,
            Location = new MirEngine.Point(n.Location.X, n.Location.Y),
            Image = n.Image,
            Rate = n.Rate,
            ShowOnBigMap = n.ShowOnBigMap,
            BigMapIcon = n.BigMapIcon,
            Icon = icon,
            CanTeleportTo = n.CanTeleportTo,
        };
    }

    /// <summary>把本地四张表全量灌进 GameScene 的静态缓存，替代服务端逐条下发配置包。</summary>
    public static void BuildAllGameSceneLists()
    {
        // 服务端不再下发任何配置表，这四张本地表是进游戏的硬前置。
        // 加载失败必须在这里显式抛异常，否则缓存是空的，进游戏后所有 tooltip / 任务 / NPC 都会莫名失败。
        if (_items == null)
        {
            throw new System.InvalidOperationException("本地 ItemInfo.json 未加载，无法进入游戏（检查资源服务器 MyRes/ExcelConfig/ItemInfo.json）。");
        }
        if (_monsters == null)
        {
            throw new System.InvalidOperationException("本地 MonsterInfo.json 未加载，无法进入游戏（检查资源服务器 MyRes/ExcelConfig/MonsterInfo.json）。");
        }
        if (_questsByIndex == null)
        {
            throw new System.InvalidOperationException("本地 QuestInfo.json 未加载，无法进入游戏（检查资源服务器 MyRes/ExcelConfig/QuestInfo.json）。");
        }
        if (_npcsByIndex == null)
        {
            throw new System.InvalidOperationException("本地 NPCInfo.json 未加载，无法进入游戏（检查资源服务器 MyRes/ExcelConfig/NPCInfo.json）。");
        }

        GameScene.ItemInfoList.Clear();
        if (_items != null)
        {
            foreach (ItemInfoTable item in _items)
            {
                if (item != null) GameScene.ItemInfoList.Add(item);
            }
        }

        GameScene.MonsterInfoList.Clear();
        if (_monsters != null)
        {
            foreach (MonsterInfoTable m in _monsters)
            {
                if (m == null) continue;
                ClientMonsterInfo info = BuildMonsterInfo(m.Index);
                if (info != null) GameScene.MonsterInfoList.Add(info);
            }
        }

        GameScene.NPCInfoList.Clear();
        if (_npcsByIndex != null)
        {
            foreach (int index in _npcsByIndex.Keys)
            {
                ClientNPCInfo info = BuildNPCInfo(index);
                if (info != null) GameScene.NPCInfoList.Add(info);
            }
        }

        GameScene.QuestInfoList.Clear();
        if (_questsByIndex != null)
        {
            foreach (int index in _questsByIndex.Keys)
            {
                ClientQuestInfo info = BuildQuestInfo(index);
                if (info != null) GameScene.QuestInfoList.Add(info);
            }
        }
    }

    private static List<string> SplitLines(string text)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text)) return result;
        string[] lines = text.Split('\n');
        foreach (string line in lines)
        {
            string s = line.TrimEnd('\r');
            if (!string.IsNullOrEmpty(s)) result.Add(s);
        }
        return result;
    }
}
