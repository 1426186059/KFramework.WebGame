namespace Web_Mir2.Shared
{
    // DragonInfo.json 静态字段；掉落表与经验进度的运行期解析在服务端 DragonInfoRunItem。
    public sealed class DragonInfoTable
    {
        public bool Enabled { get; set; }
        public string MapFileName { get; set; }
        public string MonsterName { get; set; }
        public string BodyName { get; set; }
        public ExcelTableVector2Int Location { get; set; } = new ExcelTableVector2Int();
        public ExcelTableVector2Int DropAreaTop { get; set; } = new ExcelTableVector2Int();
        public ExcelTableVector2Int DropAreaBottom { get; set; } = new ExcelTableVector2Int();
        public List<List<int>> Drops { get; set; } = new List<List<int>>();
        public List<long> Exps { get; set; } = new List<long>();
        public byte Level { get; set; }
        public long Experience { get; set; }
    }
}
