using System.Buffers.Binary;
using System.Numerics;
using System.Text.RegularExpressions;

namespace KFramework.MonoGame
{
    public abstract partial class WebGLShaderProgramBase
    {
        /// <summary>
        /// C# 侧解析 GLSL <c>layout(std140) uniform Name { ... };</c> 并计算 std140 成员偏移，
        /// 用来把 <see cref="ShaderProperties"/> 的数值属性按偏移打包进 UBO（无需改 JS/TS 反射接口）。
        /// <para>
        /// 只支持引擎属性表能表达的类型：float / vec2 / vec3 / vec4 / mat4 / mat3；sampler 不能进 UBO。
        /// 成员类型直接用 <see cref="ShaderPropertyType"/> 表示，分量数由 <see cref="Member.FloatCount"/> 决定。
        /// </para>
        /// </summary>
        internal sealed class ShaderUniformBlockLayout
        {
            private sealed class Member
            {
                public int Offset;
                public ShaderPropertyType Type;
                public int FloatCount;
            }

            private readonly Dictionary<string, Member> _members = new(StringComparer.Ordinal);

            public string BlockName { get; }
            public int SizeInBytes { get; }

            private ShaderUniformBlockLayout(string blockName, Dictionary<string, Member> members, int sizeInBytes)
            {
                BlockName = blockName;
                _members = members;
                SizeInBytes = sizeInBytes;
            }

            /// <summary>从 GLSL 源码里解析指定 std140 块；找不到返回 null。</summary>
            public static ShaderUniformBlockLayout? Parse(string source, string blockName)
            {
                string cleaned = Regex.Replace(source, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
                cleaned = Regex.Replace(cleaned, @"//[^\r\n]*", string.Empty);

                Match match = Regex.Match(cleaned,
                    @"layout\s*\(\s*std140\s*\)\s*uniform\s+" + Regex.Escape(blockName) + @"\s*\{([^}]*)\}\s*;?",
                    RegexOptions.Singleline);
                if (!match.Success)
                {
                    return null;
                }

                var members = new Dictionary<string, Member>(StringComparer.Ordinal);
                int offset = 0;

                foreach (string raw in match.Groups[1].Value.Split(';'))
                {
                    string decl = raw.Trim();
                    if (decl.Length == 0)
                    {
                        continue;
                    }
                    Match field = Regex.Match(decl, @"^(\w+)\s+(\w+)\s*(\[\s*\d+\s*\])?$");
                    if (!field.Success)
                    {
                        throw new InvalidOperationException($"无法解析 std140 块「{blockName}」的成员声明：{decl}");
                    }

                    string type = field.Groups[1].Value;
                    string name = field.Groups[2].Value;
                    if (!TryGetTypeInfo(type, out ShaderPropertyType propertyType, out int floatCount, out int align, out int size))
                    {
                        throw new InvalidOperationException($"std140 块「{blockName}」的成员 {name} 类型不支持：{type}");
                    }

                    if (field.Groups[3].Success)
                    {
                        // std140 数组每个元素按 vec4（16 字节）对齐。
                        align = 16;
                        size = WebGL_ShaderFunc.AlignUp(size, 16);
                        floatCount = size / 4;
                    }

                    offset = WebGL_ShaderFunc.AlignUp(offset, align);
                    members.Add(name, new Member { Offset = offset, Type = propertyType, FloatCount = floatCount });
                    offset += size;
                }

                return new ShaderUniformBlockLayout(blockName, members, WebGL_ShaderFunc.AlignUp(offset, 16));
            }

            /// <summary>某个属性名是否落在本 std140 块里（逐笔覆盖块是否破坏 SRP Batcher 的判定依据）。</summary>
            public bool HasMember(string name)
            {
                return _members.ContainsKey(name);
            }

            /// <summary>按成员名把一条 <see cref="ShaderProperty"/> 写到 std140 偏移处；不是本块成员时返回 false。</summary>
            public bool TryWrite(string name, in ShaderProperty property, Span<byte> destination)
            {
                if (!_members.TryGetValue(name, out Member? member))
                {
                    return false;
                }
                int writeBytes = member.FloatCount * 4;
                if (member.Offset + writeBytes > destination.Length)
                {
                    throw new InvalidOperationException($"std140 块「{BlockName}」的成员 {name} 超出缓冲大小。");
                }

                Span<byte> slot = destination.Slice(member.Offset, writeBytes);
                switch (member.Type)
                {
                    case ShaderPropertyType.Float:
                        BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(0, 4), property.Float);
                        break;
                    case ShaderPropertyType.Vector:
                    case ShaderPropertyType.Color:
                        {
                            Vector4 value = property.Vector;
                            if (member.FloatCount >= 1) BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(0, 4), value.X);
                            if (member.FloatCount >= 2) BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(4, 4), value.Y);
                            if (member.FloatCount >= 3) BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(8, 4), value.Z);
                            if (member.FloatCount >= 4) BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(12, 4), value.W);
                            break;
                        }
                    case ShaderPropertyType.Matrix:
                        if (member.FloatCount == 16)
                        {
                            // 与 uniformMatrix4fv 同一份行主序字节：WebGL 按列主序解释后等价于矩阵转置。
                            property.Matrix.GetSpan().CopyTo(slot.Slice(0, 64));
                        }
                        else
                        {
                            throw new NotSupportedException($"std140 块「{BlockName}」的 mat3 成员 {name} 暂不支持写入。");
                        }
                        break;
                    default:
                        throw new NotSupportedException($"std140 块「{BlockName}」的成员类型 {member.Type} 不能写入 UBO。");
                }
                return true;
            }

            private static bool TryGetTypeInfo(string type, out ShaderPropertyType propertyType, out int floatCount, out int align, out int size)
            {
                switch (type)
                {
                    case "float":
                        propertyType = ShaderPropertyType.Float; floatCount = 1; align = 4; size = 4; return true;
                    case "vec2":
                        propertyType = ShaderPropertyType.Vector; floatCount = 2; align = 8; size = 8; return true;
                    case "vec3":
                        propertyType = ShaderPropertyType.Vector; floatCount = 3; align = 16; size = 12; return true;
                    case "vec4":
                        propertyType = ShaderPropertyType.Vector; floatCount = 4; align = 16; size = 16; return true;
                    case "mat4":
                        propertyType = ShaderPropertyType.Matrix; floatCount = 16; align = 16; size = 64; return true;
                    case "mat3":
                        propertyType = ShaderPropertyType.Matrix; floatCount = 9; align = 16; size = 48; return true;
                    default:
                        propertyType = default; floatCount = 0; align = 0; size = 0; return false;
                }
            }
        }
    }
}
