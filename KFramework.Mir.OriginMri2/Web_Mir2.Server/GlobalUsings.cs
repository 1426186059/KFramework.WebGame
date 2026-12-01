// 配置表 DTO 统一在共享工程 Web_Mir2.Shared；服务端运行时类为 Server.MirDatabase.*RunItem。
global using System.Drawing;
global using Web_Mir2.Shared;
// 共享协议源的商城/物品载荷字段用统一别名，服务端绑定业务 RunItem。
global using PacketGameShopItem = Server.MirDatabase.GameShopItemRunItem;
global using PacketItemInfo = Server.MirDatabase.ItemInfoRunItem;
// 服务端既有代码里的 DropInfo/NPCPlacement 指运行时类型；静态 DTO 由 Web_Mir2.Shared 直接提供。
global using DropInfo = Server.MirDatabase.DropInfo;
global using NPCPlacement = Server.MirDatabase.NPCPlacement;
// Stats/Stat 统一使用共享实现（服务端 Library/Data/Stat.cs 里的重复定义已删除）。
global using Stats = Web_Mir2.Shared.Stats;
global using Stat = Web_Mir2.Shared.Stat;
global using StatFormula = Web_Mir2.Shared.StatFormula;
// RespawnSave 已随刷新定时器表移入共享工程。
global using RespawnSave = Web_Mir2.Shared.RespawnSave;
