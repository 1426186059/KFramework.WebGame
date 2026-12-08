namespace Client.MirScenes
{
    // 服务端已删除配置下发包（NewItemInfo/NewMonsterInfo/NewNPCInfo/NewQuestInfo），
    // RunItem 全部按需从本地 ExcelConfig/*.json 的 Table 懒创建，不再启动时全量灌入缓存。
    public sealed partial class GameScene
    {
        private static readonly Dictionary<int, ClientMonsterInfoRunItem> _monsterRunItems = new Dictionary<int, ClientMonsterInfoRunItem>();
        private static readonly Dictionary<int, ClientNPCInfoRunItem> _npcRunItems = new Dictionary<int, ClientNPCInfoRunItem>();

        /// <summary>任务 RunItem 统一走 UserQuestModel.GetQuestInfo（直接查 ExcelTableMgr）。</summary>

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
                Stats source = Stats.FromConfig(m.Stats);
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

                return new ClientMonsterInfoRunItem(m)
                {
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
            return new ClientNPCInfoRunItem(n)
            {
                Icon = n.BigMapIcon,
            };
        }
    }
}
