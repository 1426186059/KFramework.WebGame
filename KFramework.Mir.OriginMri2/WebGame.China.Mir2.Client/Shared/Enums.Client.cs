// 客户端专属枚举：共享的 Web_Mir2.Shared/Protocol/Enums.cs 以服务端为准，这两个枚举只被客户端 UI 使用。
public enum ChatChannelFilter
{
    All,
    World,
    PrivateChat,
    Team,
    Guild,
    Nearby,
    System,
}

public enum DoorState : byte
{
    Closed = 0,
    Opening = 1,
    Open = 2,
    Closing = 3
}
