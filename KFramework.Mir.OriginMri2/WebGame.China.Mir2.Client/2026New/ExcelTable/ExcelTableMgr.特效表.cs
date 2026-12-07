using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Web_Mir2.Shared;

// 调用方法按功能拆分；集合定义在主文件 ExcelTableMgr.cs。
public static partial class ExcelTableMgr
{
    private static Dictionary<int, List<OriginStageEffectTable>> _stageEffectsByMap;

    /// <summary>取某张地图的全部场景特效（0config.stageeffect，按 stageid 分组缓存）。</summary>
    public static IReadOnlyList<OriginStageEffectTable> GetStageEffects(int mapId)
    {
        if (_config0?.stageeffect == null) return System.Array.Empty<OriginStageEffectTable>();
        if (_stageEffectsByMap == null)
        {
            var grouped = new Dictionary<int, List<OriginStageEffectTable>>();
            foreach (var kv in _config0.stageeffect)
            {
                var s = kv.Value;
                if (s == null || s.stageid <= 0) continue;
                if (!grouped.TryGetValue(s.stageid, out var list))
                    grouped[s.stageid] = list = new List<OriginStageEffectTable>();
                list.Add(s);
            }
            _stageEffectsByMap = grouped;
        }
        return _stageEffectsByMap.TryGetValue(mapId, out var result)
            ? result : System.Array.Empty<OriginStageEffectTable>();
    }

    public static bool TryGetEffect(int effectId, [NotNullWhen(true)] out EffectTable? effect)
    {
        effect = null;
        if (_config5?.effect == null) return false;
        return _config5.effect.TryGetValue(effectId.ToString(), out effect) && effect != null;
    }

    public static bool TryGetBufferEffects(int buffeffect, [NotNullWhen(true)] out List<SkillEffectTable>? list)
    {
        list = null;
        if (_config5?.bufferEffects == null) return false;
        if (!_config5.bufferEffects.TryGetValue(buffeffect.ToString(), out var src) || src == null || src.Count == 0) return false;
        // 服务端移植 DTO：bufferEffects 用独立 OriginBufferEffectTable；客户端旧签名统一用 SkillEffectTable，
        // 这里按共同字段转换（buffer 表特有的 sound/efftype 在客户端特效逻辑里不用）。
        list = src.Select(ToSkillEffect).ToList();
        return true;
    }

    private static SkillEffectTable ToSkillEffect(OriginBufferEffectTable b)
    {
        return new SkillEffectTable
        {
            id = b.id, skillid = b.skillid, effect = b.effect, efftype = b.efftype,
            type = b.type, delaytime = b.delaytime, pos = b.pos, x = b.x, y = b.y,
            front = b.front, param = b.param, sound = b.sound
        };
    }

    public static bool TryGetBuffEffectBySkillIconAndLevel(int skillIcon, int runtimeLevel, out int buffeffect)
    {
        buffeffect = 0;
        if (_config5?.buff == null) return false;
        int configLevel = Math.Max(1, runtimeLevel + 1);
        foreach (var kv in _config5.buff)
        {
            var b = kv.Value;
            if (b == null || b.icon != skillIcon.ToString() || b.buffeffect <= 0) continue;
            // name 形如 "魔法盾5"：末尾必须恰好是配置等级数字（如 "魔法盾1" 不能匹配 "魔法盾11"）
            string suffix = configLevel.ToString();
            if (!b.name.EndsWith(suffix, System.StringComparison.Ordinal)) continue;
            if (b.name.Length > suffix.Length && char.IsDigit(b.name[b.name.Length - suffix.Length - 1])) continue;
            buffeffect = b.buffeffect;
            return true;
        }
        return false;
    }

    public static bool TryGetSkillBufferEffects(int skillId, [NotNullWhen(true)] out List<SkillEffectTable>? list, out int totalTimeOut)
    {
        list = null;
        totalTimeOut = 0;
        if (_config5?.skill == null || _config5.buff == null || _config5.bufferEffects == null) return false;
        if (!_config5.skill.TryGetValue(skillId.ToString(), out var skill) || skill == null || skill.@params <= 0) return false;
        if (!_config5.buff.TryGetValue(skill.@params.ToString(), out var buff) || buff == null || buff.buffeffect <= 0) return false;
        if (!_config5.bufferEffects.TryGetValue(buff.buffeffect.ToString(), out var src) || src == null || src.Count == 0) return false;
        list = src.Select(ToSkillEffect).ToList();
        totalTimeOut = buff.totalTime;
        return true;
    }

    public static bool TryGetBuffEffectByBuffName(string buffName, out int buffeffect)
    {
        buffeffect = 0;
        if (_config5?.buff == null) return false;
        foreach (var kv in _config5.buff)
        {
            var b = kv.Value;
            if (b == null || b.buffeffect <= 0) continue;
            if (!string.Equals(b.buffName, buffName, System.StringComparison.Ordinal)) continue;
            buffeffect = b.buffeffect;
            return true;
        }
        return false;
    }

    public static bool TryGetSkillEffects(int skillId, int runtimeLevel, [NotNullWhen(true)] out List<SkillEffectTable>? list)
    {
        return TryGetSkillEffectsByConfigLevel(skillId, Math.Max(1, runtimeLevel + 1), out list);
    }

    public static bool TryGetSkillEffectsByConfigLevel(int skillId, int configLevel, [NotNullWhen(true)] out List<SkillEffectTable>? list)
    {
        list = null;
        if (_config2?.skills_condition == null || _config5?.skillEffects == null) return false;

        int effectLevel = Math.Max(1, configLevel);
        if (!_config2.skills_condition.TryGetValue(skillId.ToString(), out var byLevel) || byLevel == null) return false;
        if (!byLevel.TryGetValue(effectLevel.ToString(), out var cond) || cond == null || cond.effLevelID <= 0) return false;

        return _config5.skillEffects.TryGetValue(cond.effLevelID.ToString(), out list) && list != null && list.Count > 0;
    }

}
