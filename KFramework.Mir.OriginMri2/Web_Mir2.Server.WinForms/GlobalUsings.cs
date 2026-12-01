// 运行时配置表使用 Server.MirDatabase.*RunItem；静态配置 DTO 仅在需要的文件中显式 using Web_Mir2.Shared。
// Stat/Stats 已在共享工程统一定义（服务端原 Library/Data/Stat.cs 重复定义已删除）。
global using Stat = Web_Mir2.Shared.Stat;
global using StatFormula = Web_Mir2.Shared.StatFormula;
