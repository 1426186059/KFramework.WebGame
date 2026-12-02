using Google.Protobuf;
using NetBufferCache = Web_Mir2.Shared.NetBufferCache;

/// <summary>
/// 所有网络包的公共基类。protobuf 消息类在 Shared.dll 内以 partial 声明继承本类，
/// 从而既保留 Enqueue(Packet)/Index/Observable 的既有调用形态，又让收发走 protobuf 编解码。
/// </summary>
public abstract class Packet
{
    public static bool IsServer;

    public virtual bool Observable => true;

    public abstract short Index { get; }

    public byte[] GetPacketBytes() => GetPacketSpan().ToArray();

    public ReadOnlySpan<byte> GetPacketSpan()
    {
        if (Index < 0) return ReadOnlySpan<byte>.Empty;
        return ProtoProtocol.Serialize((ushort)Index, (IMessage)this);
    }

    public static Packet ReceivePacket(NetBufferCache rawBytes)
    {
        if (rawBytes.Length < 4) return null;

        if (!ProtoProtocol.TryDeserialize(rawBytes.GetSpan(), IsServer, out ushort id, out IMessage packet, out int consumed))
            return null;

        rawBytes.RemoveRange(consumed);
        return packet as Packet;
    }
}
