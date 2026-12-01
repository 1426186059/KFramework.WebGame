using System.Text.Json.Serialization;

namespace Web_Mir2.Shared.ExcelTable_OriginMir2.Config
{
    // 5config.skill：技能表，key = 技能 id（Spell id）。
    public class OriginSkillTable
    {
        [JsonPropertyName("id")] public int id { get; set; } // 技能 id（与服务端 Spell 枚举同值；DTO 不依赖协议枚举程序集）
        [JsonPropertyName("name")] public string name { get; set; } = ""; // 技能名
        [JsonPropertyName("icon")] public string icon { get; set; } = ""; // 图标
        [JsonPropertyName("cls")] public int cls { get; set; } // 职业（1战 2法 3道）
        [JsonPropertyName("career")] public int career { get; set; } // 职业（备用）
        [JsonPropertyName("isshow")] public int isshow { get; set; } // 是否玩家可见（1=可见）
        [JsonPropertyName("condition")] public int condition { get; set; } // 学习条件（10000+等级）
        [JsonPropertyName("conditionText")] public string conditionText { get; set; } = ""; // 条件显示文本
        // 原始传奇 5config.skill.handlerType：技能效果处理器类型（JS 里 Gd.skill 按此分派结算逻辑）。
        // 权威取值（按 5config 玩家可见技能归类）：
        //   1  = 标准伤害：普攻/火球/雷电/冰咆哮/灵魂火符/半月/烈火/神龙系列等，直接对目标造成伤害；
        //   3  = 自身状态/召唤：魔法盾/治愈/召唤骷髅/神兽/隐身/幽灵盾/无极真气等（多与 targetType=3 相伴）；
        //   4  = 持续区域：火墙/流星火雨/狂雷紫电，在地面留下持续伤害区；
        //   5  = 冲撞位移：野蛮冲撞（撞开目标并位移）；
        //   7  = 推开：抗拒火环（把周围目标推开）；
        //   8  = 突进斩：十步一杀（瞬移到目标并斩击）；
        //   10 = 直线穿刺：刺杀剑术（隔位破防，maxtarget=2）；
        //   12 = 直线蓄力斩：开天斩/逐日剑法/地狱火/疾光电影（远距离直线高伤）；
        //   13 = 纯被动属性：基本剑术/精神力战法/护体神盾（passive=1，无主动施法）；
        //   14 = 普攻触发被动：攻杀剑术（passive=1，随普通攻击按概率/配置触发额外伤害）。
        // 注意：handlerType 描述"效果怎么结算"，与 action（随攻击/独立施法）、passive（是否被动）是三个独立维度，
        //       判定被动要看 passive，判定随攻击施放看 action（见下）。
        [JsonPropertyName("handlerType")] public int handlerType { get; set; }
        [JsonPropertyName("targetType")] public int targetType { get; set; } // 目标类型（3=自身增益）
        [JsonPropertyName("aoe")] public int aoe { get; set; } // 是否群攻
        [JsonPropertyName("maxtarget")] public int maxtarget { get; set; } // 最大目标数
        [JsonPropertyName("canup")] public int canup { get; set; } // 可否升级
        // passive=1 表示被动技能（不能主动释放）：基本剑术/攻杀/狮子吼/困龙诀/精神力战法/护体神盾等。
        // 被动中只有 handlerType=14（攻杀）会随普攻触发伤害；其余（如基本剑术 handlerType=13）仅提供属性加成。
        // 判定"是否被动"只看本字段，不要用 handlerType 或下面的 action 推断。
        [JsonPropertyName("passive")] public int passive { get; set; }
        // 原始传奇 5config.skill.action：施法动作类型，JS 的 useSkill 用它决定角色播放哪种动作：
        //   0 = 随攻击施放（战士系：普攻/基本剑术/攻杀/刺杀/半月/烈火/开天斩/逐日/十步一杀/野蛮冲撞）；
        //   1 = 独立施法（站定念咒：火球/雷电/魔法盾/治愈/召唤等法师道士技能）；
        //   2 = 独立施法·远程版（isshow=0 的怪物/AI 技能配置 101000~309000，如雷电术/灵魂火符/召唤神兽）。
        // 判定"技能是否随攻击发出"看本字段；注意服务端是否结算还要看 Attack/Magic 的 switch 是否支持该 Spell。
        [JsonPropertyName("action")] public int action { get; set; }
        [JsonPropertyName("hurtDelay")] public int hurtDelay { get; set; } // 伤害延迟
        [JsonPropertyName("cdTime")] public int cdTime { get; set; } // 冷却时间
        [JsonPropertyName("commonCd")] public int commonCd { get; set; } // 公共冷却
        [JsonPropertyName("releaseDis")] public int releaseDis { get; set; } // 施法距离
        [JsonPropertyName("releaseDis2")] public int releaseDis2 { get; set; } // 施法距离2
        [JsonPropertyName("releaseType")] public int releaseType { get; set; } // 施法类型
        [JsonPropertyName("areaDir")] public int areaDir { get; set; } // 区域方向
        [JsonPropertyName("areaDis")] public int areaDis { get; set; } // 区域距离
        [JsonPropertyName("params")] public int @params { get; set; } // 技能参数
        [JsonPropertyName("index")] public int index { get; set; } // 技能索引
        // 原始配置有 4 条显式 isAuto:null，用 int? 避免整表反序列化失败
        [JsonPropertyName("isAuto")] public int? isAuto { get; set; } // 是否自动（可为 null）
        [JsonPropertyName("notargeteff")] public int notargeteff { get; set; } // 无目标特效
        [JsonPropertyName("tips1")] public string tips1 { get; set; } = ""; // 提示文本
        [JsonPropertyName("piaozi")] public string piaozi { get; set; } = ""; // 飘字文本
    }
}
