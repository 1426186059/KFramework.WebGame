using System.Runtime.CompilerServices;

namespace KFramework.MonoGame
{

    /// <summary>常用数学工具。</summary>
    public static class MathHelper
    {
        public const float Pi = MathF.PI;
        public const float TwoPi = MathF.PI * 2f;
        public const float PiOver2 = MathF.PI / 2f;
        public const float PiOver4 = MathF.PI / 4f;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ToRadians(float degrees)
        {
            return degrees * (MathF.PI / 180f);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ToDegrees(float radians)
        {
            return radians * (180f / MathF.PI);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Clamp(float value, float min, float max)
        {
            return value < min ? min : value > max ? max : value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Clamp(int value, int min, int max)
        {
            return value < min ? min : value > max ? max : value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Lerp(float a, float b, float t)
        {
            return a + (b - a) * t;
        }

    /// <summary>
    /// Unity 的精确插值：先算 (1 - t) * a 再与 t * b 相加。
    /// 与 Lerp 的差别在于 t = 1 时能精确返回 b（a + (b - a) * t 会有舍入误差）。
    /// </summary>
    public static float LerpPrecise(float a, float b, float t)
    {
        return (1f - t) * a + t * b;
    }

        /// <summary>帧率无关的指数平滑，用于跟随/缓动。</summary>
        public static float Damp(float current, float target, float smoothing, float dt)
        {
            return Lerp(current, target, 1f - MathF.Exp(-smoothing * dt));
        }

        public static float Min(float a, float b)
        {
            return a < b ? a : b;
        }
        public static float Max(float a, float b)
        {
            return a > b ? a : b;
        }
    }
}
