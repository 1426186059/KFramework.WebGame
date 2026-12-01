// 原始页游玩家分层模型解算：给定某装备槽的【页游物品 id】，查 cm.item[col17] 得外观模型号。
// 对应页游 Logic.getEquipId / getModleBySex：col17 形如 "男/女"，女取后半、男取前半；无 "/" 视为通用单号。
using System;
using System.Collections.Generic;

namespace Client.MirObjects
{
    internal static class Mir2OriginModelResolver
    {
        public static int GetModel(int pgItemId, bool female, int fallback)
        {
            if (pgItemId <= 0) return fallback;

            // 从本地 ItemInfo.json 的 OriginModel 列读（= 1config.item[col17]，随配置更新，无需重编译）。
            if (!ExcelTableMgr.TryGetItem(pgItemId, out var item) || item == null ||
                string.IsNullOrEmpty(item.OriginModel)) return fallback;
            string s = item.OriginModel;

            int slash = s.IndexOf('/');
            string pick = slash < 0 ? s : (female ? s.Substring(slash + 1) : s.Substring(0, slash));
            return int.TryParse(pick, out var m) ? m : fallback;
        }

        /// <summary>按性别取模型号；若该性别的站立帧元数据始终拉不到，回落到另一性别的号。
        /// 帧元数据是异步加载的，未就绪时直接返回主性别号，等就绪后由 PosVersion 触发重算。</summary>
        public static int GetAvailableModel(int pgItemId, bool female, int fallback)
        {
            int primary = GetModel(pgItemId, female, fallback);
            if (primary > 0 && Mir2OriginUIModel.HasModelPos(primary)) return primary;

            int other = GetModel(pgItemId, !female, 0);
            if (other > 0 && Mir2OriginUIModel.HasModelPos(other)) return other;

            return primary > 0 ? primary : (other > 0 ? other : fallback);
        }

        private static string TitleModelText(System.Text.Json.JsonElement el)
        {
            if (el.ValueKind == System.Text.Json.JsonValueKind.String) return el.GetString() ?? "";
            if (el.ValueKind == System.Text.Json.JsonValueKind.Number) return el.GetRawText();
            return "";
        }

        // 页游 cm.title[id].model（称号/足迹/法阵/羽翼...，type 区分）：同样 "男/女" 或单号。
        // 运行时读 5config.title（ExcelTableMgr 已随 5config 分片加载），不再内嵌静态字典。
        public static int GetTitleModel(int pgTitleId, bool female, int fallback)
        {
            if (pgTitleId <= 0) return fallback;
            // 服务端统一 DTO：title 字典键为 string，model 为 JsonElement（数字/字符串混用）。
            Dictionary<string, TitleTable> titles = ExcelTableMgr._config5?.title;
            if (titles == null || !titles.TryGetValue(pgTitleId.ToString(), out var t) || t == null) return fallback;
            string s = TitleModelText(t.model);
            if (string.IsNullOrEmpty(s)) return fallback;
            int slash = s.IndexOf('/');
            string pick = slash < 0 ? s : (female ? s.Substring(slash + 1) : s.Substring(0, slash));
            return int.TryParse(pick, out var m) ? m : fallback;
        }
    }
}
