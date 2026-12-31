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
        /// 只支持引擎属性表能表达的类型：float / vec2 / vec3 / vec4 / mat4；sampler 不能进 UBO。
        /// </para>
        /// </summary>
        internal sealed class ShaderUniformBlockLayout
        {
            private enum ValueKind : byte
            {
                Float,
                Vec2,
                Vec3,
                Vec4,
                Mat4,
                Mat3,
            }

            private sealed class Member
            {
                public int Offset;
                public ValueKind Kind;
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
                    if (!TryGetTypeInfo(type, out ValueKind kind, out int align, out int size))
                    {
                        throw new InvalidOperationException($"std140 块「{blockName}」的成员 {name} 类型不支持：{type}");
                    }

                    if (field.Groups[3].Success)
                    {
                        // std140 数组每个元素按 vec4（16 字节）对齐。
                        align = 16;
                        size = WebGL_ShaderFunc.AlignUp(size, 16);
                    }

                    offset = WebGL_ShaderFunc.AlignUp(offset, align);
                    members.Add(name, new Member { Offset = offset, Kind = kind });
                    offset += size;
                }

                return new ShaderUniformBlockLayout(blockName, members, WebGL_ShaderFunc.AlignUp(offset, 16));
            }

            /// <summary>
            /// 把本块改写成「单个 vec4 扁平数组」形式（Cocos 合并 VB 模式用 <c>vInstanceID</c> 索引）：
            /// 每物体固定占 <see cref="SizeInBytes"/> 字节 = <c>SizeInBytes / 16</c> 个 vec4，
            /// 与 C# 侧逐物体打包的字节布局逐字节一致；块之后的片元代码里对成员的引用替换为按偏移取值的表达式。
            /// <para>
            /// 既不用 struct 数组（部分 WebGL2 实现对动态下标会卡死编译器），也不用按类型拆的平行数组
            /// （平行数组会把同类型成员挤到一段，和逐物体紧排的 C# 记录错位）。
            /// </para>
            /// </summary>
            public string RewriteToObjectArray(string source, int maxObjects)
            {
                Match match = Regex.Match(source,
                    @"layout\s*\(\s*std140\s*\)\s*uniform\s+" + Regex.Escape(BlockName) + @"\s*\{([^}]*)\}\s*;?",
                    RegexOptions.Singleline);
                if (!match.Success)
                {
                    return source;
                }

                int vec4PerObject = SizeInBytes / 16;
                string arrayBlock =
                    "layout(std140) uniform " + BlockName + "\n{\n" +
                    "    vec4 uMaterial[" + maxObjects + " * " + vec4PerObject + "];\n" +
                    "};";

                string before = source.Substring(0, match.Index);
                string after = source.Substring(match.Index + match.Length);
                foreach (KeyValuePair<string, Member> pair in _members)
                {
                    after = Regex.Replace(after, @"\b" + Regex.Escape(pair.Key) + @"\b",
                        BuildMemberAccess(pair.Value, vec4PerObject));
                }

                string result = before + arrayBlock + after;
                if (!Regex.IsMatch(result, @"\bflat\s+in\s+int\s+vInstanceID\s*;"))
                {
                    result = Regex.Replace(result, @"(#version\s+300\s+es[^\r\n]*)",
                        "$1\nflat in int vInstanceID;");
                }
                return result;
            }

            /// <summary>生成从 <c>uMaterial[vInstanceID * 步长 + 偏移]</c> 读取某个成员的 GLSL 表达式。</summary>
            private static string BuildMemberAccess(Member member, int vec4PerObject)
            {
                string Slot(int extra)
                {
                    return "uMaterial[vInstanceID * " + vec4PerObject + " + " + (member.Offset / 16 + extra) + "]";
                }

                int component = (member.Offset % 16) / 4;
                switch (member.Kind)
                {
                    case ValueKind.Float:
                        return Slot(0) + "." + "xyzw"[component];
                    case ValueKind.Vec2:
                        return Slot(0) + "." + "xyzw".Substring(component, 2);
                    case ValueKind.Vec3:
                        return Slot(0) + "." + "xyzw".Substring(component, 3);
                    case ValueKind.Vec4:
                        return Slot(0);
                    case ValueKind.Mat4:
                        return "mat4(" + Slot(0) + ", " + Slot(1) + ", " + Slot(2) + ", " + Slot(3) + ")";
                    default:
                        throw new NotSupportedException($"无法改写 std140 成员类型：{member.Kind}");
                }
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
                if (member.Offset + GetWriteBytes(member.Kind) > destination.Length)
                {
                    throw new InvalidOperationException($"std140 块「{BlockName}」的成员 {name} 超出缓冲大小。");
                }

                Span<byte> slot = destination.Slice(member.Offset);
                switch (member.Kind)
                {
                    case ValueKind.Float:
                        BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(0, 4), property.Float);
                        break;
                    case ValueKind.Vec2:
                        BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(0, 4), property.Vector.X);
                        BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(4, 4), property.Vector.Y);
                        break;
                    case ValueKind.Vec3:
                        BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(0, 4), property.Vector.X);
                        BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(4, 4), property.Vector.Y);
                        BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(8, 4), property.Vector.Z);
                        break;
                    case ValueKind.Vec4:
                        BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(0, 4), property.Vector.X);
                        BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(4, 4), property.Vector.Y);
                        BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(8, 4), property.Vector.Z);
                        BinaryPrimitives.WriteSingleLittleEndian(slot.Slice(12, 4), property.Vector.W);
                        break;
                    case ValueKind.Mat4:
                        // 与 uniformMatrix4fv 同一份行主序字节：WebGL 按列主序解释后等价于矩阵转置。
                        property.Matrix.GetSpan().CopyTo(slot.Slice(0, 64));
                        break;
                    case ValueKind.Mat3:
                        throw new NotSupportedException($"std140 块「{BlockName}」的 mat3 成员 {name} 暂不支持写入。");
                }
                return true;
            }

            private static int GetWriteBytes(ValueKind kind)
            {
                return kind switch
                {
                    ValueKind.Float => 4,
                    ValueKind.Vec2 => 8,
                    ValueKind.Vec3 => 12,
                    ValueKind.Vec4 => 16,
                    ValueKind.Mat3 => 48,
                    ValueKind.Mat4 => 64,
                    _ => 0,
                };
            }

            private static bool TryGetTypeInfo(string type, out ValueKind kind, out int align, out int size)
            {
                switch (type)
                {
                    case "float":
                        kind = ValueKind.Float; align = 4; size = 4; return true;
                    case "vec2":
                        kind = ValueKind.Vec2; align = 8; size = 8; return true;
                    case "vec3":
                        kind = ValueKind.Vec3; align = 16; size = 12; return true;
                    case "vec4":
                        kind = ValueKind.Vec4; align = 16; size = 16; return true;
                    case "mat4":
                        kind = ValueKind.Mat4; align = 16; size = 64; return true;
                    case "mat3":
                        kind = ValueKind.Mat3; align = 16; size = 48; return true;
                    default:
                        kind = default; align = 0; size = 0; return false;
                }
            }
        }
    }
}
