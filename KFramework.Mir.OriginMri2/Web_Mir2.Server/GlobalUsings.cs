// 配置表 DTO 统一在共享工程 Web_Mir2.Shared；服务端运行时类为 Server.MirDatabase.*RunItem。
global using System.Drawing;
global using Web_Mir2.Shared;
// 共享协议源的商城/物品载荷字段用统一别名，服务端绑定业务 RunItem。
global using PacketGameShopItem = Server.MirDatabase.GameShopItemRunItem;
global using PacketItemInfo = Server.MirDatabase.ItemInfoRunItem;
// DropInfo 指服务端运行时类型；NPCPlacement 是 JSON 配置数据单元，统一用共享工程定义。
global using DropInfo = Server.MirDatabase.DropInfo;
global using NPCPlacement = Web_Mir2.Shared.NPCPlacement;
// Stats/StatFormula 为服务端本地实现（Library/Data/Stats.cs）；Stat 仍在共享工程供运行期使用，配置表属性直接用 int 键字典。
global using Stats = Web_Mir2.Shared.Stats;
global using Stat = Web_Mir2.Shared.Stat;
global using StatFormula = Web_Mir2.Shared.StatFormula;
// RespawnSave 已随刷新定时器表移入共享工程。
global using RespawnSave = Web_Mir2.Shared.RespawnSave;
