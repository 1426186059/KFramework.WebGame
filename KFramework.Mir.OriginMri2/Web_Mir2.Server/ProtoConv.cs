using System.Drawing;
using PPoint = Web_Mir2.Shared.Protocol.Point;

/// <summary>
/// protobuf Point 与业务 Point 的互转。partial 消息直连后，业务代码里的 Point 字段
/// 类型是 protobuf 的 Point（X/Y），这里提供集中转换，避免散落 new Point{...}。
/// </summary>
public static class ProtoConv
{
    public static PPoint PPoint(System.Drawing.Point p) => new PPoint { X = p.X, Y = p.Y };
    public static PPoint PPoint(int x, int y) => new PPoint { X = x, Y = y };
    public static System.Drawing.Point DrawingPoint(PPoint p) => new System.Drawing.Point(p.X, p.Y);

    /// <summary>UserItem[]（可含 null 槽位）-> protobuf PUserItemSlot（仅非空槽位，带 Slot 号），原地 Clear + Add。</summary>
    public static void FillUserItemSlots(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PUserItemSlot> dest, UserItem[] items)
    {
        dest.Clear();
        if (items == null)
        {
            return;
        }

        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] == null)
            {
                continue;
            }

            dest.Add(new Web_Mir2.Shared.Protocol.PUserItemSlot { Slot = i, Item = ProtoBridge.ToProtoUserItem(items[i]) });
        }
    }

    /// <summary>protobuf PUserItemSlot 列表 -> UserItem[]（按 Slot 号还原，保留数组长度）。</summary>
    public static UserItem[] UserItemArray(System.Collections.Generic.IEnumerable<Web_Mir2.Shared.Protocol.PUserItemSlot> slots, int length)
    {
        var result = new UserItem[length];
        foreach (var s in slots)
        {
            if (s.Slot >= 0 && s.Slot < length) result[s.Slot] = ProtoBridge.FromProtoUserItem(s.Item);
        }
        return result;
    }
}

public static class ProtoConvExtensions
{
    public static System.Drawing.Point ToDrawingPoint(this PPoint p) => new System.Drawing.Point(p.X, p.Y);
    public static PPoint ToPPoint(this System.Drawing.Point p) => new PPoint { X = p.X, Y = p.Y };
}
