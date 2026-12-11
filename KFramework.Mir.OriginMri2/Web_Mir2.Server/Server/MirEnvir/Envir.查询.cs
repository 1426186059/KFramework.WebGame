// partial 文件：Envir 类按功能拆分，方法体从原 Envir.cs 原样迁入。
using Server.MirDatabase;
using Server.MirObjects;
using Web_Mir2.Shared;

namespace Server.MirEnvir
{
    public partial class Envir
    {
        public Map GetMap(int index)
        {
            return MapList.FirstOrDefault(t => t.Info.Index == index);
        }

        public Map GetMap(string name, bool strict = true)
        {
            return MapList.FirstOrDefault(t => strict ? string.Equals(t.Info.Title, name, StringComparison.CurrentCultureIgnoreCase) : t.Info.Title.StartsWith(name, StringComparison.CurrentCultureIgnoreCase));
        }

        public Map GetWorldMap(string name)
        {
            return MapList.FirstOrDefault(t => t.Info.Title.StartsWith(name, StringComparison.CurrentCultureIgnoreCase) && t.Info.BigMap > 0);
        }

        public MapInfoRunItem GetMapInfo(int index)
        {
            return MapInfoList.FirstOrDefault(t => t.Index == index);
        }

        public Map GetMapByNameAndInstance(string name, int instanceValue = 0)
        {
            if (instanceValue < 0) instanceValue = 0;
            if (instanceValue > 0) instanceValue--;

            var instanceMapList = MapList.Where(t => string.Equals(t.Info.FileName, name, StringComparison.CurrentCultureIgnoreCase)).ToList();
            return instanceValue < instanceMapList.Count() ? instanceMapList[instanceValue] : null;
        }

        public MapObject GetObject(uint objectID)
        {
            return Objects.FirstOrDefault(e => e.ObjectID == objectID);
        }

        public List<MapObject> GetObjects(int map, ObjectType race)
        {
            return Objects.Where(x => x.CurrentMapIndex == map && x.Race == race).ToList();
        }

        public MonsterInfoRunItem GetMonsterInfo(int index)
        {
            for (var i = 0; i < MonsterInfoList.Count; i++)
                if (MonsterInfoList[i].Index == index) return MonsterInfoList[i];

            return null;
        }

        public NPCInfoRunItem GetNPCInfo(int index)
        {
            for (var i = 0; i < NPCInfoList.Count; i++)
            {
                if (NPCInfoList[i].Index == index)
                    return NPCInfoList[i];
            }

            return null;
        }

        public MonsterInfoRunItem GetMonsterInfo(int ai, int effect = -1)
        {
            for (var i = 0; i < MonsterInfoList.Count; i++)
                if (MonsterInfoList[i].AI == ai && (MonsterInfoList[i].Effect == effect || effect < 0)) return MonsterInfoList[i];

            return null;
        }

        public NPCObject GetNPC(string name)
        {
            return MapList.SelectMany(t1 => t1.NPCs.Where(t => t.Info.NameUI == name || t.Info.Name == name)).FirstOrDefault();
        }

        public NPCObject GetWorldMapNPC(string name)
        {
            return MapList.SelectMany(t1 => t1.NPCs.Where(t => t.Info.GameName.StartsWith(name, StringComparison.CurrentCultureIgnoreCase) && t.Info.ShowOnBigMap)).FirstOrDefault();
        }

        public MonsterInfoRunItem GetMonsterInfo(int id, bool strict = false)
        {
            String monsterName = MonsterInfoList.FirstOrDefault(x => x.Index == id)?.Name;

            if (monsterName == null)
            {
                return null;
            }
            else
            {
                return (GetMonsterInfo(monsterName, strict));
            }
        }

        public MonsterInfoRunItem GetMonsterInfo(string name, bool Strict = false)
        {
            for (var i = 0; i < MonsterInfoList.Count; i++)
            {
                var info = MonsterInfoList[i];
                if (Strict)
                {
                    if (info.Name != name) continue;
                    return info;
                }
                else
                {
                    if (string.Compare(info.Name, name, StringComparison.OrdinalIgnoreCase) != 0 &&
                        string.Compare(info.Name.Replace(" ", string.Empty), name.Replace(" ", string.Empty), StringComparison.OrdinalIgnoreCase) != 0) continue;
                    return info;
                }
            }
            return null;
        }
        public PlayerObject GetPlayer(string name)
        {
            for (var i = 0; i < Players.Count; i++)
                if (string.Compare(Players[i].Name, name, StringComparison.OrdinalIgnoreCase) == 0)
                    return Players[i];

            return null;
        }
        public PlayerObject GetPlayer(uint PlayerId)
        {
            for (var i = 0; i < Players.Count; i++)
                if (Players[i].Info.Index == PlayerId)
                    return Players[i];

            return null;
        }
        public CharacterInfo GetCharacterInfo(string name)
        {
            for (var i = 0; i < CharacterList.Count; i++)
                if (string.Compare(CharacterList[i].Name, name, StringComparison.OrdinalIgnoreCase) == 0)
                    return CharacterList[i];

            return null;
        }

