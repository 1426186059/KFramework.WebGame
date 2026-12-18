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
    internal enum ShaderPropertyType : byte
    {
        /// <summary>float（uniform1f）。</summary>
        Float,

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
    /// 一条着色器属性的值：struct，数值部分统一存进一个 <see cref="Matrix4x4"/>，不用 FieldOffset 做联合。
    /// Float / Vector / Color 都落在这个矩阵的第一行，Matrix 直接用整个矩阵；纹理引用单独存。
    /// <para>
    /// Shader 里没有 int 类型，属性统一按 float 处理；Color 存的是归一化到 0~1 的 vec4。
    /// </para>
    /// </summary>
    internal struct ShaderProperty : IEquatable<ShaderProperty>
    {
        /// <summary>本条属性的类型（决定用哪个 uniform 接口下发；构造后不再变化）。</summary>
        public readonly ShaderPropertyType Type;

        /// <summary>脏标记：值被写入后置 true；新建即为 true。供上层按需读取。</summary>
        public bool bDirty;

        private Matrix4x4 _storage;

        /// <summary>纹理（<see cref="ShaderPropertyType.Texture"/>）；设为 null 表示解绑该采样器。</summary>
        public Texture2D? Texture;

        /// <summary>按类型新建一条空属性，值由 ShaderProperties 的 SetXXX 原地填入。</summary>
        internal ShaderProperty(ShaderPropertyType type)
        {
            Type = type;
            bDirty = true;
            _storage = default;
            Texture = null;
        }

        /// <summary>float 值：占用矩阵第一行第一列 M11。</summary>
        public float Float
        {
            get { return _storage.M11; }
            set { _storage.M11 = value; }
        }

        /// <summary>vec4 值（Vector / Color）：占用矩阵第一行 M11~M14。</summary>
        public Vector4 Vector
        {
            get { return new Vector4(_storage.M11, _storage.M12, _storage.M13, _storage.M14); }
            set
            {
                _storage.M11 = value.X;
                _storage.M12 = value.Y;
                _storage.M13 = value.Z;
                _storage.M14 = value.W;
            }
        }

        /// <summary>颜色值：0~255 的 <see cref="Color"/> 归一化成 0~1 的 vec4 存进矩阵第一行。</summary>
        public Color Color
        {
            get
            {
                return new Color((byte)Math.Clamp(_storage.M11 * 255f, 0f, 255f),
                                 (byte)Math.Clamp(_storage.M12 * 255f, 0f, 255f),
                                 (byte)Math.Clamp(_storage.M13 * 255f, 0f, 255f),
                                 (byte)Math.Clamp(_storage.M14 * 255f, 0f, 255f));
            }
            set
            {
                Vector = new Vector4(value.R / 255f, value.G / 255f, value.B / 255f, value.A / 255f);
            }
        }

        /// <summary>mat4 值：直接读写整个存储矩阵。</summary>
        public Matrix4x4 Matrix
        {
            get { return _storage; }
            set { _storage = value; }
        }

        /// <summary>原地重置为默认值：保留 Type 和槽位本身，只清值并置脏。</summary>
        internal void Reset()
        {
            _storage = default;
            Texture = null;
            bDirty = true;
        }

        /// <summary>把另一条同类型属性的值复制进本槽（Type 只读，调用方需保证类型一致）。source 按只读引用传入，不复制整条 ShaderProperty。</summary>
        internal void CopyValuesFrom(in ShaderProperty source)
        {
            switch (Type)
            {
                case ShaderPropertyType.Vector:
                case ShaderPropertyType.Color:
                    _storage.M11 = source._storage.M11;
                    _storage.M12 = source._storage.M12;
                    _storage.M13 = source._storage.M13;
                    _storage.M14 = source._storage.M14;
                    break;
                case ShaderPropertyType.Matrix:
                    _storage = source._storage;
                    break;
                case ShaderPropertyType.Texture:
                    Texture = source.Texture;
                    break;
                default:
                    _storage.M11 = source._storage.M11;
                    break;
            }
            bDirty = true;
        }

        /// <summary>按值判等：先比 Type，再按 Type 比较底层存储（纹理按引用）。脏标记不参与比较，in 参数避免复制整条 ShaderProperty。</summary>
        internal bool ValueEquals(in ShaderProperty other)
        {
            if (Type != other.Type) return false;
            switch (Type)
            {
                case ShaderPropertyType.Vector:
                case ShaderPropertyType.Color:
                    return _storage.M11 == other._storage.M11
                        && _storage.M12 == other._storage.M12
                        && _storage.M13 == other._storage.M13
                        && _storage.M14 == other._storage.M14;
                case ShaderPropertyType.Matrix:
                    return _storage.M11 == other._storage.M11
                        && _storage.M12 == other._storage.M12
                        && _storage.M13 == other._storage.M13
                        && _storage.M14 == other._storage.M14
                        && _storage.M21 == other._storage.M21
                        && _storage.M22 == other._storage.M22
                        && _storage.M23 == other._storage.M23
                        && _storage.M24 == other._storage.M24
                        && _storage.M31 == other._storage.M31
                        && _storage.M32 == other._storage.M32
                        && _storage.M33 == other._storage.M33
                        && _storage.M34 == other._storage.M34
                        && _storage.M41 == other._storage.M41
                        && _storage.M42 == other._storage.M42
                        && _storage.M43 == other._storage.M43
                        && _storage.M44 == other._storage.M44;
                case ShaderPropertyType.Texture:
                    return ReferenceEquals(Texture, other.Texture);
                default:
                    return _storage.M11 == other._storage.M11;
            }
        }

        /// <summary>按值判等：先比 Type，再按 Type 取对应字段比较（纹理按引用）。脏标记不参与比较。</summary>
        public bool Equals(ShaderProperty other)
        {
            return ValueEquals(in other);
        }

        /// <summary>按值判等（与 == 一致）。</summary>
        public override bool Equals(object? obj)
        {
            return obj is ShaderProperty other && Equals(other);
        }

        /// <summary>按值不等：== 的取反。</summary>
        public static bool operator ==(ShaderProperty a, ShaderProperty b)
        {
            return a.Equals(b);
        }

        /// <summary>按值不等：== 的取反。</summary>
        public static bool operator !=(ShaderProperty a, ShaderProperty b)
        {
            return !a.Equals(b);
        }

        /// <summary>哈希：按 Type 取对应值字段（与 == 使用的字段一致）。</summary>
        public override int GetHashCode()
        {
            switch (Type)
            {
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
