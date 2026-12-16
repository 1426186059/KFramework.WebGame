using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 着色器属性类型：对应 Unity Shader 里声明的属性种类，决定绘制时用哪个 uniform 接口下发。
    /// <para>
    /// Color 与 Vector 都按 vec4 下发，区别只在 <see cref="ShaderProperties.SetColor"/> 传入的是 0~255 的
    /// <see cref="Color"/>、写入前会归一化成 0~1（照 Unity 的 SetColor 语义：着色器拿到的是 0~1 的 float4）。
    /// </para>
    /// </summary>
    public enum ShaderPropertyType
    {
        /// <summary>float（uniform1f）。</summary>
        Float,

        /// <summary>int / bool（uniform1i）。</summary>
        Int,

        /// <summary>颜色（归一化后的 vec4，uniform4f）。</summary>
        Color,

        /// <summary>向量 vec4（uniform4f）。</summary>
        Vector,

        /// <summary>矩阵 mat4（uniformMatrix4fv）。</summary>
        Matrix,

        /// <summary>纹理 sampler2D（绑定到材质纹理单元并把单元号写进 uniform1i）。</summary>
        Texture,
    }

    /// <summary>
    /// 一条着色器属性的值：按 <see cref="Type"/> 取对应字段（与 Unity 的材质属性一样只存值，
    /// 名字/类型对不对得上由具体着色器决定）。声明为 sealed class：<see cref="Type"/> 构造后只读，
    /// 其余值字段可原地更新；<see cref="ShaderProperties"/> 的 Set 会按名字复用实例，
    /// 只有属性不存在或类型变化时才新建，读取热路径只传引用、不会复制整条属性（含矩阵）。
    /// <para>
    /// 实例由 <see cref="ShaderProperties"/> 按名字复用：不存在或类型变化时只创建一个确定 Type 的空壳，
    /// 值由对应的 SetXXX 原地填入；因此不再需要按 float / int / 向量 / 矩阵 / 纹理分别重载的构造函数。
    /// </para>
    /// </summary>
    public sealed class ShaderProperty
    {
        /// <summary>按类型新建一条空属性，值由 ShaderProperties 的 SetXXX 原地填入（避免每次覆盖都分配）。</summary>
        internal ShaderProperty(ShaderPropertyType type)
        {
            Type = type;
        }

        /// <summary>本条属性的类型（决定用哪个 uniform 接口下发；构造后不再变化）。</summary>
        public readonly ShaderPropertyType Type;

        /// <summary>float 值（<see cref="ShaderPropertyType.Float"/>）。</summary>
        public float Float;

        /// <summary>int 值（<see cref="ShaderPropertyType.Int"/>）。</summary>
        public int Int;

        /// <summary>vec4 值（<see cref="ShaderPropertyType.Vector"/> / <see cref="ShaderPropertyType.Color"/>，后者为 0~1）。</summary>
        public Vector4 Vector;

        /// <summary>mat4 值（<see cref="ShaderPropertyType.Matrix"/>）。</summary>
        public Matrix4x4 Matrix;

        /// <summary>纹理（<see cref="ShaderPropertyType.Texture"/>）；设为 null 表示解绑该采样器。</summary>
        public Texture2D? Texture;

        /// <summary>脏标记：值被写入后置 true；新建即为 true。供上层按需读取。</summary>
        public bool bDirty = true;

        /// <summary>原地重置为默认值：保留 Type 和实例本身，只清值并置脏，避免 Clear 后重新 new 造成 GC。</summary>
        internal void Reset()
        {
            Float = 0f;
            Int = 0;
            Vector = default;
            Matrix = default;
            Texture = null;
            bDirty = true;
        }

        /// <summary>把另一条同类型属性的值复制进本实例（Type 只读，调用方需保证类型一致）。</summary>
        internal void CopyValuesFrom(ShaderProperty source)
        {
            Float = source.Float;
            Int = source.Int;
            Vector = source.Vector;
            Matrix = source.Matrix;
            Texture = source.Texture;
            bDirty = true;
        }

        /// <summary>按值判等：先比 Type，再按 Type 取对应字段比较（纹理按引用）。脏标记不参与比较。</summary>
        public static bool operator ==(ShaderProperty? a, ShaderProperty? b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a is null || b is null) return false;
            if (a.Type != b.Type) return false;

            switch (a.Type)
            {
                case ShaderPropertyType.Int:
                    return a.Int == b.Int;
                case ShaderPropertyType.Vector:
                case ShaderPropertyType.Color:
                    return a.Vector == b.Vector;
                case ShaderPropertyType.Matrix:
                    return a.Matrix == b.Matrix;
                case ShaderPropertyType.Texture:
                    return ReferenceEquals(a.Texture, b.Texture);
                default:
                    return a.Float == b.Float;
            }
        }

        /// <summary>按值不等：== 的取反。</summary>
        public static bool operator !=(ShaderProperty? a, ShaderProperty? b)
        {
            return !(a == b);
        }

        /// <summary>按值判等（与 == 一致）。</summary>
        public override bool Equals(object? obj)
        {
            return this == (obj as ShaderProperty);
        }

        /// <summary>哈希：按 Type 取对应值字段（与 == 使用的字段一致）。</summary>
        public override int GetHashCode()
        {
            switch (Type)
            {
                case ShaderPropertyType.Int:
                    return Int.GetHashCode();
                case ShaderPropertyType.Vector:
                case ShaderPropertyType.Color:
                    return Vector.GetHashCode();
                case ShaderPropertyType.Matrix:
                    return Matrix.GetHashCode();
                case ShaderPropertyType.Texture:
                    return Texture?.GetHashCode() ?? 0;
                default:
                    return Float.GetHashCode();
            }
        }

    }
}
