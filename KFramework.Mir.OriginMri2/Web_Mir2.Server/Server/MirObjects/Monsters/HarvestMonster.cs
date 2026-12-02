using Server.MirDatabase;
namespace Server.MirObjects.Monsters
{
    /// <summary>
    /// 收割怪，AI=9（经典 Mir2 怪物类HarvestMonster）：鹿/鸡/牛等产肉类怪的基类
    /// </summary>
    public class HarvestMonster : MonsterObject
    {
        protected short Quality;
        protected int RemainingSkinCount;
        private List<UserItem> _drops;

        protected internal HarvestMonster(MonsterInfoRunItem info)
            : base(info)
        {
            RemainingSkinCount = 2;

            // 掉落肉类的收割怪（鹿/鸡/牛等）：改为击杀直接掉落，不再需要收割动作
            //for (int i = 0; i < Info.Drops.Count; i++)
            //{
            //    if (Info.Drops[i]?.Item?.Type == ItemType.Meat)
            //    {
            //        _dropsMeat = true;
            //        break;
            //    }
            //}
        }

        protected override void Drop()
        {
            base.Drop();
        }

        public override bool Harvest(PlayerObject player)
        {
            // 肉类收割怪已改为击杀掉落，禁用收割动作，避免重复获得
            return false;

            if (RemainingSkinCount == 0)
            {
                for (int i = _drops.Count - 1; i >= 0; i--)
                {
                    if (player.CheckGroupQuestItem(_drops[i]))
                    {
                        _drops.RemoveAt(i); 
                    }
                    else
                    {
                        if (player.CanGainItem(_drops[i]))
                        {
                            player.GainItem(_drops[i]);
                            _drops.RemoveAt(i);
                        }
                    }
                }

                if (_drops.Count == 0)
                {
                    Harvested = true;
                    _drops = null;
                    Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectHarvested { ObjectID = ObjectID, Direction = (int)(Direction), Location = ProtoConv.PPoint(CurrentLocation )});
                }
                else player.ReceiveChat(LanguageMgr.Get("YouCannotCarryAnymore"), ChatType.System);

                return true;
            }

            if (--RemainingSkinCount > 0) return true;


            _drops = new List<UserItem>();

            for (int i = 0; i < Info.Drops.Count; i++)
            {
                DropInfo drop = Info.Drops[i];

                var reward = drop.AttemptDrop(EXPOwner?.Stats[Stat.ItemDropRatePercent] ?? 0, EXPOwner?.Stats[Stat.GoldDropRatePercent] ?? 0);

                if (reward != null)
                {
                    foreach (var dropItem in reward.Items)
                    {
                        UserItem item = Envir.CreateDropItem(dropItem);
                        if (item == null) continue;

                        if (drop.QuestRequired)
                        {
                            if (!player.CheckGroupQuestItem(item, false)) continue;
                        }

                        if (item.Info.Type == ItemType.Meat)
                        {
                            item.CurrentDura = (ushort)Math.Max(0, item.CurrentDura + Quality);
                        }

                        _drops.Add(item);
                    }
                }
            }

            if (_drops.Count == 0)
            {
                player.ReceiveChat(LanguageMgr.Get("NothingWasFound"), ChatType.System);
                Harvested = true;
                _drops = null;
                Broadcast(new global::Web_Mir2.Shared.Protocol.sc_ObjectHarvested { ObjectID = ObjectID, Direction = (int)(Direction), Location = ProtoConv.PPoint(CurrentLocation )});
            }

            return true;
        }

        /*
        public override bool MagAttacked(MonsterObject A, int Damage)
        {
            bool B = base.MagAttacked(A, Damage);

            if (B)
                Quality = (short)Math.Max(short.MinValue, Quality - 2000);
            return true;
        }*/
    }
}
