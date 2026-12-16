using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

namespace KFramework.MonoGame
{

    /// <summary>二维向量（SIMD 友好的 64 位结构，可直接传给 WebGL）。</summary>
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct Vector2 : IEquatable<Vector2>
    {
        public float X;
        public float Y;

        public Vector2(float x, float y) { X = x; Y = y; }
        public Vector2(float value) { X = value; Y = value; }

        public static Vector2 Zero => default;
        public static Vector2 One => new(1f, 1f);
        public static Vector2 UnitX => new(1f, 0f);
        public static Vector2 UnitY => new(0f, 1f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float Length()
        {
            return MathF.Sqrt(X * X + Y * Y);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float LengthSquared()
        {
            return X * X + Y * Y;
        }

        public void Normalize()
        {
            float len = Length();
            if (len > 1e-8f) { X /= len; Y /= len; }
        }

        public static Vector2 Normalize(Vector2 v)
        {
            v.Normalize();
            return v;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Distance(Vector2 a, Vector2 b)
        {
            return (a - b).Length();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float DistanceSquared(Vector2 a, Vector2 b)
        {
            return (a - b).LengthSquared();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Dot(Vector2 a, Vector2 b)
        {
            return a.X * b.X + a.Y * b.Y;
        }

        /// <summary>绕原点旋转（顺时针为屏幕坐标系下的正方向）。</summary>
        public static Vector2 Rotate(Vector2 v, float radians)
        {
            float c = MathF.Cos(radians), s = MathF.Sin(radians);
            return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
        }

        public static Vector2 Lerp(Vector2 a, Vector2 b, float t)
        {
            return new(MathHelper.Lerp(a.X, b.X, t), MathHelper.Lerp(a.Y, b.Y, t));
        }

        /// <summary>Unity 风格的精确插值，见 <see cref="MathHelper.LerpPrecise"/>。</summary>
        public static Vector2 LerpPrecise(Vector2 a, Vector2 b, float t)
        {
            return new(MathHelper.LerpPrecise(a.X, b.X, t), MathHelper.LerpPrecise(a.Y, b.Y, t));
        }

        public Point ToPoint()
        {
            return new((int)X, (int)Y);
        }

        public static Vector2 Clamp(Vector2 v, Vector2 min, Vector2 max)
        {
            return new(MathHelper.Clamp(v.X, min.X, max.X), MathHelper.Clamp(v.Y, min.Y, max.Y));
        }

        /// <summary>用矩阵变换一个点（对应 MonoGame 的 <c>Vector2.Transform(pos, matrix)</c>）。</summary>
        public static Vector2 Transform(Vector2 position, Matrix4x4 matrix)
        {
            return matrix.Transform(position);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 operator +(Vector2 a, Vector2 b)
        {
            return new(a.X + b.X, a.Y + b.Y);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 operator -(Vector2 a, Vector2 b)
        {
            return new(a.X - b.X, a.Y - b.Y);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 operator -(Vector2 v)
        {
            return new(-v.X, -v.Y);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 operator *(Vector2 v, float s)
        {
            return new(v.X * s, v.Y * s);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 operator *(float s, Vector2 v)
        {
            return new(v.X * s, v.Y * s);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 operator *(Vector2 a, Vector2 b)
        {
            return new(a.X * b.X, a.Y * b.Y);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector2 operator /(Vector2 v, float s)
        {
            return new(v.X / s, v.Y / s);
        }

        public static bool operator ==(Vector2 a, Vector2 b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);

        public bool Equals(Vector2 other)
        {
            return X == other.X && Y == other.Y;
        }
        public override bool Equals(object? obj)
        {
            return obj is Vector2 v && Equals(v);
        }
        public override int GetHashCode()
        {
            return HashCode.Combine(X, Y);
        }
        public override string ToString()
        {
            return $"({X}, {Y})";
        }

        public static implicit operator Vector64<float>(Vector2 v)
        {
            return Vector64.Create(v.X, v.Y);
        }
    }
}
