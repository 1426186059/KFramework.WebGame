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
            /// 把本块改写成「每个成员一个定长数组」形式（Cocos 合并 VB 模式用 <c>vInstanceID</c> 索引），
            /// 并把这个块之后的片元代码里对成员名的引用替换成 <c>成员名[vInstanceID]</c>。
            /// <para>
            /// 不用结构体数组：ANGLE/D3D11 对 uniform block 内 struct 数组的动态下标会把着色器编译器卡死；
            /// 平行数组的 std140 步长与 <see cref="SizeInBytes"/> 一致，C# 侧打包无需改动。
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

                var declarations = new List<string>();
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
                        throw new InvalidOperationException($"无法改写 std140 块「{BlockName}」的成员声明：{decl}");
                    }
                    declarations.Add(field.Groups[1].Value + " " + field.Groups[2].Value + "[" + maxObjects + "];");
                }

                string arrayBlock =
                    "layout(std140) uniform " + BlockName + "\n{\n    " +
                    string.Join("\n    ", declarations) + "\n};";

                string before = source.Substring(0, match.Index);
                string after = source.Substring(match.Index + match.Length);
                foreach (string name in _members.Keys)
                {
                    after = Regex.Replace(after, @"\b" + Regex.Escape(name) + @"\b",
                        name + "[vInstanceID]");
                }

                string result = before + arrayBlock + after;
                if (!Regex.IsMatch(result, @"\bflat\s+in\s+int\s+vInstanceID\s*;"))
                {
                    result = Regex.Replace(result, @"(#version\s+300\s+es[^\r\n]*)",
                        "$1\nflat in int vInstanceID;");
                }
                return result;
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
