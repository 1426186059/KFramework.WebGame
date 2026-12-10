// partial 文件：原始传奇传送员（net.DeliverModel.ins().send1(deliverId)）的服务端实现。
using Web_Mir2.Shared;
using Server.MirDatabase;
using Server.MirEnvir;
using System.Drawing;

namespace Server.MirObjects
{
    public partial class PlayerObject
    {
        private const int FlyingBootsIndex = 8015; // 小飞鞋：原始传奇 3config.deliver.cost="8015#1" 的传送消耗品

        /// <summary>
        /// 生成 NPC 对话面板下方的传送点列表（原始传奇 NpcDialog.showInfo 的 npc.deliver 列表）：
        /// 名称走 3config.deliver.showName，条件说明走 showText，可用性按 Logic.checkCondition 判定。
        /// 目标地图/目标 NPC 不存在的条目不展示（本服没有六～八层地图数据），避免点了直接抛异常。
        /// </summary>
        public List<global::Web_Mir2.Shared.Protocol.PNPCDeliverEntry> BuildOriginNpcDeliverEntries(NPCInfoRunItem info)
        {
            var result = new List<global::Web_Mir2.Shared.Protocol.PNPCDeliverEntry>();
            string deliver = info?.OriginSettings?.Deliver;
            if (string.IsNullOrWhiteSpace(deliver)) return result;

            // 原始传奇 openNPCDialog：只有 function 首段为 "6" 的 NPC 才走 NpcDeliverAndWaygetDialog
            // （showTips(function.split("|")[1]) → tipsType 4 = 独立传送点面板，如圣域幻境 "6|4"）。
            // 其它 NPC 的 deliver 属于普通对话面板或别的专用面板，这里不下发，保持它们现有 UI 不变。
            string function = info?.OriginSettings?.Function ?? string.Empty;
            if (!string.Equals(function.Split('|')[0], "6", StringComparison.Ordinal)) return result;

            OriginMir2Config3 config3 = Envir.OriginConfig3;
            if (config3 == null)
            {
                throw new InvalidOperationException("[传送点面板] 3config 未加载，无法生成 NPC 传送点列表");
            }

            // 只认原始传奇“纯 deliverId 列表”格式（如圣域幻境 "315293#315294#..."）。
            // 带 &/|/文字的 deliver 是多页签/专用面板格式（如 "2&传送（1000传奇币）#85"、
            // 会员地图的多段文本），拆开后会得到不属于本面板的 id，整串跳过不渲染。
            string[] tokens = deliver.Split('#', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                if (!int.TryParse(tokens[i], out int _))
                {
                    return result;
                }
            }

            foreach (string token in tokens)
            {
                if (!int.TryParse(token, out int deliverId)) continue;
                if (!config3.deliver.TryGetValue(token, out OriginDeliverTable row) || row == null) continue;
                if (!IsDeliverTargetAvailable(row)) continue;

                result.Add(new global::Web_Mir2.Shared.Protocol.PNPCDeliverEntry
                {
                    DeliverId = deliverId,
                    ShowName = row.showName ?? string.Empty,
                    ShowText = row.showText ?? string.Empty,
                    Usable = Envir.CheckOriginConditionStrict(this, row.condition),
                });
            }

            return result;
        }

        /// <summary>
        /// NPC 配置的“获取途径”名（原始传奇 npc.wayGet = "wayGeterId#itemId" → 5config.wayGeter.name）。
        /// 未配置返回空串。
        /// </summary>
        public string GetOriginNpcWayGetName(NPCInfoRunItem info)
        {
            int npcId = info?.OriginSettings?.OriginNpcId ?? 0;
            if (npcId <= 0) return string.Empty;

            OriginMir2Config3 config3 = Envir.OriginConfig3;
            if (config3 == null || !config3.npc.TryGetValue(npcId.ToString(), out OriginNPCTable npcCfg) || npcCfg == null) return string.Empty;

            string wayGet = npcCfg.wayGet;
            if (string.IsNullOrWhiteSpace(wayGet)) return string.Empty;

            string wayGetId = wayGet.Split('#')[0];
            OriginMir2Config5 config5 = Envir.OriginConfig5;
            if (config5 == null || !config5.wayGeter.TryGetValue(wayGetId, out OriginWayGeterTable wayGeter) || wayGeter == null) return string.Empty;
            return wayGeter.name ?? string.Empty;
        }

        /// <summary>传送点目标是否可落地：toMapId 直接查地图；toNpcId 取其第一个摆放点所在地图。</summary>
        private bool IsDeliverTargetAvailable(OriginDeliverTable row)
        {
            if (row.toMapId.HasValue) return Envir.GetMap(row.toMapId.Value) != null;
            if (!row.toNpcId.HasValue) return false;

            NPCInfoRunItem npc = Envir.NPCInfoList.FirstOrDefault(n => n.Index == row.toNpcId.Value);
            List<NPCPlacement> placements = npc?.OriginSettings?.Placements;
            if (placements == null || placements.Count == 0) return false;
            return Envir.GetMap(placements[0].MapId) != null;
        }

