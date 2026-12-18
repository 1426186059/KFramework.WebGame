using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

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
            ref ShaderProperty property = ref GetOrCreate(name, ShaderPropertyType.Float);
            if (property.Float == value && !property.bDirty) return;
            property.Float = value;
            MarkDirty(ref property);
        }

        /// <summary>设置 vec4 属性（对应着色器里的 uniform vec4）。值未变且不脏时不标脏、不推进版本。</summary>
        public void SetVector(string name, Vector4 value)
        {
            ref ShaderProperty property = ref GetOrCreate(name, ShaderPropertyType.Vector);
            if (property.Vector == value && !property.bDirty) return;
            property.Vector = value;
            MarkDirty(ref property);
        }

        /// <summary>设置 vec3 属性（对应着色器里的 uniform vec3；w 补 0）。值未变且不脏时不标脏、不推进版本。</summary>
        public void SetVector(string name, Vector3 value)
        {
            ref ShaderProperty property = ref GetOrCreate(name, ShaderPropertyType.Vector);
            Vector4 packed = new(value.X, value.Y, value.Z, 0f);
            if (property.Vector == packed && !property.bDirty) return;
            property.Vector = packed;
            MarkDirty(ref property);
        }

        /// <summary>设置颜色属性：0~255 的 <see cref="Color"/> 会归一化成 0~1 的 vec4 下发（照 Unity 的 SetColor）。值未变且不脏时不标脏。</summary>
        public void SetColor(string name, Color value)
        {
            ref ShaderProperty property = ref GetOrCreate(name, ShaderPropertyType.Color);
            if (property.Color == value && !property.bDirty) return;
            property.Color = value;
            MarkDirty(ref property);
        }

        /// <summary>设置 mat4 属性（对应着色器里的 uniform mat4）。值未变且不脏时不标脏、不推进版本。</summary>
        public void SetMatrix(string name, in Matrix4x4 value)
        {
            ref ShaderProperty property = ref GetOrCreate(name, ShaderPropertyType.Matrix);
            if (property.Matrix == value && !property.bDirty) return;
            property.Matrix = value;
            MarkDirty(ref property);
        }

        /// <summary>设置纹理属性（对应着色器里的 uniform sampler2D）；传 null 表示解绑该采样器。引用未变且不脏时不标脏。</summary>
        public void SetTexture(string name, Texture2D? value)
        {
            ref ShaderProperty property = ref GetOrCreate(name, ShaderPropertyType.Texture);
            if (ReferenceEquals(property.Texture, value) && !property.bDirty) return;
            property.Texture = value;
            MarkDirty(ref property);
        }

        /// <summary>把一条属性标记为脏并推进版本号，供渲染层按下发撤销脏标记。</summary>
        private void MarkDirty(ref ShaderProperty property)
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

        /// <summary>取属性值：设过返回 true，否则 false（false 时 property 为 default，调用方必须先看返回值）。</summary>
        public bool TryGetProperty(string name, out ShaderProperty property)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            if (_properties.TryGetValue(name, out property)) return true;
            property = default;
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

        /// <summary>取 vec4 属性；没设过时按 Vector 建槽并返回零向量。</summary>
        public Vector4 GetVector(string name)
        {
            return GetOrCreate(name, ShaderPropertyType.Vector).Vector;
        }

        /// <summary>取颜色属性（存的是 0~1，这里还原成 0~255 的 <see cref="Color"/>）；没设过时按 Color 建槽并返回黑色。</summary>
        public Color GetColor(string name)
        {
            return GetOrCreate(name, ShaderPropertyType.Color).Color;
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

        /// <summary>原地清空全部属性的值：字典条目与槽位都复用，只清值并置脏，不产生分配。</summary>
        public void ClearProperties()
        {
            _properties.Clear();
            PropertiesVersion++;
        }

        /// <summary>把另一张属性表合并进来：值不同或本槽已脏才复制并置脏，供渲染层按脏标记下发。</summary>
        internal void MergeFrom(ShaderProperties source)
        {
            ArgumentNullException.ThrowIfNull(source);
            foreach (string name in source._properties.Keys)
            {
                ref ShaderProperty sourceProperty = ref source.GetPropertyRef(name);
                ref ShaderProperty target = ref GetOrCreate(name, sourceProperty.Type);
                if (!target.bDirty && target.ValueEquals(in sourceProperty))
                {
                    continue;
                }
                target.CopyValuesFrom(in sourceProperty);
                PropertiesVersion++;
            }
        }

        /// <summary>把全部属性置脏：切换程序或采样器变化时强制全量重灌。</summary>
        internal void MarkAllDirty()
        {
            foreach (string name in _properties.Keys)
            {
                ref ShaderProperty property = ref CollectionsMarshal.GetValueRefOrNullRef(_properties, name);
                property.bDirty = true;
            }
            PropertiesVersion++;
        }

        /// <summary>按名取已有属性的原地引用；不存在时抛异常。只查已有槽，不会创建新槽。</summary>
        internal ref ShaderProperty GetPropertyRef(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ref ShaderProperty property = ref CollectionsMarshal.GetValueRefOrNullRef(_properties, name);
            if (Unsafe.IsNullRef(ref property)) throw new KeyNotFoundException($"着色器属性不存在: {name}");
            return ref property;
        }

        /// <summary>把指定属性标记为干净（已下发）；只改脏标记，不推进版本号。</summary>
        internal void MarkClean(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ref ShaderProperty property = ref CollectionsMarshal.GetValueRefOrNullRef(_properties, name);
            if (Unsafe.IsNullRef(ref property)) return;
            property.bDirty = false;
        }

        /// <summary>写入一条属性并推进版本号（同名覆盖；值复制进已有槽位，不共享可变对象）。</summary>
        protected void Set(string name, ShaderProperty property)
        {
            ref ShaderProperty target = ref GetOrCreate(name, property.Type);
            target.CopyValuesFrom(property);
            PropertiesVersion++;
        }

        /// <summary>
        /// 按名取（或新建）指定类型的槽位：存在且同类型就复用，只有不存在或类型变化才新建。
        /// 返回 ref，写入路径直接原地改槽，避免 struct 值拷贝丢失写入。
        /// </summary>
        internal ref ShaderProperty GetOrCreate(string name, ShaderPropertyType type)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ref ShaderProperty property = ref CollectionsMarshal.GetValueRefOrAddDefault(_properties, name, out bool exists);
            if (exists && property.Type == type) return ref property;
            property = new ShaderProperty(type);
            return ref property;
        }
    }
}
