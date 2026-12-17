using System.Numerics;

namespace KFramework.MonoGame
{
    public class ShaderProperties
    {
        /// <summary>主贴图属性名（照 Unity shader 的 _MainTex）：所有 shader 的主贴图 sampler 统一用这个名字。</summary>
        public const string DefaultMainTextureName = "_MainTex";

        /// <summary>主 MVP 矩阵 uniform 名：所有 WebGL shader 的主矩阵统一用这个名字。</summary>
        public const string DefaultMainMVPMatrixName = "uProjection";

        /// <summary>属性表（按需分配：没调过 SetXXX 就不会有字典）。</summary>
        private readonly Dictionary<string, ShaderProperty> _properties = new();

        /// <summary>属性版本号：每次属性增删改 +1，供渲染层判断内容有没有变。</summary>
        public int PropertiesVersion { get; private set; }

        /// <summary>当前的属性表（只读视图；没设过属性时为空表）。</summary>
        public IReadOnlyDictionary<string, ShaderProperty> Properties
        {
            get { return _properties; }
        }

        /// <summary>是否从未分配过属性槽（ClearProperties 只清值不清槽，清完仍为 false）。</summary>
        public bool IsEmpty
        {
            get { return _properties is null || _properties.Count == 0; }
        }

        /// <summary>设置 float 属性（对应着色器里的 uniform float）。值未变且不脏时不标脏、不推进版本。</summary>
        public void SetFloat(string name, float value)
        {
            ShaderProperty property = GetOrCreate(name, ShaderPropertyType.Float);
            if (property.Float == value && !property.bDirty) return;
            property.Float = value;
            MarkDirty(property);
        }

        /// <summary>设置 int 属性（对应着色器里的 uniform int / bool / 枚举）。值未变且不脏时不标脏、不推进版本。</summary>
        public void SetInt(string name, int value)
        {
            ShaderProperty property = GetOrCreate(name, ShaderPropertyType.Int);
            if (property.Int == value && !property.bDirty) return;
            property.Int = value;
            MarkDirty(property);
        }

        /// <summary>设置 vec4 属性（对应着色器里的 uniform vec4）。值未变且不脏时不标脏、不推进版本。</summary>
        public void SetVector(string name, Vector4 value)
        {
            ShaderProperty property = GetOrCreate(name, ShaderPropertyType.Vector);
            if (property.Vector == value && !property.bDirty) return;
            property.Vector = value;
            MarkDirty(property);
        }

        /// <summary>设置 vec3 属性（对应着色器里的 uniform vec3；w 补 0）。值未变且不脏时不标脏、不推进版本。</summary>
        public void SetVector(string name, Vector3 value)
        {
            ShaderProperty property = GetOrCreate(name, ShaderPropertyType.Vector);
            Vector4 packed = new(value.X, value.Y, value.Z, 0f);
            if (property.Vector == packed && !property.bDirty) return;
            property.Vector = packed;
            MarkDirty(property);
        }

        /// <summary>设置颜色属性：0~255 的 <see cref="Color"/> 会归一化成 0~1 的 vec4 下发（照 Unity 的 SetColor）。值未变且不脏时不标脏。</summary>
        public void SetColor(string name, Color value)
        {
            ShaderProperty property = GetOrCreate(name, ShaderPropertyType.Color);
            Vector4 packed = new(value.R / 255f, value.G / 255f, value.B / 255f, value.A / 255f);
            if (property.Vector == packed && !property.bDirty) return;
            property.Vector = packed;
            MarkDirty(property);
        }

        /// <summary>设置 mat4 属性（对应着色器里的 uniform mat4）。值未变且不脏时不标脏、不推进版本。</summary>
        public void SetMatrix(string name, in Matrix4x4 value)
        {
            ShaderProperty property = GetOrCreate(name, ShaderPropertyType.Matrix);
            if (property.Matrix == value && !property.bDirty) return;
            property.Matrix = value;
            MarkDirty(property);
        }

        /// <summary>设置纹理属性（对应着色器里的 uniform sampler2D）；传 null 表示解绑该采样器。引用未变且不脏时不标脏。</summary>
        public void SetTexture(string name, Texture2D? value)
        {
            ShaderProperty property = GetOrCreate(name, ShaderPropertyType.Texture);
            if (ReferenceEquals(property.Texture, value) && !property.bDirty) return;
            property.Texture = value;
            MarkDirty(property);
        }

        /// <summary>把一条属性标记为脏并推进版本号，供渲染层按下发撤销脏标记。</summary>
        private void MarkDirty(ShaderProperty property)
        {
            property.bDirty = true;
            PropertiesVersion++;
        }

