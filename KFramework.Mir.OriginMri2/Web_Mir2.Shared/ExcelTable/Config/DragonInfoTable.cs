namespace Web_Mir2.Shared
{
    // DragonInfo.json 静态字段；坐标、掉落表与经验进度在服务端 DragonInfoRunItem。
    public class DragonInfoTable
    {
        public bool Enabled { get; set; }
        public string MapFileName { get; set; }
        public string MonsterName { get; set; }
        public string BodyName { get; set; }
    }
}
