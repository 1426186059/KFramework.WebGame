using System.Collections;
using System.Collections.Generic;
using Web_Mir2.Shared.Protocol;

/// <summary>
/// 玩家任务模型：任务列表直接持有网络传输的 PClientQuestProgress（协议只传 QuestIndex 表 ID），
/// 并通过 QuestIndex 查本地 QuestInfo 表得到 ClientQuestInfoRunItem。增删任务统一走这里。
/// </summary>
public sealed class UserQuestModel : IEnumerable<PClientQuestProgress>
{
    private readonly List<PClientQuestProgress> _quests = new List<PClientQuestProgress>();

    public int Count { get { return _quests.Count; } }
    public PClientQuestProgress this[int index] { get { return _quests[index]; } set { _quests[index] = value; } }

    public IEnumerator<PClientQuestProgress> GetEnumerator() { return _quests.GetEnumerator(); }
    IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }

    /// <summary>按任务 ID（PClientQuestProgress.Id）查。</summary>
    public PClientQuestProgress Find(int questId)
    {
        for (int i = 0; i < _quests.Count; i++)
        {
            if (_quests[i].Id == questId) return _quests[i];
        }
        return null;
    }

    public bool Contains(int questId) { return Find(questId) != null; }

    public int FindIndex(System.Predicate<PClientQuestProgress> match) { return _quests.FindIndex(match); }

    /// <summary>加任务：同 Id 覆盖，避免留下旧对象。</summary>
    public void Add(PClientQuestProgress quest)
    {
        if (quest == null) return;
        int index = FindIndex(q => q.Id == quest.Id);
        if (index >= 0)
        {
            _quests[index] = quest;
        }
        else
        {
            _quests.Add(quest);
        }
    }

    public bool Remove(PClientQuestProgress quest) { return quest != null && Remove(quest.Id); }

    public bool Remove(int questId)
    {
        for (int i = 0; i < _quests.Count; i++)
        {
            if (_quests[i].Id != questId) continue;
            _quests.RemoveAt(i);
            return true;
        }
        return false;
    }

    public void Clear() { _quests.Clear(); }

    public List<PClientQuestProgress> ToList() { return new List<PClientQuestProgress>(_quests); }
    public PClientQuestProgress[] ToArray() { return _quests.ToArray(); }

    // 缓存 ClientQuestInfoRunItem：它的运行期字段（StartNpcObjectID/FinishNpcObjectID/StartNpcName）
    // 会被服务端对话包覆写，必须每个表 ID 始终返回同一个实例，不能每次查表重新构造。
    private static readonly Dictionary<int, ClientQuestInfoRunItem> _questInfoCache = new Dictionary<int, ClientQuestInfoRunItem>();

    /// <summary>
    /// 通过任务包里的 QuestIndex（服务端下发的任务表 ID）直接查 ExcelTableMgr 本地 QuestInfo.json。
    /// 本地表缺条目时返回 null；调用方必须判空，不静默编造数据。
    /// </summary>
    public static ClientQuestInfoRunItem GetQuestInfo(PClientQuestProgress quest)
    {
        if (quest == null || quest.QuestIndex <= 0) return null;
        return GetQuestInfo(quest.QuestIndex);
    }

    /// <summary>按任务表 ID 直接查 ExcelTableMgr。</summary>
    public static ClientQuestInfoRunItem GetQuestInfo(int questIndex)
    {
        if (questIndex <= 0) return null;
        if (_questInfoCache.TryGetValue(questIndex, out ClientQuestInfoRunItem item)) return item;

        item = BuildQuestInfo(questIndex);
        _questInfoCache[questIndex] = item;
        return item;
    }

    /// <summary>从本地 QuestInfo 表构造 ClientQuestInfoRunItem（派生文本/奖励列表）。</summary>
    private static ClientQuestInfoRunItem BuildQuestInfo(int index)
    {
        if (!ExcelTableMgr.TryGetQuest(index, out QuestInfoTable q)) return null;

        string[] rewardParts = (q.reward ?? string.Empty).Split('#', 2);
        var result = new ClientQuestInfoRunItem(q)
        {
            StartNpcName = q.fnpcName ?? string.Empty,
            Description = SplitLines(q.tip3),
            TaskDescription = SplitLines(string.IsNullOrEmpty(q.goalinfo) ? q.completeinfo : q.goalinfo),
            ReturnDescription = SplitLines(q.completeinfo),
            CompletionDescription = SplitLines(rewardParts.Length > 0 ? rewardParts[0] : string.Empty),
            PlayerTaskTalk = SplitLines(rewardParts.Length > 1 ? rewardParts[1] : string.Empty),
        };

        foreach (var originReward in q.OriginRewards ?? new List<OriginBoxRewardTable>())
        {
            if (originReward == null || originReward.ItemId == 4 || originReward.ItemId == 1 || originReward.ItemId == 499) continue;
            if (!ExcelTableMgr.TryGetItem(originReward.ItemId, out ItemInfoTable item) || item == null) continue;
            ushort count = (ushort)(originReward.Count > 65535 ? 65535 : (originReward.Count < 1 ? 1 : originReward.Count));
            result.RewardsFixedItem.Add(new QuestItemReward { Item = item, Count = count });
        }
        return result;
    }

    private static List<string> SplitLines(string text)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text)) return result;
        string[] lines = text.Split('\n');
        foreach (string line in lines)
        {
            string s = line.TrimEnd('\r');
            if (!string.IsNullOrEmpty(s))
            {
                result.Add(s);
            }
        }
        return result;
    }

    /// <summary>任务图标：等价原 ClientQuestProgress.Icon（查表后按 Taken/Completed 取图标）。</summary>
    public static QuestIcon GetQuestIcon(PClientQuestProgress quest)
    {
        ClientQuestInfoRunItem info = GetQuestInfo(quest);
        if (info == null) return QuestIcon.None;
        return info.GetQuestIcon(quest.Taken, quest.Completed);
    }
}
