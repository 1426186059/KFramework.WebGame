using System;
using System.Collections.Generic;
using Web_Mir2.Shared.ExcelTable_OriginMir2;
using Web_Mir2.Shared.ExcelTable_OriginMir2.Config;
using Server.ExcelConfig;

namespace Server.MirEnvir
{
    // 技能表完全来自原始传奇 5config.skill：运行时直接持有 OriginSkillTable 本体，
    // 没有任何派生配置表、没有数值转换。战斗数值按需直接读 2config.skills_condition。
    public partial class Envir
    {
        /// <summary>直接把已加载的原始 5config.skill 记录装进 MagicInfoList（不读 MagicInfo.json）。</summary>
        private void BuildMagicInfoListFromOrigin(OriginMir2Config5 cfg5)
        {
            MagicInfoList = new List<OriginSkillTable>();
            if (cfg5 == null || cfg5.skill == null)
            {
                throw new InvalidOperationException("[技能表] 原始 5config.skill 未加载");
            }

            foreach (KeyValuePair<string, OriginSkillTable> kv in cfg5.skill)
            {
                if (kv.Value == null)
                {
                    throw new InvalidOperationException($"[技能表] 原始 5config.skill[{kv.Key}] 记录为空");
                }

                MagicInfoList.Add(kv.Value);
            }

            MagicInfoList.Sort((a, b) => ((int)a.id).CompareTo((int)b.id));
            OriginSkillData.BuildEffectIndex(cfg5);
            MessageQueue.Enqueue($"[技能表] 原始传奇配置表直读 {MagicInfoList.Count} 条技能（5config.skill）");
        }
    }
}
