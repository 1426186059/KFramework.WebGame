namespace Client.MirScenes
{
    // 服务端已删除配置下发包（NewItemInfo/NewMonsterInfo/NewNPCInfo/NewQuestInfo），
    // RunItem 全部按需从本地 ExcelConfig/*.json 的 Table 懒创建，不再启动时全量灌入缓存。
    public sealed partial class GameScene
    {
        private static readonly Dictionary<int, ClientQuestInfoRunItem> _questRunItems = new Dictionary<int, ClientQuestInfoRunItem>();
        private static readonly Dictionary<int, ClientMonsterInfoRunItem> _monsterRunItems = new Dictionary<int, ClientMonsterInfoRunItem>();
        private static readonly Dictionary<int, ClientNPCInfoRunItem> _npcRunItems = new Dictionary<int, ClientNPCInfoRunItem>();

        /// <summary>按任务 ID 取 RunItem，首次访问时从本地表创建并缓存。</summary>
        public static ClientQuestInfoRunItem GetQuestInfo(int index)
        {
            if (index <= 0) return null;
            if (_questRunItems.TryGetValue(index, out ClientQuestInfoRunItem item)) return item;
            item = BuildQuestInfo(index);
            _questRunItems[index] = item;
            if (item != null)
            {
                QuestInfoList.Add(item);
            }
            return item;
        }

        /// <summary>按怪物 ID 取 RunItem，首次访问时从本地表创建并缓存。</summary>
        public static ClientMonsterInfoRunItem GetMonsterInfo(int index)
        {
            if (index <= 0) return null;
            if (_monsterRunItems.TryGetValue(index, out ClientMonsterInfoRunItem item)) return item;
            item = BuildMonsterInfo(index);
            _monsterRunItems[index] = item;
            if (item != null)
            {
                MonsterInfoList.Add(item);
            }
            return item;
        }

        /// <summary>按 NPC 配置 ID 取 RunItem，首次访问时从本地表创建并缓存。</summary>
        public static ClientNPCInfoRunItem GetNPCInfo(int index)
        {
            if (index <= 0) return null;
            if (_npcRunItems.TryGetValue(index, out ClientNPCInfoRunItem item)) return item;
            item = BuildNPCInfo(index);
            _npcRunItems[index] = item;
            if (item != null)
            {
                NPCInfoList.Add(item);
            }
            return item;
        }

        /// <summary>按任务配置 ID 重建 ClientQuestInfoRunItem（仅静态数据；NPC ObjectID 由客户端按 Index 反查）。</summary>
        private static ClientQuestInfoRunItem BuildQuestInfo(int index)
        {
            if (!ExcelTableMgr.TryGetQuest(index, out QuestInfoTable q)) return null;

            string[] rewardParts = (q.reward ?? string.Empty).Split('#', 2);
            // 静态字段全部只读转发 Info（见 ClientQuestInfoRunItem），这里只填派生字段与运行期初值。
            var result = new ClientQuestInfoRunItem
            {
                Info = q,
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

        /// <summary>按怪物配置 ID 重建 ClientMonsterInfoRunItem。</summary>
        private static ClientMonsterInfoRunItem BuildMonsterInfo(int index)
        {
            if (ExcelTableMgr._monsters == null) return null;
            for (int i = 0; i < ExcelTableMgr._monsters.Count; i++)
            {
                MonsterInfoTable m = ExcelTableMgr._monsters[i];
                if (m == null || m.Index != index) continue;

                // 与服务端 MonsterInfoRunItem.ClientInformation 等价：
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

                return new ClientMonsterInfoRunItem
                {
                    Info = m,
                    GameName = System.Text.RegularExpressions.Regex.Replace(m.Name ?? string.Empty, @"[\d-]", string.Empty),
                    Stats = tooltipStats,
                };
            }
            return null;
        }

        /// <summary>按 NPC 配置 ID 重建 ClientNPCInfoRunItem（ObjectID 为运行期，客户端从场景对象反查）。</summary>
        private static ClientNPCInfoRunItem BuildNPCInfo(int index)
        {
            if (!ExcelTableMgr.TryGetNPC(index, out NPCInfoTable n)) return null;
            return new ClientNPCInfoRunItem
            {
                Info = n,
                Icon = n.BigMapIcon,
            };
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
    }
}