        public CharacterInfo GetCharacterInfo(int index)
        {
            for (var i = 0; i < CharacterList.Count; i++)
                if (CharacterList[i].Index == index)
                    return CharacterList[i];

            return null;
        }
        public ItemInfoRunItem GetItemInfo(int index)
        {
            for (var i = 0; i < ItemInfoList.Count; i++)
            {
                var info = ItemInfoList[i];
                if (info.Index != index) continue;
                return info;
            }
            return null;
        }

        /// <summary>
        /// 原始传奇「使用物品获得奖励」的固定奖励表（物品 id → 奖励物品 id/数量）。
        /// 内容来自原先 Envir/SystemScripts/00Default/UseItems.txt 的 [@_UseItem(物品id)] 段（其中的 GIVEITEM 行），
        /// 这些药包在 1config.item 里只有描述文本（col42「使用后获得6瓶…」），col22 没有奖励参数，
        /// 所以奖励只能在代码里维护。脚本已删除，发奖统一由 TryGetOriginAutoUseRewards 处理。
        /// </summary>
        private static readonly Dictionary<int, (int ItemIndex, int Count)[]> OriginUseItemFixedRewards = new Dictionary<int, (int, int)[]>
        {
            // 超级金创药(包) → 强效金创药 x6
            [4645] = new[] { (4636, 6) },
            // 超级魔法药(包) → 强效魔法药 x6
            [4646] = new[] { (4637, 6) },
            // 特效金创药(包) → 特效金创药 x6
            [4647] = new[] { (4638, 6) },
            // 特效魔法药(包) → 特效魔法药 x6
            [4648] = new[] { (4639, 6) },
            // 终极金创药(包) → 终极金创药 x6
            [4649] = new[] { (4640, 6) },
            // 终极魔法药(包) → 终极魔法药 x6
            [4650] = new[] { (4641, 6) },
            // 巅峰魔法药(包) → 巅峰魔法药 x6
            [4682] = new[] { (4680, 6) },
            // 极限魔法药(包) → 极限魔法药 x6
            [4683] = new[] { (4681, 6) },
            // 无极魔法药(包) → 无极魔法药 x6
            [4685] = new[] { (4684, 6) },
            // 巅峰金创药(包) → 巅峰金创药 x6
            [4688] = new[] { (4686, 6) },
            // 极限金创药(包) → 极限金创药 x6
            [4689] = new[] { (4687, 6) },
            // 无极金创药(包) → 无极金创药 x6
            [4691] = new[] { (4690, 6) },
            // 金创药(小)包 → 金创药(小量) x6
            [8195] = new[] { (8100, 6) },
            // 魔法药(小)包 → 魔法药(小量) x6
            [8196] = new[] { (8101, 6) },
            // 金创药(中)包 → 金创药(中量) x6
            [8197] = new[] { (8127, 6) },
            // 魔法药(中)包 → 魔法药(中量) x6
            [8198] = new[] { (8128, 6) },
        };

        /// <summary>
        /// 原始传奇「使用物品获得奖励」统一入口（右键使用物品时调用），奖励按以下顺序取：
        /// ① 1config.item col33=1（获得时自动使用，JS: sendReqUseItem）+ col22="物品id#数量"（可 ; 分段），
        ///    如小飞鞋礼盒 8335 的 "8015#100"、魄晶石（5个）1611 的 "611#5"；
        ///    只返回服务端物品表里确实存在的物品奖励，4=经验/1=金币等虚拟 id 由其它系统处理，这里跳过。
        /// ② 1 阶疗伤石 8420：1config 只写了「使用后可获得本职业的1阶疗伤石」，没有奖励参数，按职业发对应石头。
        /// ③ 老药包：1config 只有描述文本，奖励写在 OriginUseItemFixedRewards（原 UseItems.txt 脚本内容）。
        /// </summary>
        public bool TryGetOriginAutoUseRewards(int itemIndex, MirClass playerClass, out List<(int ItemIndex, int Count)> rewards)
        {
            rewards = new List<(int, int)>();

            if (TryGetOriginConfigRewards(itemIndex, out List<(int ItemIndex, int Count)> configRewards))
            {
                rewards.AddRange(configRewards);
                return true;
            }

            if (itemIndex == 8420)
            {
                int stoneIndex = playerClass switch
                {
                    MirClass.Warrior => 1405011,
                    MirClass.Wizard => 1405012,
                    MirClass.Taoist => 1405013,
                    _ => throw new InvalidOperationException($"[使用物品] 角色职业 {playerClass} 没有对应的 1 阶疗伤石")
                };

                rewards.Add((stoneIndex, 1));
                return true;
            }

            if (OriginUseItemFixedRewards.TryGetValue(itemIndex, out (int ItemIndex, int Count)[] fixedRewards))
            {
                rewards.AddRange(fixedRewards);
                return true;
            }

            return false;
        }