        /// <summary>是否设过该属性（不看着色器里有没有，只看这里设没设）。</summary>
        public bool HasProperty(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            return _properties is not null && _properties.ContainsKey(name);
        }

        /// <summary>取属性值：设过返回 true，否则 false（false 时 property 为 null，调用方必须先看返回值）。</summary>
        public bool TryGetProperty(string name, out ShaderProperty property)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            if (_properties.TryGetValue(name, out ShaderProperty? value))
            {
                property = value;
                return true;
            }
            property = null!;
            return false;
        }

        /// <summary>取属性类型；没设过时返回 Float（只查询，不建槽）。</summary>
        public ShaderPropertyType GetPropertyType(string name)
        {
            return TryGetProperty(name, out ShaderProperty property) ? property.Type : ShaderPropertyType.Float;
        }

        /// <summary>取 float 属性；没设过时按 Float 建槽并返回 0。</summary>
        public float GetFloat(string name)
        {
            return GetOrCreate(name, ShaderPropertyType.Float).Float;
        }

        /// <summary>取 int 属性；没设过时按 Int 建槽并返回 0。</summary>
        public int GetInt(string name)
        {
            return GetOrCreate(name, ShaderPropertyType.Int).Int;
        }

        /// <summary>取 vec4 属性；没设过时按 Vector 建槽并返回零向量。</summary>
        public Vector4 GetVector(string name)
        {
            return GetOrCreate(name, ShaderPropertyType.Vector).Vector;
        }

        /// <summary>取颜色属性（存的是 0~1，这里还原成 0~255 的 <see cref="Color"/>）；没设过时按 Color 建槽并返回黑色。</summary>
        public Color GetColor(string name)
        {
            Vector4 v = GetOrCreate(name, ShaderPropertyType.Color).Vector;
            return new Color((byte)Math.Clamp(v.X * 255f, 0f, 255f),
                             (byte)Math.Clamp(v.Y * 255f, 0f, 255f),
                             (byte)Math.Clamp(v.Z * 255f, 0f, 255f),
                             (byte)Math.Clamp(v.W * 255f, 0f, 255f));
        }

        /// <summary>取 mat4 属性；没设过时按 Matrix 建槽并返回零矩阵。</summary>
        public Matrix4x4 GetMatrix(string name)
        {
            return GetOrCreate(name, ShaderPropertyType.Matrix).Matrix;
        }

        /// <summary>取纹理属性；没设过时按 Texture 建槽并返回 null。</summary>
        public Texture2D? GetTexture(string name)
        {
            return GetOrCreate(name, ShaderPropertyType.Texture).Texture;
        }

        /// <summary>原地清空全部属性的值：字典条目与 ShaderProperty 实例都复用，只清值并置脏，不产生分配。</summary>
        public void ClearProperties()
        {
            if (_properties.Count == 0) return;
            foreach (ShaderProperty property in _properties.Values)
            {
                property.Reset();
            }
            PropertiesVersion++;
        }

        /// <summary>把另一张属性表合并进来：值不同或本槽已脏才复制并置脏，供渲染层按脏标记下发。</summary>
        internal void MergeFrom(ShaderProperties source)
        {
            foreach (KeyValuePair<string, ShaderProperty> pair in source.Properties)
            {
                ShaderProperty property = pair.Value;
                ShaderProperty target = GetOrCreate(pair.Key, property.Type);
                if (target == property && !target.bDirty)
                {
                    continue;
                }
                target.CopyValuesFrom(property);
                PropertiesVersion++;
            }
        }

        /// <summary>把全部属性置脏：切换程序或采样器变化时强制全量重灌。</summary>
        internal void MarkAllDirty()
        {
            foreach (ShaderProperty property in _properties.Values)
            {
                property.bDirty = true;
            }
            PropertiesVersion++;
        }

        /// <summary>写入一条属性并推进版本号（同名覆盖；值复制进已有实例，不共享可变对象）。</summary>
        protected void Set(string name, ShaderProperty property)
        {
            ArgumentNullException.ThrowIfNull(property);
            ShaderProperty target = GetOrCreate(name, property.Type);
            target.CopyValuesFrom(property);
            PropertiesVersion++;
        }

        /// <summary>
        /// 按名取（或新建）指定类型的槽位：存在且同类型就复用，只有不存在或类型变化才 New。
        /// 写入路径由调用方在写完值后推进版本号；读取路径建默认槽不推进。
        /// </summary>
        internal ShaderProperty GetOrCreate(string name, ShaderPropertyType type)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            if (_properties.TryGetValue(name, out ShaderProperty? property) && property.Type == type)
            {
                return property;
            }
            property = new ShaderProperty(type);
            _properties[name] = property;
            return property;
        }
    }
}
