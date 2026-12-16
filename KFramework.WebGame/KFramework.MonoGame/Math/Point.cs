namespace KFramework.MonoGame
{

    public struct Point : IEquatable<Point>
    {
        public int X;
        public int Y;

        public Point(int x, int y) { X = x; Y = y; }

        public static Point Zero => default;

        public static Point operator +(Point a, Point b)
        {
            return new(a.X + b.X, a.Y + b.Y);
        }
        public static Point operator -(Point a, Point b)
        {
            return new(a.X - b.X, a.Y - b.Y);
        }

        public Vector2 ToVector2()
        {
            return new(X, Y);
        }

        public static bool operator ==(Point a, Point b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(Point a, Point b) => !(a == b);

        public bool Equals(Point other)
        {
            return X == other.X && Y == other.Y;
        }
        public override bool Equals(object? obj)
        {
            return obj is Point p && Equals(p);
        }
        public override int GetHashCode()
        {
            return HashCode.Combine(X, Y);
        }
        public override string ToString()
        {
            return $"({X}, {Y})";
        }
    }
}
