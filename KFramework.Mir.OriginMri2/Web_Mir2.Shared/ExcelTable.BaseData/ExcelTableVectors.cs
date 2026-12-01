using System.Globalization;

namespace Web_Mir2.Shared
{
    /// <summary>配置表通用整数二维坐标（JSON：{ "X": 1, "Y": 2 }）。</summary>
    public struct ExcelTableVector2Int
    {
        public int X { get; set; }
        public int Y { get; set; }

        public ExcelTableVector2Int(int x, int y)
        {
            X = x;
            Y = y;
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "({0},{1})", X, Y);
        }
    }

    /// <summary>配置表通用整数三维坐标（JSON：{ "X": 1, "Y": 2, "Z": 3 }）。</summary>
    public struct ExcelTableVector3Int
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }

        public ExcelTableVector3Int(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "({0},{1},{2})", X, Y, Z);
        }
    }

    /// <summary>配置表通用浮点二维坐标（JSON：{ "X": 1.5, "Y": 2.5 }）。</summary>
    public struct ExcelTableVector2
    {
        public float X { get; set; }
        public float Y { get; set; }

        public ExcelTableVector2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "({0},{1})", X, Y);
        }
    }

    /// <summary>配置表通用浮点三维坐标（JSON：{ "X": 1.5, "Y": 2.5, "Z": 3.5 }）。</summary>
    public struct ExcelTableVector3
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }

        public ExcelTableVector3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "({0},{1},{2})", X, Y, Z);
        }
    }
}
