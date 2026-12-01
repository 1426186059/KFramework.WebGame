using System.Drawing;

// 共享协议源（Web_Mir2.Shared/Protocol）用它隔离两端的颜色实现差异，保证读写仍为 4 字节 ARGB。
public static class PacketColor
{
    public static Color Read(BinaryReader reader)
    {
        return Color.FromArgb(reader.ReadInt32());
    }

    public static void Write(BinaryWriter writer, Color value)
    {
        writer.Write(value.ToArgb());
    }
}
