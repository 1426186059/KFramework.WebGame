using System.Text.Json.Serialization;

namespace Web_Mir2.Shared
{
    // 5config.skill：技能主表，key = 技能 id（如 "12091" 火墙），value 的 id 与 key 相同。
    // 这是《原始传奇》客户端 cm.skill / 服务端技能结算的共同数据源，字段单位约定：
    //   · 距离 = 地图格（原版一格 = MAP_GRID_WIDTH 48 × MAP_GRID_HEIGHT 32 像素），不是像素；
    //   · 时间 = 毫秒；
    //   · 大部分字段可选，JSON 里没写就反序列化为 0；只有 isAuto 表里显式出现 null，故用 int?。
    // 读取原版语义的权威依据：Tools/原始传奇-资源提取/原始传奇-资源参考/js/main10.25487.1.min.js。
    public sealed class OriginSkillTable
    {
        // 技能 id（= 5config.skill 的 key，与本项目 Spell 枚举同值；普攻 10101）
        [JsonPropertyName("id")] public int id { get; set; }

        // 技能名（"流星火雨"等；UI 展示用）
        [JsonPropertyName("name")] public string name { get; set; } = "";

        // 技能图标资源号（字符串形态，多数与 id 相同，如 "12151"）
        [JsonPropertyName("icon")] public string icon { get; set; } = "";

        // 职业：1=战士 2=法师 3=道士。按本字段判定职业，career 只是冗余备份列
        [JsonPropertyName("cls")] public int cls { get; set; }

        // 职业冗余字段（原表与 cls 同值；客户端另有按职业分组的 UI 读取，本项目不依赖它）
        [JsonPropertyName("career")] public int career { get; set; }

        // 是否出现在玩家技能栏：1=显示，0=隐藏（普攻 10101、怪物/AI 技能及大量内部技能为隐藏）
        [JsonPropertyName("isshow")] public int isshow { get; set; }

        // 学习条件：10000 + 需要等级（如 10030 = 30级可学，10100 = 100级可学）
        [JsonPropertyName("condition")] public int condition { get; set; }

        // 学习条件的显示文本（"30级可学"），UI 直接展示，不参与逻辑
        [JsonPropertyName("conditionText")] public string conditionText { get; set; } = "";

        // 原始传奇 5config.skill.handlerType：技能效果处理器类型（JS 里 Gd.skill 按此分派结算逻辑）。
        // 权威取值（按 5config 玩家可见技能归类）：
        //   1  = 标准伤害：普攻/火球/雷电/冰咆哮/灵魂火符/半月/烈火/神龙系列等，直接对目标造成伤害；
        //   3  = 自身状态/召唤/治疗：魔法盾/治愈/集体治愈/召唤骷髅/神兽/隐身/幽灵盾/无极真气等（多与 targetType=3 相伴）；
        //   4  = 持续区域：火墙/流星火雨/狂雷紫电，在地面留下持续伤害区；
        //   5  = 冲撞位移：野蛮冲撞（撞开目标并位移）；
        //   6  = 其它/特殊效果；
        //   7  = 推开：抗拒火环（把周围目标推开）；
        //   8  = 突进斩：十步一杀（瞬移到目标并斩击）；
        //   10 = 直线穿刺：刺杀剑术（隔位破防，maxtarget=2）；
        //   12 = 直线蓄力斩：开天斩/逐日剑法/地狱火/疾光电影（远距离直线高伤）；
        //   13 = 纯被动属性/控制：基本剑术/精神力战法/困龙诀/护体神盾/困魔咒等（passive=1）；
        //   14 = 普攻触发被动：攻杀剑术（passive=1，随普通攻击按概率/配置触发额外伤害）。
        // 注意：handlerType 描述"效果怎么结算"，与 action（随攻击/独立施法）、passive（是否被动）是三个独立维度。
        //       客户端 JS 只在 canProcess() 里读 handlerType==14（攻杀允许在动作中接普攻）；
        //       判定被动要看 passive，判定"随攻击施放"看 action（见下）。
        [JsonPropertyName("handlerType")] public int handlerType { get; set; }

