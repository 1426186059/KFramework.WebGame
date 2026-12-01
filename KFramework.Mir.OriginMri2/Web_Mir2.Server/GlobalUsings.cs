// 配置表 DTO 统一在共享工程 Web_Mir2.Shared；服务端运行时类为 Server.MirDatabase.*RunItem。
global using System.Drawing;
// 共享协议源的商城/物品载荷字段用统一别名，服务端绑定业务 RunItem。
global using PacketGameShopItem = Server.MirDatabase.GameShopItemRunItem;
global using PacketItemInfo = Server.MirDatabase.ItemInfoRunItem;
// 协议源按平台绑定的物品类型；同时消歧共享静态 DTO 与服务端的同名类型。
global using ItemInfoTable = Server.MirDatabase.ItemInfoRunItem;
global using DropInfo = Server.MirDatabase.DropInfo;
global using NPCPlacement = Server.MirDatabase.NPCPlacement;
// 静态配置表 DTO 来自共享工程，运行期对象是同名的 *RunItem。
global using QuestInfoTable = Web_Mir2.Shared.QuestInfoTable;
// RespawnSave 已随刷新定时器表移入共享工程。
global using RespawnSave = Web_Mir2.Shared.RespawnSave;
