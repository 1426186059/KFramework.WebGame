// 与服务端 MonsterInfoRunItem 同构：静态配置只读转发 MonsterInfoTable。
// GameName（正则派生）与 Stats（tooltip 11 项子集）语义与 Table 不同，保留为自有字段。
public class ClientMonsterInfoRunItem
{
    public MonsterInfoTable Info { get; private set; }

    public ClientMonsterInfoRunItem(MonsterInfoTable info)
    {
        if (info == null)
        {
            throw new System.InvalidOperationException("ClientMonsterInfoRunItem 需要有效的 MonsterInfoTable。");
        }
        Info = info;
    }

    public string GameName = string.Empty;
    public Stats Stats = new Stats();

    public int Index { get { return Info.Index; } }
    public string Name { get { return Info.Name; } }
    public Monster Image { get { return (Monster)Info.Image; } }
    public byte AI { get { return Info.AI; } }
    public byte Effect { get { return Info.Effect; } }
    public byte ViewRange { get { return Info.ViewRange; } }
    public byte CoolEye { get { return Info.CoolEye; } }
    public ushort Level { get { return Info.Level; } }
    public byte Light { get { return Info.Light; } }
    public ushort AttackSpeed { get { return Info.AttackSpeed; } }
    public ushort MoveSpeed { get { return Info.MoveSpeed; } }
    public uint Experience { get { return Info.Experience; } }
    public bool CanTame { get { return Info.CanTame; } }
    public bool CanPush { get { return Info.CanPush; } }
    public bool AutoRev { get { return Info.AutoRev; } }
    public bool Undead { get { return Info.Undead; } }
    public bool CanRecall { get { return Info.CanRecall; } }
}
