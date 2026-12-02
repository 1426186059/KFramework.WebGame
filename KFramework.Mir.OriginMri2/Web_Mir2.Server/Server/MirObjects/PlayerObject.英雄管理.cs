// partial 文件：PlayerObject 功能拆分（原 PlayerObject.cs 原样迁入）。
using System.Drawing;
using Server.MirDatabase;
using Server.MirEnvir;
using Server.MirNetwork;
using System.Text.RegularExpressions;
using Timer = Server.MirEnvir.Timer;

namespace Server.MirObjects
{
    public partial class PlayerObject
    {
        public Server.MirEnvir.Timer GetTimer(string key)
        {
            var timerKey = Name + "-" + key;

            if (Envir.Timers.ContainsKey(timerKey))
            {
                return Envir.Timers[timerKey];
            }

            return null;
        }
        public void SetTimer(string key, int seconds, byte type = 0)
        {
            if (seconds < 0) seconds = 0;

            var timerKey = Name + "-" + key;

            Timer t = new Timer(timerKey, seconds, type);

            Envir.Timers[timerKey] = t;

            Enqueue(new global::Web_Mir2.Shared.Protocol.sc_SetTimer { Key = t.Key, Seconds = t.Seconds, Type = t.Type });
        }
        public void ExpireTimer(string key)
        {
            var timerKey = Name + "-" + key;

            if (Envir.Timers.ContainsKey(timerKey))
            {
                Envir.Timers.Remove(timerKey);
            }

            Enqueue(new global::Web_Mir2.Shared.Protocol.sc_ExpireTimer { Key = timerKey });
        }
        public void SetCompass(Point location)
        {
            Enqueue(new global::Web_Mir2.Shared.Protocol.sc_SetCompass { Location = ProtoConv.PPoint(location )});
        }
        public void SendNPCGoods(List<UserItem> goods, float rate, PanelType panelType, bool hideAddedStats = false)
        {
            var currencyTypes = new List<byte>();
            var prices = new List<uint>();
            foreach (var item in goods)
            {
                currencyTypes.Add(item.ShopCurrencyType);
                prices.Add(item.ShopPrice > 0 ? item.ShopPrice : item.Price()); // 无 shop 价的回落到 Info.Price
            }

            global::Web_Mir2.Shared.Protocol.sc_NPCGoods goodsPacket = new global::Web_Mir2.Shared.Protocol.sc_NPCGoods
            {
                Rate = rate,
                Type = (int)(panelType),
                HideAddedStats = hideAddedStats,
                PricesWritable = prices
            };
            ProtoBatch.CopyUserItem(goodsPacket.List, goods);
            goodsPacket.CurrencyTypes.Clear();
            foreach (var c in currencyTypes)
            {
                goodsPacket.CurrencyTypes.Add((int)c);
            }
            Enqueue(goodsPacket);
        }
    }
}