        /// <summary>
        /// deliver 没有配置坐标时的落点：优先地图出生点安全区，其次任意安全区，
        /// 最后从地图中心按环向外扩找第一个可行走点（同一张地图每次结果一致，不随机）。
        /// </summary>
        private static Point FindDeliverLandingPoint(Map map)
        {
            for (int i = 0; i < map.Info.SafeZones.Count; i++)
            {
                SafeZoneInfo zone = map.Info.SafeZones[i];
                if (zone.StartPoint && map.ValidPoint(zone.Location))
                {
                    return zone.Location;
                }
            }

            for (int i = 0; i < map.Info.SafeZones.Count; i++)
            {
                SafeZoneInfo zone = map.Info.SafeZones[i];
                if (map.ValidPoint(zone.Location))
                {
                    return zone.Location;
                }
            }

            int centerX = map.Width / 2;
            int centerY = map.Height / 2;
            int maxRadius = Math.Max(map.Width, map.Height);
            for (int radius = 0; radius <= maxRadius; radius++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        if (radius > 0 && Math.Abs(dx) != radius && Math.Abs(dy) != radius)
                        {
                            continue;
                        }
                        int x = centerX + dx;
                        int y = centerY + dy;
                        if (map.ValidPoint(x, y))
                        {
                            return new Point(x, y);
                        }
                    }
                }
            }

            return new Point(centerX, centerY);
        }

        /// <summary>
        /// 按原始传奇 3config.deliver 表的 deliverId 传送玩家。
        /// 配置为强类型 DTO：OriginMir2Config3.deliver。配置缺失/地图不存在一律抛异常，不静默失败。
        /// toMapId 缺失时按原始传奇 deliverToFindNpc 的 toNpcId 分支，传送到目标 NPC 的第一个摆放点。
        /// </summary>
        public void DeliverTo(int deliverId)
        {
            OriginMir2Config3 config3 = Envir.OriginConfig3;
            if (config3 == null)
            {
                throw new InvalidOperationException($"[传送员] 3config 未加载，无法处理 deliverId={deliverId}");
            }

            if (!config3.deliver.TryGetValue(deliverId.ToString(), out OriginDeliverTable row) || row == null)
            {
                throw new InvalidOperationException($"[传送员] deliverId={deliverId} 在 3config.deliver 中不存在");
            }

            string name = row.showName ?? string.Empty;

            int toMapId, x, y;
            if (row.toMapId.HasValue)
            {
                toMapId = row.toMapId.Value;
                // 圣域幻境这类 deliver 只配了 toMapId、没有 x/y：先记 -1，落到目标地图后再找落点。
                x = row.x ?? -1;
                y = row.y ?? -1;
            }
            else if (row.toNpcId.HasValue)
            {
                int toNpcId = row.toNpcId.Value;
                NPCInfoRunItem npc = Envir.NPCInfoList.FirstOrDefault(n => n.Index == toNpcId);
                List<NPCPlacement> placements = npc?.OriginSettings?.Placements;
                if (placements == null || placements.Count == 0)
                {
                    throw new InvalidOperationException($"[传送员] deliverId={deliverId}({name}) 的 toNpcId={toNpcId} 没有摆放点");
                }

                NPCPlacement placement = placements[0];
                toMapId = placement.MapId;
                x = placement.X;
                y = placement.Y;
            }
            else
            {
                throw new InvalidOperationException($"[传送员] deliverId={deliverId}({name}) 既没有 toMapId 也没有 toNpcId");
            }

            Map map = Envir.GetMap(toMapId);
            if (map == null)
            {
                throw new InvalidOperationException($"[传送员] deliverId={deliverId}({name}) 指向地图 {toMapId} 不存在");
            }

            Point location = new Point(x, y);
            if (x < 0 || y < 0 || !map.ValidPoint(location))
            {
                // deliver 未配坐标（或无出生点的地图）：按原版“进图默认落点”处理——无 SafeZone 时取地图中心附近第一个可行走点。
                location = FindDeliverLandingPoint(map);
            }
            if (!map.ValidPoint(location))
            {
                throw new InvalidOperationException($"[传送员] deliverId={deliverId}({name}) 在地图 {toMapId} 找不到可落地的坐标");
            }

            MessageQueue.Enqueue($"[传送员诊断] deliverId={deliverId} name={name} map={toMapId} pos={location.X},{location.Y}");

            // 死亡是唯一需要拦下的状态，且必须给玩家可见反馈；不再用 ActionTime 静默 return。
            if (Dead)
            {
                ReceiveChat("死亡状态无法传送。", ChatType.System);
                return;
            }

            // 原始传奇 deliverToFindNpc：只有配置了 cost 才校验/扣消耗（"物品id#数量"）。
            // 传送员条目的 cost 是 "8015#1"（小飞鞋）；圣域幻境等 deliver 条目没有 cost，直接传送不扣道具。
            // 其它消耗品（玛雅卷轴 8245、金币 41#xxx 等）沿用既有约定只展示不扣，避免静默拦截。
            if (!string.IsNullOrWhiteSpace(row.cost))
            {
                string[] costParts = row.cost.Split('#');
                int costItemIndex = costParts.Length > 0 && int.TryParse(costParts[0], out int parsedItem) ? parsedItem : 0;
                int costCount = costParts.Length > 1 && int.TryParse(costParts[1], out int parsedCount) ? parsedCount : 1;

                if (costItemIndex == FlyingBootsIndex)
                {
                    UserItem boots = null;
                    for (int i = 0; i < Info.Inventory.Length; i++)
                    {
                        UserItem item = Info.Inventory[i];
                        if (item != null && item.Info != null && item.Info.Index == FlyingBootsIndex)
                        {
                            boots = item;
                            break;
                        }
                    }
                    if (boots == null)
                    {
                        ReceiveChat("没有小飞鞋，无法传送。", ChatType.System);
                        return;
                    }
                    ConsumeItem(boots, (byte)Math.Min(costCount, byte.MaxValue));
                }
            }

            Teleport(map, location);
            ReceiveChat($"已传送至 {name}", ChatType.System);
        }
    }
}
