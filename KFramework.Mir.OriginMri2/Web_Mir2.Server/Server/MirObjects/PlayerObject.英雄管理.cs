// partial 文件：PlayerObject 功能拆分（原 PlayerObject.cs 原样迁入）。
using System.Drawing;
using C = ClientPackets;
using Server.MirDatabase;
using Server.MirEnvir;
using Server.MirNetwork;
using S = ServerPackets;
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

            Enqueue(new S.SetTimer { Key = t.Key, Seconds = t.Seconds, Type = t.Type });
        }
        public void ExpireTimer(string key)
        {
            var timerKey = Name + "-" + key;

            if (Envir.Timers.ContainsKey(timerKey))
            {
                Envir.Timers.Remove(timerKey);
            }

            Enqueue(new S.ExpireTimer { Key = timerKey });
        }
        public void SetCompass(Point location)
        {
            Enqueue(new S.SetCompass { Location = location });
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

            Enqueue(new S.NPCGoods
            {
                List = goods,
                Rate = rate,
                Type = panelType,
                HideAddedStats = hideAddedStats,
                CurrencyTypes = currencyTypes,
                Prices = prices
            });
        }
    }
}