        // 目标类型（决定"没有显式落点时用谁的格子"以及技能面向）：
        //   1 = 敌方/目标实体：绝大多数攻击技能；PC 端取鼠标格，移动端没有落点时回退到选中目标格；
        //   2 = 友方群体：集体隐身术、幽灵盾、神圣战甲术、群体治愈术；
        //   3 = 自身增益：魔法盾、治愈术、隐身术、无极真气、内功护体等。
        // 【原版 JS 使用统计】全量 JS 中 targetType 只有 2 处字段读取，分别在
        //   WaiuseSkill(e,t,i) 与 wantUseSkill(e,t,i,r,a) 的 releaseType==2（地面点施法）分支里，
        //   且只在 Capability.mobileUI 且没有传入落点（t/i 或 i/r 为 null）时生效：
        //     (1 == targetType) ? 选中目标的格子 : 施法者自身的格子
        //   PC 端该分支直接用鼠标屏幕坐标换算格子，不读 targetType；其它 releaseType 分支也不读。
        //   所以 2=友方群体、3=自身增益 只是配置归类，客户端 JS 并没有按 2/3 分支；
        //   本项目服务端用 targetType==3 判定自身目标（HumanObject.原始传奇技能.cs:95）属于本项目扩展。
        [JsonPropertyName("targetType")] public int targetType { get; set; }

        // 是否范围技能：1=范围（半月、火墙、冰咆哮、流星火雨），0/缺省=单体；与 maxtarget 配合使用
        [JsonPropertyName("aoe")] public int aoe { get; set; }

        // 单次结算最多命中目标数（普攻1、刺杀2、半月4、群体技能5/9/10/12）；0 时本项目按 aoe 推断上限
        [JsonPropertyName("maxtarget")] public int maxtarget { get; set; }

        // 是否可升级：1=可升，0/缺省=不可升。当前代码未使用；技能等级实际来自 skills_condition[skill][level]
        [JsonPropertyName("canup")] public int canup { get; set; }

        // passive=1 表示被动技能（不能主动释放）：基本剑术/攻杀/狮子吼/困龙诀/精神力战法/护体神盾/困魔咒等。
        // 注意表里绝大多数技能这一列是【缺省 0】，只有 17 项显式写了 1，不能拿 null/0 之外的字段推断。
        // 被动中只有 handlerType=14（攻杀）会随普攻触发伤害；其余（如 handlerType=13）仅提供属性/控制。
        // 判定"是否被动"只看本字段，不要用 handlerType 或下面的 action 推断。
        [JsonPropertyName("passive")] public int passive { get; set; }

        // 原始传奇 5config.skill.action：施法动作类型，JS 的 useSkill 用它决定角色播放哪种动作：
        //   0 = 随攻击施放（战士系：普攻/基本剑术/攻杀/刺杀/半月/烈火/开天斩/逐日/十步一杀/野蛮冲撞）；
        //   1 = 独立施法·近战/常规（站定念咒：火球/雷电/魔法盾/治愈/召唤等法师道士技能）；
        //   2 = 独立施法·远程版（isshow=0 的怪物/AI 技能配置 101000~309000，如雷电术/灵魂火符/召唤神兽）。
        // JS 的 attackBusy(0 == action)：action=0 时按"随攻击"处理，非 0 时进入独立施法状态机。
        // 判定"技能是否随攻击发出"看本字段；注意服务端是否结算还要看 Attack/Magic 的 switch 是否支持该 Spell。
        [JsonPropertyName("action")] public int action { get; set; }

        // 伤害延迟（毫秒）。原版 SkillBase.update() 在 totalGameTime > releaseTime + hurtDelay 时才
        // playHurtList(hurtList)；若到点还没有 hurtList，再等 5000ms 强制结束该 SkillObject。
        // 因此 delaytime 是"从动作释放时刻算起"的伤害时点，而不是动画播完再加。
        // 本项目服务端把它用于 DelayedAction 的命中延迟（普攻/半月 300、灵魂火符/雷电 500、爆裂火焰 800）。
        [JsonPropertyName("hurtDelay")] public int hurtDelay { get; set; }

        // 技能自身的冷却（毫秒）。注意原版客户端真正写入 skillCDs 的是
        // `skills_condition[skill][level].cdTime + 当前时间 + specialCd`；本字段是表级缺省值，
        // 本项目服务端 MagicInfoRunItem.CD 在没有对应等级记录时才回落到它（如烈火 12000、野蛮 12000）。
        [JsonPropertyName("cdTime")] public int cdTime { get; set; }

