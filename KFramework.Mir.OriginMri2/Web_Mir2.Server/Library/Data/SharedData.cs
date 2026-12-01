using Server.MirDatabase;
using System.Drawing;

public class SelectInfo
{
    public int Index;
    public string Name = string.Empty;
    public ushort Level;
    public MirClass Class;
    public MirGender Gender;
    public DateTime LastAccess;

    public SelectInfo() { }

    public SelectInfo(BinaryReader reader)
    {
        Index = reader.ReadInt32();
        Name = reader.ReadString();
        Level = reader.ReadUInt16();
        Class = (MirClass)reader.ReadByte();
        Gender = (MirGender)reader.ReadByte();
        LastAccess = DateTime.FromBinary(reader.ReadInt64());
    }
    public void Save(BinaryWriter writer)
    {
        writer.Write(Index);
        writer.Write(Name);
        writer.Write(Level);
        writer.Write((byte)Class);
        writer.Write((byte)Gender);
        writer.Write(LastAccess.ToBinary());
    }
}

// 【门已移除】原 Door 类删除：原始传奇地图数据不含门信息（老 .map 的 DoorIndex/DoorOffset 遗留）。

public class RankCharacterInfo
{
    public long PlayerId;
    public string Name;
    public MirClass Class;
    public int level;

    public long Experience;//clients shouldnt care about this only server
    public object info;//again only keep this on server!
    public DateTime LastUpdated;

    public RankCharacterInfo()
    {

    }
    public RankCharacterInfo(BinaryReader reader)
    {
        PlayerId = reader.ReadInt64();
        Name = reader.ReadString();
        level = reader.ReadInt32();
        Class = (MirClass)reader.ReadByte();

    }
    public void Save(BinaryWriter writer)
    {
        writer.Write(PlayerId);
        writer.Write(Name);
        writer.Write(level);
        writer.Write((byte)Class);
    }
}

public class QuestItemReward
{
    public ItemInfoRunItem Item { get; set; }
    public ushort Count { get; set; } = 1;

    // 原始传奇 box 奖励的职业限制：0=不限，1=战士，2=法师，3=道士（MirClass + 1）。
    // 只参与服务端发奖筛选，不写入玩家存档/协议。
    public int Career { get; set; }

    public QuestItemReward() { }

    public QuestItemReward(BinaryReader reader)
    {
        Item = new ItemInfoRunItem(reader);
        Count = reader.ReadUInt16();
    }

    public void Save(BinaryWriter writer)
    {
        Item.Save(writer);
        writer.Write(Count);
    }
}

public class WorldMapSetup
{
    public bool Enabled;
    public List<WorldMapIcon> Icons = new List<WorldMapIcon>();

    public WorldMapSetup() { }

    public WorldMapSetup(BinaryReader reader)
    {
        Enabled = reader.ReadBoolean();
        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
            Icons.Add(new WorldMapIcon(reader));
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(Enabled);
        writer.Write(Icons.Count);
        for (int i = 0; i < Icons.Count; i++)
            Icons[i].Save(writer);
    }
}
public class WorldMapIcon
{
    public int ImageIndex;
    public string Title;
    public int MapIndex;
    public WorldMapIcon() { }

    public WorldMapIcon(BinaryReader reader)
    {
        ImageIndex = reader.ReadInt32();
        Title = reader.ReadString();
        MapIndex = reader.ReadInt32();
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(ImageIndex);
        writer.Write(Title);
        writer.Write(MapIndex);
    }
}
public class ClientGTMap
{
    public int index;
    public string Name;
    public string Owner;
    public string Leader;
    public string Leader2;
    public int price;
    public int days;
    public int begin;

    public ClientGTMap()
    {

    }

    public ClientGTMap(BinaryReader reader)
    {
        index = reader.ReadInt32();
        Name = reader.ReadString();
        Owner = reader.ReadString();
        Leader = reader.ReadString();
        Leader2 = reader.ReadString();
        price = reader.ReadInt32();
        days = reader.ReadInt32();
        begin = reader.ReadInt32();
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(index);
        writer.Write(Name);
        writer.Write(Owner);
        writer.Write(Leader);
        writer.Write(Leader2);
        writer.Write(price);
        writer.Write(days);
        writer.Write(begin);
    }
}