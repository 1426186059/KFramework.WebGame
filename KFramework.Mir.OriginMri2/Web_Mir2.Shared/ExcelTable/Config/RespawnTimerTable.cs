using System.Collections.Generic;

namespace Web_Mir2.Shared
{
    public sealed class RespawnSave
    {
        public bool Spawned { get; set; }
        public ulong NextSpawnTick { get; set; }
        public int RespawnIndex { get; set; }

        public RespawnSave()
        {
        }

        public RespawnSave(BinaryReader reader)
        {
            Spawned = reader.ReadBoolean();
            NextSpawnTick = reader.ReadUInt64();
            RespawnIndex = reader.ReadInt32();
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(Spawned);
            writer.Write(NextSpawnTick);
            writer.Write(RespawnIndex);
        }
    }

    public sealed class RespawnTickOption
    {
        public int UserCount { get; set; } = 1;
        public double DelayLoss { get; set; } = 1.0;
    }

    // RespawnTimer.json 静态字段；Process/GetTickSpeed 等运行期逻辑在服务端 RespawnTimerRunItem。
    public sealed class RespawnTimerTable
    {
        public byte BaseSpawnRate { get; set; } = 20;
        public List<RespawnTickOption> Respawn { get; set; } = new List<RespawnTickOption>();
    }
}