        // 是否走公共/共享冷却：1=是。原版 useSkill 里 `1 == commonCd` 会调用 normalCdStart()
        // 并发 667 通知（type=1），物品使用 startShareCD() 也会查 cm.skill[mid].commonCd；
        // 0/缺省=技能独立 CD。本项目 ClientMagic.CommonCd 读取此字段，服务端暂未做共享 CD 分流。
        [JsonPropertyName("commonCd")] public int commonCd { get; set; }

        // 最大施法距离，单位【格】。原版 useSkill / AI 用
        // `AIManager.instance.checkClose(施法者格X/Y, 目标格X/Y, releaseDis, releaseDis)` 判断能否起手；
        // 不够远就 preMovePoint(...) 自动寻路并把技能缓存到 arpgNextSkill，走到范围内再释放。
        // 例：普攻/半月 1、刺杀 2、开天斩/逐日 4、十步一杀 5、火球/雷电/治愈 11、野蛮冲撞 99（近乎不限）。
        // 本项目客户端 ClientMagic.MaxRange 与服务端 OriginSkillData.MaxRange 都用它。
        [JsonPropertyName("releaseDis")] public int releaseDis { get; set; }

        // 移动端 UI 下的施法距离替代值，单位【格】。原版两处明确写：
        //   `var n = r.releaseDis; if (Capability.mobileUI) n = r.releaseDis2;`
        // 所以端游/网页桌面端用 releaseDis，移动端用 releaseDis2（一般更短：火球/雷电/治愈 11→8，半月 1→1）。
        // 本项目目前【没有】按端分流，一律用 releaseDis，这是待修的施法距离差异之一。
        [JsonPropertyName("releaseDis2")] public int releaseDis2 { get; set; }

        // 施法类型：决定"目标与落点怎么解析"，不是技能类别，也不是职业。原版 useSkill 分支：
        //   1 = 目标实体施法：必须有选中目标 l；方向取施法者→目标的连线方向；距离不够自动寻路靠近。
        //       例：普攻、半月、烈火、开天斩/逐日、施毒术、灵魂火符、火球以外的单体法术。
        //   2 = 指定地面点施法：PC 端由鼠标屏幕坐标换算格子；移动端没有落点时回退到目标格(targetType=1)
        //       或自身格；距离不够寻路。例：火墙、狂雷紫电、群体治愈术、困魔咒。
        //   3 = 自身施法：直接 useSkill(施法者, 施法者, 自身格X/Y, skill, 自身朝向)，不需要目标。
        //       例：魔法盾、治愈术、隐身术、召唤骷髅/神兽、地狱雷光、内功技能。
        //   4 = 目标/方向型施法：先按目标或朝向前推一格算落点，再 checkClose 判断距离：
        //       · 刺杀剑术(11031)：目标存在且隔位时按目标格施法，贴身时改走普攻(4 号分支里的特判)；
        //       · 野蛮冲撞(11051)：落点取目标身前 1 格（DirectionUtil.addNode），无目标时按自身朝向推 1 格；
        //       · 火球/雷电/冰咆哮/流星火雨等也用 4：无目标时落点取鼠标格，有目标时取目标格。
        // 本项目：客户端 ClientMagic.NeedTarget = (releaseType == 1)，
        //         服务端 HumanObject.原始传奇技能.cs:180 用 releaseType != 4 判定是否使用请求里的目标坐标。
        // 注意"需要目标"不能只靠 targetType（召唤与火符都是 1），也不能把 4 当成纯战士专用。
        // 【原版 JS 使用统计】main10.25487.1.min.js（main10.25341.1.min.js 同数）共 11 处字段读取：
        //   · WaiuseSkill(e,t,i)（自动战斗 / 点地施法真正入口）6 处：起手前对选中目标的距离预检
        //     `(1==releaseType || 4==releaseType)` 2 处 + 正式分派 1/2/3/4 各 1 处；
        //   · wantUseSkill(e,t,i,r,a)（点击技能后的目标解析入口）4 处：1/2/3/4 各 1 处；
        //   · usehandyKey(e)（快捷键/技能栏）1 处：移动端 `2==releaseType && id!=11051` 时
        //     设置 gd.skill.usingSkillid=id 进入"点地选点"模式，下一次点击地图才把格子坐标交给 WaiuseSkill。
        //   真正执行施法的 SkillManager.useSkill(e,t,i,r,a,n) 完全不读 releaseType/targetType，
        //   它只读 commonCd、action、id 等。即这两个字段只作用于【施法前的目标/落点选择层】，
        //   不参与伤害结算，也不参与动作与特效播放。
        [JsonPropertyName("releaseType")] public int releaseType { get; set; }

