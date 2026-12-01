// ExcelTableMgr 的“模型×动作”查询扩展。
// 把原来 (long)model * 1000 + action 这种把二维（模型/动作）硬塞进一维 long 键的 hack，
// 改为直接按 model + action 两个参数从 2config.modelInfo（model→action→记录）查询。
using Web_Mir2.Shared.ExcelTable_OriginMir2.Config;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

public static partial class ExcelTableMgr
{
    /// <summary>取某模型某动作的模型信息（standx/standy/intval/totaldir）。查不到返回 false。</summary>
    public static bool TryGetModelInfo(int model, int action, [NotNullWhen(true)] out ModelInfoTable? info)
    {
        info = null;
        if (_config2?.modelInfo == null) return false;
        if (!_config2.modelInfo.TryGetValue(model.ToString(), out var byAction) || byAction == null) return false;
        if (!byAction.TryGetValue(action.ToString(), out var src) || src == null) return false;
        // 服务端移植 DTO（ExcelConfig.OriginModelInfoTable）→ 客户端 ModelInfoTable，字段一一对应。
        info = new ModelInfoTable
        {
            id = src.id, action = src.action, intval = src.intval,
            totaldir = src.totaldir, standx = src.standx, standy = src.standy
        };
        return true;
    }

    /// <summary>
    /// 取某地图的背景音乐 fileId（5config.soundnormal[type=3][地图id].file）。
    /// 原始传奇 JS：AudioManager.playNormal(3, gd.map.curMapId) → soundnormal["3"][地图id].file，
    /// 再由 ResUrl.url(file,15) 得到 audio/{file}.mp3。无配置返回 false。
    /// </summary>
    public static bool TryGetMapBgm(int mapIndex, out int fileId)
    {
        fileId = 0;
        if (_config5?.soundnormal == null) return false;
        if (!_config5.soundnormal.TryGetValue("3", out var byIndex) || byIndex == null) return false;
        if (!byIndex.TryGetValue(mapIndex.ToString(), out var rec) || rec == null || rec.file <= 0) return false;
        fileId = rec.file;
        return true;
    }

    /// <summary>取某技能特效的定义（5config.effect：model/action/dir/intval/blendmode）。查不到返回 false。</summary>
    public static bool TryGetEffect(int effectId, [NotNullWhen(true)] out EffectTable? effect)
    {
        effect = null;
        if (_config5?.effect == null) return false;
        return _config5.effect.TryGetValue(effectId.ToString(), out effect) && effect != null;
    }

    /// <summary>
    /// 取 buff 的持续特效时序（5config.bufferEffects[buffeffect]）。
    /// 这是 efftype=1 的特效链路：原始 JS ARpgBuffManager.addBuff 里
    /// cm.bufferEffects[n.buffeffect] → addEntityEffect(e,effect,x,y,-1,pos,delaytime)，
    /// 第 5 参 -1=无限循环，hasEff(eid) 防重复挂；removeBuff 时 die+removeEffect 销毁。
    /// 与 efftype=0 的一次性施法特效 skillEffects 是两条独立链路，不要混用。
    /// 表内每条仍然是 type=1（挂目标/角色），pos 只决定 layer。
    /// </summary>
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

    /// <summary>
    /// 按技能图标 + 运行时等级取对应 buff 的 buffeffect id。原始 JS 的 buff 由服务端下发 buffId，
    /// 客户端这里从 5config.buff 反查（name 末尾数字=配置等级，icon=技能图标），避免硬编码 buff id。
    /// 注意运行时 Level 是 0 起（Crystal MagicInfo.Level 0~7），buff name 的配置等级是 1 起，故 +1。
    /// </summary>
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

    /// <summary>
    /// 按技能 id 取该技能命中时挂在目标身上的 buff 持续特效（efftype=1 链路）：
    ///   5config.skill[skillId].params → 5config.buff[params].buffeffect → 5config.bufferEffects[buffeffect]。
    /// 原始 JS：技能命中包 bufferList 带 buffid，ARpgBuffManager.addBuff 对目标挂
    /// addEntityEffect(bufferEffects[buffeffect].effect, x, y, -1, ...) 循环特效，buff 到时移除。
    /// 本工程服务端不下发该显示 buff，客户端按配置反查本地播放（全表仅狂雷紫电 12161 走此链）。
    /// totalTimeOut = buff 总时长(ms)，用于 RepeatUntil 让落雷在 buff 结束时停止。
    /// </summary>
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

