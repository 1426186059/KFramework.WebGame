using System.Text;
using System.Text.RegularExpressions;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 引擎内 WGSL 静态反射器（照 wgpu/naga 的反射思路，取代原先 TS 侧的解析）：
    /// 解析 <c>@group/@binding</c> 变量声明、入口函数可达调用链的阶段可见性、struct uniform 布局。
    /// 用到的枚举与数据结构全部收在本类内部。
    /// </summary>
    internal static class WebGPU_WgslReflection
    {
        /// <summary>WGSL 绑定的资源种类（与 WebGPU 绑定组布局一一对应）。</summary>
        internal enum BindingKind
        {
            Uniform,
            StorageRead,
            StorageReadWrite,
            Texture,
            Sampler,
            StorageTexture,
        }

        /// <summary>uniform struct 的顶层成员及其反射算出的字节偏移。</summary>
        internal sealed class StructField
        {
            internal string Name = string.Empty;
            internal int Offset;
            internal int Size;
            internal string Kind = "other";
        }

        /// <summary>一个 <c>@group/@binding var&lt;uniform&gt;</c> 变量及其成员布局。</summary>
        internal sealed class UniformInfo
        {
            internal int Group;
            internal int Binding;
            internal string Name = string.Empty;
            internal string TypeName = string.Empty;
            internal int Size;
            internal StructField[] Fields = Array.Empty<StructField>();
        }

        /// <summary>一个 <c>@group/@binding</c> 资源绑定：类型、阶段可见性与布局参数。</summary>
        internal sealed class BindingInfo
        {
            internal int Group;
            internal int Binding;
            internal string Name = string.Empty;
            internal BindingKind Kind;
            internal int Visibility;
            internal string SampleType = "float";
            internal string ViewDimension = "2d";
            internal bool Multisampled;
            internal string SamplerType = "filtering";
            internal string StorageFormat = "rgba8unorm";
            internal string StorageAccess = "write-only";
        }

        /// <summary>
        /// WGSL 反射结果：绑定组布局与 uniform 成员布局。
        /// TS 侧不再解析着色器，只把这里生成的布局描述交给 WebGPU。
        /// </summary>
        internal sealed class Reflection
        {
            internal BindingInfo[] Bindings = Array.Empty<BindingInfo>();
            internal UniformInfo[] Uniforms = Array.Empty<UniformInfo>();

            /// <summary>把反射结果转成跨 JS 边界的绑定组布局描述（组内条目按 binding 升序）。</summary>
            internal WebGpuBindGroupLayoutDescriptor[] BuildBindGroupLayoutDescriptors()
            {
                if (Bindings.Length == 0)
                {
                    return Array.Empty<WebGpuBindGroupLayoutDescriptor>();
                }

                int maxGroup = -1;
                foreach (BindingInfo binding in Bindings)
                {
                    if (binding.Group > maxGroup) maxGroup = binding.Group;
                }
                if (maxGroup < 0)
                {
                    return Array.Empty<WebGpuBindGroupLayoutDescriptor>();
                }

                var groups = new List<BindingInfo>[maxGroup + 1];
                foreach (BindingInfo binding in Bindings)
                {
                    if (binding.Group < 0 || binding.Group > maxGroup) continue;
                    groups[binding.Group] ??= new List<BindingInfo>();
                    groups[binding.Group].Add(binding);
                }

                var result = new WebGpuBindGroupLayoutDescriptor[maxGroup + 1];
                for (int group = 0; group <= maxGroup; group++)
                {
                    var entries = new List<WebGpuBindGroupLayoutEntryDescriptor>();
                    if (groups[group] is not null)
                    {
                        groups[group].Sort((a, b) => a.Binding.CompareTo(b.Binding));
                        foreach (BindingInfo binding in groups[group])
                        {
                            entries.Add(BuildLayoutEntry(binding));
                        }
                    }
                    result[group] = new WebGpuBindGroupLayoutDescriptor { Entries = entries.ToArray() };
                }
                return result;
            }

            private static WebGpuBindGroupLayoutEntryDescriptor BuildLayoutEntry(BindingInfo binding)
            {
                var entry = new WebGpuBindGroupLayoutEntryDescriptor
                {
                    Binding = binding.Binding,
                    Visibility = binding.Visibility,
                    Name = binding.Name,
                    Kind = KindName(binding.Kind),
                };
                switch (binding.Kind)
                {
                    case BindingKind.Uniform:
                        entry.Buffer = new WebGpuBufferBindingLayoutDescriptor { Type = "uniform" };
                        break;
                    case BindingKind.StorageRead:
                        entry.Buffer = new WebGpuBufferBindingLayoutDescriptor { Type = "read-only-storage" };
                        break;
                    case BindingKind.StorageReadWrite:
                        entry.Buffer = new WebGpuBufferBindingLayoutDescriptor { Type = "storage" };
                        break;
                    case BindingKind.Texture:
                        entry.Texture = new WebGpuTextureBindingLayoutDescriptor
                        {
                            SampleType = binding.SampleType,
                            ViewDimension = binding.ViewDimension,
                            Multisampled = binding.Multisampled,
                        };
                        break;
                    case BindingKind.Sampler:
                        entry.Sampler = new WebGpuSamplerBindingLayoutDescriptor { Type = binding.SamplerType };
                        break;
                    case BindingKind.StorageTexture:
                        entry.StorageTexture = new WebGpuStorageTextureBindingLayoutDescriptor
                        {
                            Access = binding.StorageAccess,
                            Format = binding.StorageFormat,
                            ViewDimension = binding.ViewDimension,
                        };
                        break;
                }
                return entry;
            }

            private static string KindName(BindingKind kind)
            {
                return kind switch
                {
                    BindingKind.Uniform => "uniform",
                    BindingKind.StorageRead => "storage-read",
                    BindingKind.StorageReadWrite => "storage-read-write",
                    BindingKind.Texture => "texture",
                    BindingKind.Sampler => "sampler",
                    BindingKind.StorageTexture => "storage-texture",
                    _ => "texture",
                };
            }
        }

        private const int StageVertex = 1;
        private const int StageFragment = 2;

        private static readonly Regex FnRegex = new(@"\bfn\s+([A-Za-z_]\w*)\s*\(");
        private static readonly Regex CallRegex = new(@"\b([A-Za-z_]\w*)\s*\(");
        private static readonly Regex StructRegex = new(@"\bstruct\s+([A-Za-z_]\w*)\s*\{([^}]*)\}");
        private static readonly Regex MatrixRegex = new(@"^mat([234])x([234])$");
        private static readonly Regex BindingRegex = new(
            @"(?:@group\s*\(\s*(?<g1>\d+)\s*\)\s*@binding\s*\(\s*(?<b1>\d+)\s*\)" +
            @"|@binding\s*\(\s*(?<b2>\d+)\s*\)\s*@group\s*\(\s*(?<g2>\d+)\s*\))" +
            @"\s*var\s*(?:<(?<space>[^>]*)>)?\s*(?<name>[A-Za-z_]\w*)\s*:\s*(?<type>[^;]+);");

        private sealed class FnInfo
        {
            internal string Name = string.Empty;
            internal string Stage = string.Empty;
            internal string Body = string.Empty;
        }

        private sealed class ParsedType
        {
            internal string Name = string.Empty;
            internal string Base = string.Empty;
            internal List<string> Args = new();
        }

        private sealed class TypeLayout
        {
            internal int Align;
            internal int Size;
            internal string Kind = "other";
            internal List<StructField>? Fields;
        }

        internal static Reflection Reflect(string source)
        {
            string code = StripComments(source);
            List<FnInfo> functions = ExtractFunctions(code);
            (string Vertex, string Fragment) stages = CollectStageBodies(functions);
            Dictionary<string, string> structs = ParseRawStructs(code);
            var structCache = new Dictionary<string, TypeLayout>(StringComparer.Ordinal);

            var bindingMap = new Dictionary<(int Group, int Binding), BindingInfo>();
            var uniformMap = new Dictionary<(int Group, int Binding), UniformInfo>();

            foreach (Match m in BindingRegex.Matches(code))
            {
                int group = ParseInt(m.Groups["g1"].Success ? m.Groups["g1"].Value : m.Groups["g2"].Value);
                int binding = ParseInt(m.Groups["b1"].Success ? m.Groups["b1"].Value : m.Groups["b2"].Value);
                string addressSpace = m.Groups["space"].Success ? m.Groups["space"].Value : string.Empty;
                string name = m.Groups["name"].Value;
                string typeText = m.Groups["type"].Value.Trim();

                if (!TryClassifyBinding(addressSpace, typeText, out BindingInfo info)) continue;
                info.Group = group;
                info.Binding = binding;
                info.Name = name;

                int visibility = 0;
                if (HasName(stages.Vertex, name)) visibility |= StageVertex;
                if (HasName(stages.Fragment, name)) visibility |= StageFragment;
                if (visibility == 0) visibility = StageVertex | StageFragment;
                info.Visibility = visibility;

                bindingMap[(group, binding)] = info;

                if (info.Kind == BindingKind.Uniform)
                {
                    UniformInfo? uniform = BuildUniformInfo(group, binding, name, typeText, structs, structCache);
                    if (uniform is not null)
                    {
                        uniformMap[(group, binding)] = uniform;
                    }
                }
            }

            var result = new Reflection();
            result.Bindings = SortedBindings(bindingMap);
            result.Uniforms = SortedUniforms(uniformMap);
            return result;
        }

        private static BindingInfo[] SortedBindings(Dictionary<(int Group, int Binding), BindingInfo> map)
        {
            var list = new List<BindingInfo>(map.Values);
            list.Sort((a, b) => a.Group != b.Group ? a.Group.CompareTo(b.Group) : a.Binding.CompareTo(b.Binding));
            return list.ToArray();
        }

        private static UniformInfo[] SortedUniforms(Dictionary<(int Group, int Binding), UniformInfo> map)
        {
            var list = new List<UniformInfo>(map.Values);
            list.Sort((a, b) => a.Group != b.Group ? a.Group.CompareTo(b.Group) : a.Binding.CompareTo(b.Binding));
            return list.ToArray();
        }

        private static int ParseInt(string text)
        {
            return int.TryParse(text.Trim(), out int value) ? value : 0;
        }

        private static string StripComments(string source)
        {
            string withoutBlock = Regex.Replace(source, @"/\*[\s\S]*?\*/", m =>
            {
                var chars = m.Value.ToCharArray();
                for (int i = 0; i < chars.Length; i++)
                {
                    if (chars[i] != '\n' && chars[i] != '\r') chars[i] = ' ';
                }
                return new string(chars);
            });
            return Regex.Replace(withoutBlock, @"//[^\n]*", string.Empty);
        }

        private static int FindMatchingBrace(string code, int open)
        {
            int depth = 0;
            for (int i = open; i < code.Length; i++)
            {
                char ch = code[i];
                if (ch == '{')
                {
                    depth++;
                }
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0) return i;
                }
            }
            return -1;
        }

        private static List<FnInfo> ExtractFunctions(string code)
        {
            var result = new List<FnInfo>();
            int pos = 0;
            while (true)
            {
                Match m = FnRegex.Match(code, pos);
                if (!m.Success) break;
                int open = code.IndexOf('{', m.Index);
                if (open < 0) break;
                int close = FindMatchingBrace(code, open);
                if (close < 0) break;

                int prevSemi = code.LastIndexOf(';', m.Index);
                int prevClose = code.LastIndexOf('}', m.Index);
                int attrStart = Math.Max(prevSemi, prevClose) + 1;
                string attrs = code.Substring(attrStart, m.Index - attrStart);
                string stage = Regex.IsMatch(attrs, @"@vertex\b") ? "vertex"
                    : Regex.IsMatch(attrs, @"@fragment\b") ? "fragment" : string.Empty;

                result.Add(new FnInfo
                {
                    Name = m.Groups[1].Value,
                    Stage = stage,
                    Body = code.Substring(open + 1, close - open - 1),
                });
                pos = close + 1;
            }
            return result;
        }

        private static (string Vertex, string Fragment) CollectStageBodies(List<FnInfo> functions)
        {
            var byName = new Dictionary<string, FnInfo>(StringComparer.Ordinal);
            foreach (FnInfo fn in functions)
            {
                byName[fn.Name] = fn;
            }

            string Collect(string stage)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var queue = new Queue<string>();
                foreach (FnInfo fn in functions)
                {
                    if (fn.Stage == stage) queue.Enqueue(fn.Name);
                }

                var bodies = new StringBuilder();
                while (queue.Count > 0)
                {
                    string name = queue.Dequeue();
                    if (!seen.Add(name)) continue;
                    if (!byName.TryGetValue(name, out FnInfo? fn)) continue;
                    bodies.Append(fn.Body).Append('\n');
                    foreach (Match call in CallRegex.Matches(fn.Body))
                    {
                        string callee = call.Groups[1].Value;
                        if (!seen.Contains(callee) && byName.ContainsKey(callee))
                        {
                            queue.Enqueue(callee);
                        }
                    }
                }
                return bodies.ToString();
            }

            return (Collect("vertex"), Collect("fragment"));
        }

        private static bool HasName(string text, string name)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return Regex.IsMatch(text, $@"\b{Regex.Escape(name)}\b");
        }

        private static bool TryClassifyBinding(string addressSpace, string typeText, out BindingInfo info)
        {
            info = new BindingInfo();
            string space = addressSpace.Trim().ToLowerInvariant();
            if (space.Length > 0)
            {
                string[] parts = space.Split(',');
                string first = parts[0].Trim();
                if (first == "uniform")
                {
                    info.Kind = BindingKind.Uniform;
                    return true;
                }
                if (first == "storage")
                {
                    string access = parts.Length > 1 ? parts[1].Trim() : "read";
                    info.Kind = access == "read_write" ? BindingKind.StorageReadWrite : BindingKind.StorageRead;
                    return true;
                }
                return false;
            }

            ParsedType parsed = ParseTypeName(typeText);
            string baseType = parsed.Base;
            if (baseType == "sampler")
            {
                info.Kind = BindingKind.Sampler;
                info.SamplerType = "filtering";
                return true;
            }
            if (baseType == "sampler_comparison")
            {
                info.Kind = BindingKind.Sampler;
                info.SamplerType = "comparison";
                return true;
            }
            if (baseType == "texture_external")
            {
                info.Kind = BindingKind.Texture;
                info.SampleType = "float";
                info.ViewDimension = "2d";
                return true;
            }
            if (baseType.StartsWith("texture_storage_", StringComparison.Ordinal))
            {
                info.Kind = BindingKind.StorageTexture;
                string suffix = baseType.Substring("texture_storage_".Length);
                List<string> args = TemplateArgs(typeText);
                info.StorageFormat = args.Count > 0 && args[0].Length > 0 ? args[0] : "rgba8unorm";
                string accessWgsl = args.Count > 1 && args[1].Length > 0 ? args[1] : "write";
                info.StorageAccess = accessWgsl == "read" ? "read-only"
                    : accessWgsl == "read_write" ? "read-write" : "write-only";
                info.ViewDimension = ViewDimensionOf(suffix);
                return true;
            }
            if (baseType.StartsWith("texture_depth_", StringComparison.Ordinal))
            {
                info.Kind = BindingKind.Texture;
                string suffix = baseType.Substring("texture_depth_".Length);
                info.SampleType = "depth";
                info.ViewDimension = ViewDimensionOf(suffix);
                info.Multisampled = suffix.Contains("multisampled", StringComparison.Ordinal);
                return true;
            }
            if (baseType.StartsWith("texture_", StringComparison.Ordinal))
            {
                info.Kind = BindingKind.Texture;
                string suffix = baseType.Substring("texture_".Length);
                List<string> args = TemplateArgs(typeText);
                string scalar = args.Count > 0 ? args[0] : "f32";
                info.SampleType = scalar == "i32" ? "sint" : scalar == "u32" ? "uint" : "float";
                info.ViewDimension = ViewDimensionOf(suffix);
                info.Multisampled = suffix.Contains("multisampled", StringComparison.Ordinal);
                return true;
            }

            return false;
        }

        private static string ViewDimensionOf(string suffix)
        {
            if (suffix.EndsWith("2d_array", StringComparison.Ordinal)) return "2d-array";
            if (suffix.EndsWith("cube_array", StringComparison.Ordinal)) return "cube-array";
            if (suffix.EndsWith("cube", StringComparison.Ordinal)) return "cube";
            if (suffix.EndsWith("3d", StringComparison.Ordinal)) return "3d";
            if (suffix.EndsWith("1d", StringComparison.Ordinal)) return "1d";
            return "2d";
        }

        private static List<string> TemplateArgs(string typeText)
        {
            var args = new List<string>();
            int lt = typeText.IndexOf('<');
            int gt = typeText.LastIndexOf('>');
            if (lt < 0 || gt < lt) return args;
            string inner = typeText.Substring(lt + 1, gt - lt - 1);
            foreach (string part in SplitTopLevel(inner, ","))
            {
                string trimmed = part.Trim().ToLowerInvariant();
                if (trimmed.Length > 0) args.Add(trimmed);
            }
            return args;
        }

        // ---------- WGSL struct / uniform 布局反射 ----------

        private static int RoundUp(int value, int alignment)
        {
            if (alignment <= 1) return value;
            return ((value + alignment - 1) / alignment) * alignment;
        }

        private static List<string> SplitTopLevel(string text, string separators)
        {
            var parts = new List<string>();
            int angle = 0;
            int paren = 0;
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '<') angle++;
                else if (ch == '>') angle = Math.Max(0, angle - 1);
                else if (ch == '(') paren++;
                else if (ch == ')') paren = Math.Max(0, paren - 1);
                else if (angle == 0 && paren == 0 && separators.IndexOf(ch) >= 0)
                {
                    parts.Add(text.Substring(start, i - start));
                    start = i + 1;
                }
            }
            parts.Add(text.Substring(start));
            return parts;
        }

        private static Dictionary<string, string> ParseRawStructs(string code)
        {
            var structs = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match m in StructRegex.Matches(code))
            {
                structs[m.Groups[1].Value] = m.Groups[2].Value;
            }
            return structs;
        }

        private static ParsedType ParseTypeName(string typeText)
        {
            string text = typeText.Trim();
            int lt = text.IndexOf('<');
            if (lt < 0)
            {
                return new ParsedType { Name = text, Base = text.ToLowerInvariant(), Args = new List<string>() };
            }
            int gt = text.LastIndexOf('>');
            string name = text.Substring(0, lt).Trim();
            string inner = gt > lt ? text.Substring(lt + 1, gt - lt - 1) : string.Empty;
            var args = new List<string>();
            foreach (string part in SplitTopLevel(inner, ","))
            {
                string trimmed = part.Trim();
                if (trimmed.Length > 0) args.Add(trimmed);
            }
            return new ParsedType { Name = name, Base = name.ToLowerInvariant(), Args = args };
        }

        private static TypeLayout VectorLayout(int count)
        {
            if (count == 2) return new TypeLayout { Align = 8, Size = 8, Kind = "vec2" };
            if (count == 3) return new TypeLayout { Align = 16, Size = 12, Kind = "vec3" };
            return new TypeLayout { Align = 16, Size = 16, Kind = "vec4" };
        }

        private static TypeLayout LayoutStruct(
            string name,
            Dictionary<string, string> structs,
            Dictionary<string, TypeLayout> cache,
            HashSet<string> visiting)
        {
            if (cache.TryGetValue(name, out TypeLayout? cached)) return cached;
            if (!structs.TryGetValue(name, out string? body))
            {
                return new TypeLayout { Align = 16, Size = 0, Kind = "other" };
            }
            if (!visiting.Add(name))
            {
                return new TypeLayout { Align = 16, Size = 0, Kind = "other", Fields = new List<StructField>() };
            }

            var fields = new List<StructField>();
            int cursor = 0;
            int maxAlign = 1;

            foreach (string rawMember in SplitTopLevel(body, ",;"))
            {
                string rest = rawMember.Trim();
                if (rest.Length == 0) continue;

                int explicitAlign = 0;
                int explicitSize = 0;
                while (rest.StartsWith("@", StringComparison.Ordinal))
                {
                    int open = rest.IndexOf('(');
                    int close = open >= 0 ? rest.IndexOf(')', open) : -1;
                    if (open < 0 || close < 0) break;
                    string attrName = rest.Substring(1, open - 1).Trim().ToLowerInvariant();
                    string attrArg = rest.Substring(open + 1, close - open - 1).Trim();
                    int.TryParse(attrArg, out int attrValue);
                    if (attrName == "align") explicitAlign = attrValue;
                    else if (attrName == "size") explicitSize = attrValue;
                    rest = rest.Substring(close + 1).Trim();
                }

                int colon = rest.IndexOf(':');
                if (colon < 0) continue;
                string fieldName = rest.Substring(0, colon).Trim();
                string typeText = rest.Substring(colon + 1).Trim();
                if (fieldName.Length == 0 || typeText.Length == 0) continue;

                TypeLayout memberLayout = LayoutOfType(typeText, structs, cache, visiting);
                int memberAlign = explicitAlign > 0 ? explicitAlign : Math.Max(1, memberLayout.Align);
                int offset = RoundUp(cursor, memberAlign);
                int occupy = explicitSize > 0 ? explicitSize : memberLayout.Size;
                fields.Add(new StructField
                {
                    Name = fieldName,
                    Offset = offset,
                    Size = memberLayout.Size,
                    Kind = memberLayout.Kind,
                });
                cursor = offset + occupy;
                if (memberAlign > maxAlign) maxAlign = memberAlign;
            }

            visiting.Remove(name);
            int align = Math.Max(16, RoundUp(maxAlign, 16));
            int size = RoundUp(cursor, align);
            var layout = new TypeLayout { Align = align, Size = size, Kind = "other", Fields = fields };
            cache[name] = layout;
            return layout;
        }

        private static TypeLayout LayoutOfType(
            string typeText,
            Dictionary<string, string> structs,
            Dictionary<string, TypeLayout> cache,
            HashSet<string> visiting)
        {
            ParsedType parsed = ParseTypeName(typeText);
            string baseType = parsed.Base;

            if (baseType == "f32") return new TypeLayout { Align = 4, Size = 4, Kind = "f32" };
            if (baseType == "i32") return new TypeLayout { Align = 4, Size = 4, Kind = "i32" };
            if (baseType == "u32") return new TypeLayout { Align = 4, Size = 4, Kind = "u32" };
            if (baseType == "vec2") return VectorLayout(2);
            if (baseType == "vec3") return VectorLayout(3);
            if (baseType == "vec4") return VectorLayout(4);

            Match matrix = MatrixRegex.Match(baseType);
            if (matrix.Success)
            {
                int columns = ParseInt(matrix.Groups[1].Value);
                int rows = ParseInt(matrix.Groups[2].Value);
                TypeLayout column = VectorLayout(rows);
                int columnStride = RoundUp(column.Size, column.Align);
                string kind = columns == 2 && rows == 2 ? "mat2"
                    : columns == 3 && rows == 3 ? "mat3"
                    : columns == 4 && rows == 4 ? "mat4" : "other";
                return new TypeLayout { Align = column.Align, Size = columnStride * columns, Kind = kind };
            }

            if (baseType == "array")
            {
                if (parsed.Args.Count == 0) return new TypeLayout { Align = 16, Size = 0, Kind = "other" };
                TypeLayout element = LayoutOfType(parsed.Args[0], structs, cache, visiting);
                int align = RoundUp(Math.Max(1, element.Align), 16);
                int stride = RoundUp(element.Size, align);
                int count = parsed.Args.Count > 1 && int.TryParse(parsed.Args[1], out int parsedCount) ? parsedCount : 0;
                return new TypeLayout { Align = align, Size = stride * count, Kind = "other" };
            }

            if (structs.ContainsKey(parsed.Name))
            {
                return LayoutStruct(parsed.Name, structs, cache, visiting);
            }

            return new TypeLayout { Align = 16, Size = 0, Kind = "other" };
        }

        private static UniformInfo? BuildUniformInfo(
            int group,
            int binding,
            string name,
            string typeText,
            Dictionary<string, string> structs,
            Dictionary<string, TypeLayout> cache)
        {
            TypeLayout layout = LayoutOfType(typeText, structs, cache, new HashSet<string>(StringComparer.Ordinal));
            if (layout.Size <= 0) return null;
            StructField[] fields;
            if (layout.Fields is not null && layout.Fields.Count > 0)
            {
                fields = layout.Fields.ToArray();
            }
            else
            {
                fields = new[]
                {
                    new StructField { Name = name, Offset = 0, Size = layout.Size, Kind = layout.Kind },
                };
            }
            return new UniformInfo
            {
                Group = group,
                Binding = binding,
                Name = name,
                TypeName = typeText,
                Size = layout.Size,
                Fields = fields,
            };
        }
    }
}
