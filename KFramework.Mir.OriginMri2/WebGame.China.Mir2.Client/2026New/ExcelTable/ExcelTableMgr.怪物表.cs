// 怪物表调用方法（集合定义在主文件 ExcelTableMgr.cs）。
public static partial class ExcelTableMgr
{
    /// <summary>按怪物 Image(模型号) 查表，取 walk/attack/die audio 等配置。</summary>
    public static bool TryGetMonster(int image, out MonsterInfoTable info)
    {
        info = null;
        return _monstersByImage != null && _monstersByImage.TryGetValue(image, out info) && info != null;
    }

    /// <summary>取怪物指定音效 id，0 表示原版未配置。</summary>
    public static int GetMonsterAudio(int image, string kind)
    {
        if (!TryGetMonster(image, out MonsterInfoTable info)) return 0;

        if (kind == "walk") return info.WalkAudio;
        if (kind == "attack") return info.AttackAudio;
        if (kind == "die") return info.DieAudio;
        return 0;
    }
}