    /// <summary>
    /// 按 buff 显示名（buffName，如 "火墙Lv1"）取 buffeffect id。
    /// 用于火墙这类"地面持续区域"技能：服务端下发的是 SpellObject 不是 AddBuff，
    /// 客户端只能从 5config.buff 反查其持续特效走哪条 bufferEffects 链路。
    /// </summary>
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

    /// <summary>取战斗飘血配置（5config.damage），原始 BloodMovie.showBloodEffect 的数据源。</summary>
    public static bool TryGetDamage(int Piaozi_DamageId, [NotNullWhen(true)] out DamageTable? damage)
    {
        damage = null;
        if (_config5?.damage == null) return false;
        return _config5.damage.TryGetValue(Piaozi_DamageId.ToString(), out damage) && damage != null;
    }

    /// <summary>
    /// 按玩家运行等级（0 起）取技能特效时序。
    /// 2config.skills_condition 的等级是 1 起，所以这里统一 +1 后再查表；
    /// Level=0（未升过级）对应配置 Lv1。
    /// </summary>
    public static bool TryGetSkillEffects(int skillId, int runtimeLevel, [NotNullWhen(true)] out List<SkillEffectTable>? list)
    {
        return TryGetSkillEffectsByConfigLevel(skillId, Math.Max(1, runtimeLevel + 1), out list);
    }

    /// <summary>
    /// 按原始配置等级（1 起）取技能特效时序：
    ///   JS initEffects(): o = cm.skills_condition[skillid][level]; s = cm.skillEffects[o.effLevelID];
    /// 调用方清楚自己拿的是配置等级时用这个，避免二次 +1。查不到返回 false。
    /// </summary>
    public static bool TryGetSkillEffectsByConfigLevel(int skillId, int configLevel, [NotNullWhen(true)] out List<SkillEffectTable>? list)
    {
        list = null;
        if (_config2?.skills_condition == null || _config5?.skillEffects == null) return false;

        int effectLevel = Math.Max(1, configLevel);
        if (!_config2.skills_condition.TryGetValue(skillId.ToString(), out var byLevel) || byLevel == null) return false;
        if (!byLevel.TryGetValue(effectLevel.ToString(), out var cond) || cond == null || cond.effLevelID <= 0) return false;

        return _config5.skillEffects.TryGetValue(cond.effLevelID.ToString(), out list) && list != null && list.Count > 0;
    }

    /// <summary>
    /// 取技能在当前等级的 rate（2config.skills_condition[技能id][等级].rate，万分比伤害倍率，10000=1.0 倍）。
    /// 注意：这是伤害倍率，不是施法概率；自动战斗当前不使用它。查不到/为 0 时回落到 10000。
    /// </summary>
    public static int GetSkillRate(int skillId, int level)
    {
        if (_config2?.skills_condition == null) return 10000;
        if (!_config2.skills_condition.TryGetValue(skillId.ToString(), out var byLevel) || byLevel == null) return 10000;
        int effectLevel = Math.Max(1, level);
        if (!byLevel.TryGetValue(effectLevel.ToString(), out var cond) || cond == null) return 10000;
        return cond.rate > 0 ? cond.rate : 10000;
    }

    /// <summary>
    /// 升到指定原始等级需要的玩家等级：2config.skills_condition[skillId][level].condition（10000+N 表示 N 级）。
    /// 查不到返回 0。
    /// </summary>
    public static int GetSkillNeedLevel(int skillId, int level)
    {
        if (_config2?.skills_condition == null) return 0;
        if (!_config2.skills_condition.TryGetValue(skillId.ToString(), out var byLevel) || byLevel == null) return 0;
        if (!byLevel.TryGetValue(level.ToString(), out var cond) || cond == null) return 0;
        if (!int.TryParse(cond.condition, out int value)) return 0;
        return value >= 10000 ? value - 10000 : value;
    }

    /// <summary>
    /// 升到指定原始等级需要的熟练度：2config.skills_condition[skillId][level].skilled，取 & 前的数字。
    /// 查不到返回 0。
    /// </summary>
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

    /// <summary>取 2config.skills_condition 记录；查不到返回 false。</summary>
    public static bool TryGetSkillCondition(int skillId, int level, out SkillConditionTable cond)
    {
        cond = null;
        if (_config2?.skills_condition == null) return false;
        if (!_config2.skills_condition.TryGetValue(skillId.ToString(), out var byLevel) || byLevel == null) return false;
        return byLevel.TryGetValue(level.ToString(), out cond) && cond != null;
    }

