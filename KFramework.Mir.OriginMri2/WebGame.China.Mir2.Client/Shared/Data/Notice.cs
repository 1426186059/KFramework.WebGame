public class Notice
{
    /// <summary>底层 proto：标量字段代理到它，收包零复制。</summary>
    public readonly Web_Mir2.Shared.Protocol.PNotice Proto;

    public string Title { get => Proto.Title; set => Proto.Title = value; }
    public string Message { get => Proto.Message; set => Proto.Message = value; }
    public DateTime LastUpdate
    {
        get => DateTime.FromBinary(Proto.LastUpdate);
        set => Proto.LastUpdate = value.ToBinary();
    }

    public Notice() : this(new Web_Mir2.Shared.Protocol.PNotice()) { }

    public Notice(Web_Mir2.Shared.Protocol.PNotice proto)
    {
        Proto = proto ?? new Web_Mir2.Shared.Protocol.PNotice();
    }

    public Notice(BinaryReader reader) : this()
    {
        Title = reader.ReadString();
        Message = reader.ReadString();
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(Title);
        writer.Write(Message);
    }

    public Web_Mir2.Shared.Protocol.PNotice ToProto() => Proto;
}