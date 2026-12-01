// 配置表 DTO 分两个命名空间：
//   Server.ExcelConfig = 服务端业务表（Server/ExcelConfig/：ItemInfo/MonsterInfo/NPCInfo/QuestInfo 等）；
//   ExcelConfig        = 原始传奇配置表（Server/ExcelConfig_OriginMir2/，与客户端 2026New/OriginConfig/ 同一套，
//                        两边命名空间统一为 ExcelConfig，DTO 可直接对照移植）。
global using System.Drawing;
global using Server.ExcelConfig;
global using ExcelConfig;
// 共享协议源里的商城物品字段用统一别名，服务端绑定业务配置表，客户端绑定包内数据类。
global using PacketGameShopItem = Server.ExcelConfig.GameShopItemTable;