    /// <summary>取 5config.skill 静态记录；查不到返回 false。</summary>
    public static bool TryGetSkill(int skillId, out SkillTable skill)
    {
        skill = null;
        if (_config5?.skill == null) return false;
        return _config5.skill.TryGetValue(skillId.ToString(), out skill) && skill != null;
    }

    /// <summary>技能名：5config.skill.name。</summary>
    public static string GetSkillName(int skillId)
    {
        return TryGetSkill(skillId, out SkillTable skill) ? skill.name : "";
    }

    /// <summary>动作类型：5config.skill.action（原始 JS attackBusy(0==action)：0→锁400ms，1→锁510ms）。</summary>
    public static int GetSkillAction(int skillId)
    {
        return TryGetSkill(skillId, out SkillTable skill) ? skill.action : 0;
    }

    /// <summary>技能图标号：5config.skill.icon。</summary>
    public static string GetSkillIcon(int skillId)
    {
        return TryGetSkill(skillId, out SkillTable skill) ? skill.icon : "";
    }

    /// <summary>技能面板排序号：5config.skill.index。</summary>
    public static int GetSkillIndex(int skillId)
    {
        return TryGetSkill(skillId, out SkillTable skill) ? skill.index : 0;
    }

    /// <summary>目标类型：5config.skill.targetType（3=自身增益）。</summary>
    public static byte GetSkillTargetType(int skillId)
    {
        return (byte)(TryGetSkill(skillId, out SkillTable skill) ? skill.targetType : 0);
    }

    /// <summary>是否需要指向目标：5config.skill.releaseType==1。</summary>
    public static bool GetSkillNeedTarget(int skillId)
    {
        return TryGetSkill(skillId, out SkillTable skill) && skill.releaseType == 1;
    }

    /// <summary>施法距离：5config.skill.releaseDis（0=不限距离）。</summary>
    public static byte GetSkillRange(int skillId)
    {
        return (byte)Math.Clamp(TryGetSkill(skillId, out SkillTable skill) ? skill.releaseDis : 0, 0, byte.MaxValue);
    }

    /// <summary>公共冷却标记：5config.skill.commonCd。</summary>
    public static byte GetSkillCommonCd(int skillId)
    {
        return (byte)(TryGetSkill(skillId, out SkillTable skill) ? skill.commonCd : 0);
    }

    /// <summary>当前等级 MP 消耗：2config.skills_condition[skillId][level].mpCost。</summary>
    public static int GetSkillMpCost(int skillId, int level)
    {
        if (_config2?.skills_condition == null) return 0;
        if (!_config2.skills_condition.TryGetValue(skillId.ToString(), out var byLevel) || byLevel == null) return 0;
        int effectLevel = Math.Max(1, level);
        if (!byLevel.TryGetValue(effectLevel.ToString(), out var cond) || cond == null) return 0;
        return cond.mpCost;
    }

    /// <summary>技能面板说明正文：2config.skills_condition[skillId][1].show。</summary>
    public static string GetSkillShow(int skillId)
    {
        if (_config2?.skills_condition == null) return "";
        if (!_config2.skills_condition.TryGetValue(skillId.ToString(), out var byLevel) || byLevel == null) return "";
        if (!byLevel.TryGetValue("1", out var cond) || cond == null) return "";
        return cond.show;
    }

    /// <summary>技能归属特效 id 列表：从当前等级 effLevelID → 5config.skillEffects 展开并去重。</summary>
    public static int[] GetSkillEffectIds(int skillId, int level)
    {
        if (!TryGetSkillEffects(skillId, level, out List<SkillEffectTable> effects)) return new int[0];

        var ids = new HashSet<int>();
        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i].effect > 0)
            {
                ids.Add(effects[i].effect);
            }
        }
        var result = new List<int>(ids);
        return result.ToArray();
    }

    /// <summary>取某模型登记的动作号列表（用于预加载/遍历方向）。查不到或为空返回 false。</summary>
    public static bool TryGetModelActions(int model, [NotNullWhen(true)] out List<int>? actions)
    {
        actions = null;
        if (_config2?.modelInfo == null) return false;
        if (!_config2.modelInfo.TryGetValue(model.ToString(), out var byAction) || byAction == null) return false;
        var list = new List<int>();
        foreach (var kv in byAction)
            if (kv.Value != null && int.TryParse(kv.Key, out int actionId)) list.Add(actionId);
        if (list.Count == 0) return false;
        actions = list;
        return true;
    }
}
