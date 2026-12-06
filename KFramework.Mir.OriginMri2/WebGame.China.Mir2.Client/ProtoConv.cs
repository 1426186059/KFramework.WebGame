using KFramework.MonoGame;
using PPoint = Web_Mir2.Shared.Protocol.Point;

/// <summary>
/// protobuf Point 与客户端 MonoGame.Point 的互转；UserItem[] 与 PUserItemSlot 互转。
/// </summary>
public static class ProtoConv
{
    public static PPoint PPoint(KFramework.MonoGame.Point p) => new PPoint { X = p.X, Y = p.Y };
    public static PPoint PPoint(int x, int y) => new PPoint { X = x, Y = y };
    public static KFramework.MonoGame.Point DrawingPoint(PPoint p) => new KFramework.MonoGame.Point(p.X, p.Y);

    /// <summary>
    /// protobuf PUserItemSlot 列表 -> UserItem[]（按 Slot 号还原）。
    /// <paramref name="declaredLength"/> 是服务端下发的原始数组长度：repeated 只放非空槽位，
    /// 若尾部槽位全空（如玩家没穿武器，Weapon=0 也是空），按"最大 Slot+1"算出的长度会短于真实数组，
    /// 访问 Equipment[(int)EquipmentSlot.Weapon] 就 IndexOutOfRange。故长度以声明值为准，
    /// 同时兼容大于声明值的 Slot（防止服务端漏发 Length）。
    /// </summary>
    public static UserItem[] UserItemArray(System.Collections.Generic.IEnumerable<Web_Mir2.Shared.Protocol.PUserItemSlot> slots, int declaredLength = 0)
    {
        int length = declaredLength > 0 ? declaredLength : 0;
        foreach (var s in slots)
        {
            if (s.Slot + 1 > length)
            {
                length = s.Slot + 1;
            }
        }
        var result = new UserItem[length];
        foreach (var s in slots)
        {
            if (s.Slot >= 0 && s.Slot < length)
            {
                result[s.Slot] = ProtoBridge.FromProtoUserItem(s.Item);
            }
        }
        return result;
    }

}

public static class ProtoConvExtensions
{
    public static KFramework.MonoGame.Point ToDrawingPoint(this PPoint p) => new KFramework.MonoGame.Point(p.X, p.Y);
    public static PPoint ToPPoint(this KFramework.MonoGame.Point p) => new PPoint { X = p.X, Y = p.Y };
}
