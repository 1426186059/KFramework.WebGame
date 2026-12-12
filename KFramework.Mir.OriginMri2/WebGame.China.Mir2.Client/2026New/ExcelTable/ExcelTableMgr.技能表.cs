using System.Diagnostics.CodeAnalysis;
using Web_Mir2.Shared;

// 调用方法按功能拆分；集合定义在主文件 ExcelTableMgr.cs。
public static partial class ExcelTableMgr
{
    public static bool TryGetDamage(int Piaozi_DamageId, [NotNullWhen(true)] out DamageTable? damage)
    {
        damage = null;
        if (_config5?.damage == null) return false;
        return _config5.damage.TryGetValue(Piaozi_DamageId.ToString(), out damage) && damage != null;
    }

    public static int GetSkillNeedLevel(int skillId, int level)
    {
        if (_config2?.skills_condition == null) return 0;
        if (!_config2.skills_condition.TryGetValue(skillId.ToString(), out var byLevel) || byLevel == null) return 0;
        if (!byLevel.TryGetValue(level.ToString(), out var cond) || cond == null) return 0;
        if (!int.TryParse(cond.condition, out int value)) return 0;
        return value >= 10000 ? value - 10000 : value;
    }

    public static int GetSkillNeedExp(int skillId, int level)
    {
        if (_config2?.skills_condition == null) return 0;
        if (!_config2.skills_condition.TryGetValue(skillId.ToString(), out var byLevel) || byLevel == null) return 0;
        if (!byLevel.TryGetValue(level.ToString(), out var cond) || cond == null) return 0;

        string text = cond.skilled;
        if (string.IsNullOrEmpty(text)) return 0;

        int amp = text.IndexOf('&');
        if (amp >= 0)
        {
            text = text[..amp];
        }
        return int.TryParse(text, out int value) ? value : 0;
    }

    public static bool TryGetSkillCondition(int skillId, int level, out SkillConditionTable cond)
    {
        cond = null;
        if (_config2?.skills_condition == null) return false;
        if (!_config2.skills_condition.TryGetValue(skillId.ToString(), out var byLevel) || byLevel == null) return false;
        return byLevel.TryGetValue(level.ToString(), out cond) && cond != null;
    }

    public static bool TryGetSkill(int skillId, out SkillTable skill)
    {
        skill = null;
        if (_config5?.skill == null) return false;
        return _config5.skill.TryGetValue(skillId.ToString(), out skill) && skill != null;
    }

    public static int GetSkillAction(int skillId)
    {
        return TryGetSkill(skillId, out SkillTable skill) ? skill.action : 0;
    }

    public static string GetSkillShow(int skillId)
    {
        if (_config2?.skills_condition == null) return "";
        if (!_config2.skills_condition.TryGetValue(skillId.ToString(), out var byLevel) || byLevel == null) return "";
        if (!byLevel.TryGetValue("1", out var cond) || cond == null) return "";
        return cond.show;
    }

}