        /// <summary>
        /// 商店购买时「购买后自动使用」的物品展开（原始传奇 JS 里只有 col33=1 的物品会在获得时自动使用）。
        /// 这里只认 1config 的 col33+col22，不查 OriginUseItemFixedRewards：
        /// 药包这类礼包购买后应当正常进背包，由玩家右键使用，而不是买一个当场拆开。
        /// </summary>
        public bool TryGetOriginAutoPurchaseRewards(int itemIndex, out List<(int ItemIndex, int Count)> rewards)
        {
            rewards = new List<(int, int)>();
            if (!TryGetOriginConfigRewards(itemIndex, out List<(int ItemIndex, int Count)> configRewards))
            {
                return false;
            }

            rewards.AddRange(configRewards);
            return true;
        }

        /// <summary>按 1config.item 的 col33（获得时自动使用）+ col22（"物品id#数量"，可 ; 分段）解析奖励物品。</summary>
        private bool TryGetOriginConfigRewards(int itemIndex, out List<(int ItemIndex, int Count)> rewards)
        {
            rewards = new List<(int, int)>();
            OriginMir2Config1 cfg1 = OriginConfig1;
            if (cfg1 == null)
            {
                return false;
            }
            if (!cfg1.item.TryGetValue(itemIndex.ToString(), out OriginItemTable item) || item == null)
            {
                return false;
            }
            if (item.AutoUseOnGain != 1 || string.IsNullOrEmpty(item.UseParam))
            {
                return false;
            }

            foreach (string seg in item.UseParam.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = seg.Split('#');
                if (parts.Length < 2)
                {
                    continue;
                }
                if (!int.TryParse(parts[0], out int rewardId) || !int.TryParse(parts[1], out int count))
                {
                    continue;
                }
                if (count <= 0 || GetItemInfo(rewardId) == null)
                {
                    continue;
                }
                rewards.Add((rewardId, count));
            }
            return rewards.Count > 0;
        }

        public ItemInfoRunItem GetItemInfo(string name)
        {
            for (var i = 0; i < ItemInfoList.Count; i++)
            {
                var info = ItemInfoList[i];
                if (string.Compare(info.Name.Replace(" ", ""), name, StringComparison.OrdinalIgnoreCase) != 0) continue;
                return info;
            }
            return null;
        }

        public ItemInfoRunItem GetBook(short Skill)
        {
            for (var i = 0; i < ItemInfoList.Count; i++)
            {
                var info = ItemInfoList[i];
                if (info.Type != ItemType.Book || info.Shape != Skill) continue;
                return info;
            }
            return null;
        }

        public BuffInfo GetBuffInfo(BuffType type)
        {
            for (int i = 0; i < BuffInfoList.Count; i++)
            {
                var info = BuffInfoList[i];
                if (info.Type != type) continue;

                return info;
            }

            throw new NotImplementedException($"{type} has not been implemented.");
        }

        public void MessageAccount(AccountInfo account, string message, ChatType type)
        {
            if (account?.Characters == null) return;

            for (var i = 0; i < account.Characters.Count; i++)
            {
                if (account.Characters[i].Player == null) continue;
                account.Characters[i].Player.ReceiveChat(message, type);
                return;
            }
        }


        public void MailCharacter(CharacterInfo info, UserItem item = null, uint gold = 0, int reason = 0, string customMessage = null)
        {
            string sender = "Bichon Administrator";

            string message = "You have been mailed due to the following reason:\r\n\r\n";

            switch (reason)
            {
                case 1:
                    message += "Could not return item to bag after trade.";
                    break;
                case 99:
                    message += "Code didn't correctly handle checking inventory space.";
                    break;
                default:
                    message += customMessage ?? "No reason provided.";
                    break;
            }

            MailInfo mail = new MailInfo(info.Index)
            {
                Sender = sender,
                Message = message,
                Gold = gold
            };

            if (item != null)
            {
                mail.Items.Add(item);
            }

            mail.Send();
        }

        public GuildObject GetGuild(string name)
        {
            for (var i = 0; i < Guilds.Count; i++)
            {
                if (string.Compare(Guilds[i].Name.Replace(" ", ""), name, StringComparison.OrdinalIgnoreCase) != 0) continue;

                return Guilds[i];
            }

            return null;
        }
        public GuildObject GetGuild(int index)
        {
            for (var i = 0; i < Guilds.Count; i++)
            {
                if (Guilds[i].Guildindex == index)
                {
                    return Guilds[i];
                }
            }

            return null;
        }

    }
}