        // 范围形状/方向模式：表里只有 1 和 2 两种取值。从代表技能看
        //   1 = 朝前/直线（普攻、刺杀、开天斩、逐日剑法、疾光电影、治愈术、内功技能）；
        //   2 = 以落点为中心的范围（火球、雷电、半月、冰咆哮、流星火雨、群体治愈术、召唤类）。
        // 原版 JS 与本项目代码目前都【没有】直接读取该字段（不是方向枚举，不要当 1/2 方向用），
        // 范围表现实际由 handlerType + areaDis + skillEffects 图集决定，保留字段供后续对齐。
        [JsonPropertyName("areaDir")] public int areaDir { get; set; }

        // 技能作用范围距离，单位【格】，含义随 handlerType 而变：
        //   直线技 = 射程/长度（疾光电影 12101 的 areaDis=9，服务端 Map.cs 已按它算直线格数）；
        //   范围技 = 半径（地狱雷光/流星火雨 2、冰咆哮 1）；
        //   位移/召唤 = 前冲或召唤距离（野蛮冲撞 4、召唤骷髅/神兽 5）；
        //   普攻 areaDis=2 更接近"隔位判定"而非攻击距离（攻击距离看 releaseDis=1）。
        // 与 releaseDis 的区别：releaseDis 决定"能否起手/要不要走过去"，areaDis 决定"起手后打多大范围"。
        // 本项目服务端 Map.cs / HumanObject.cs 已用 areaDis 代替原先硬编码的射程与半径。
        [JsonPropertyName("areaDis")] public int areaDis { get; set; }

        // 技能附加参数，含义随 handlerType 而定（不是通用数值）：
        //   狂雷紫电 12161 = 90020510（buff id，ExcelTableMgr.TryGetSkillBufferEffects 用它反查 bufferEffects）；
        //   召唤白虎 90037 = 90003（召唤物 id）；内功/被动类 = 1 或 2（类型标记）；
        //   刺杀系 97/98/99 = 27；大部分技能该列缺省（=0）。
        // 使用时必须先确认技能的 handlerType，不要拿它当伤害/等级参数。
        [JsonPropertyName("params")] public int @params { get; set; }

        // 技能在本职业列表里的显示序号（1 起，按 cls 分别编号，非全局唯一）：普攻=1、火墙=9、流星火雨=15
        [JsonPropertyName("index")] public int index { get; set; }

        // 是否加入"自动战斗/挂机技能面板"。原版技能面板只把
        // `1 == cm.skill[r.skillId].isAuto` 的技能加入 skillarrayc；表里 4 条显式 isAuto:null，
        // 用 int? 避免整个表反序列化失败。注意它只是"允许被挂机配置选用"，不等于"技能会自动释放"。
        // 本项目 ClientMagic.CanAuto 读取此字段。
        [JsonPropertyName("isAuto")] public int? isAuto { get; set; }

        // 无目标特效开关：1=命中特效【不挂到目标实体】，只按目标坐标播放；0/缺省=挂实体跟随。
        // 原版 playTargetEffects()：
        //   `t.target && 1 != t.config.notargeteff ? addEffect(effect, target, x, y, ...) : addEffect(effect, null, x, y, ...)`
        // 全表只有流星火雨(12151, 210000) 为 1——整片火雨图必须钉在地面，不能跟着某个目标移动。
        // 本项目当前一律用 owner = target ?? this，尚未读取此字段，是待对齐项。
        [JsonPropertyName("notargeteff")] public int notargeteff { get; set; }

        // 技能说明文字（富文本，UI tooltip 直接展示，如流星火雨的"一阵猛烈的火雨从天而降…"）
        [JsonPropertyName("tips1")] public string tips1 { get; set; } = "";

        // 伤害飘字标识：原版伤害包带 piaozi，客户端用 cm.damage[piaozi].effectid 决定飘字/额外特效；技能表多数为空
        [JsonPropertyName("piaozi")] public string piaozi { get; set; } = "";
    }
}
