// WGSL 着色器反射（照 Bevy / wgpu 的反射取布局思路）：
// 浏览器 WebGPU 没有 Rust wgpu 的 naga 反射 API，因此在 JS 侧解析 WGSL 的 @group/@binding 声明，
// 推导出 buffer / texture / sampler 绑定种类、采样类型与所在阶段，供 render_webgpu.ts 自动创建
// GPUBindGroupLayout 与 GPUBindGroup（不再到处手写 layout entries 数组）。
const STAGE_VERTEX = 1;
const STAGE_FRAGMENT = 2;
/** 去注释（保留换行，避免影响行号）：块注释与行注释不参与反射匹配。 */
function stripComments(source) {
    return source
        .replace(/\/\*[\s\S]*?\*\//g, (m) => m.replace(/[^\n]/g, ' '))
        .replace(/\/\/[^\n]*/g, '');
}
function findMatchingBrace(code, open) {
    let depth = 0;
    for (let i = open; i < code.length; i++) {
        const ch = code[i];
        if (ch === '{') {
            depth++;
        }
        else if (ch === '}') {
            depth--;
            if (depth === 0)
                return i;
        }
    }
    return -1;
}
/** 抽出模块内的所有函数与 body，并识别 vs/fs 入口（@vertex / @fragment）。 */
function extractFunctions(code) {
    const result = [];
    const re = /\bfn\s+([A-Za-z_]\w*)\s*\(/g;
    let m;
    while ((m = re.exec(code)) !== null) {
        const open = code.indexOf('{', m.index);
        if (open < 0)
            continue;
        const close = findMatchingBrace(code, open);
        if (close < 0)
            continue;
        const prevSemi = code.lastIndexOf(';', m.index);
        const prevClose = code.lastIndexOf('}', m.index);
        const attrs = code.slice(Math.max(prevSemi, prevClose) + 1, m.index);
        const stage = /@vertex\b/.test(attrs) ? 'vertex' : /@fragment\b/.test(attrs) ? 'fragment' : null;
        result.push({ name: m[1], stage, body: code.slice(open + 1, close) });
        re.lastIndex = close + 1;
    }
    return result;
}
/** 从入口函数出发递归收集它调用的辅助函数 body，得到的文本用于判断绑定被哪个阶段使用。 */
function collectStageBodies(fns) {
    const byName = new Map();
    for (const fn of fns)
        byName.set(fn.name, fn);
    const collect = (stage) => {
        const seen = new Set();
        const bodies = [];
        const queue = [];
        for (const fn of fns) {
            if (fn.stage === stage)
                queue.push(fn.name);
        }
        const callRe = /\b([A-Za-z_]\w*)\s*\(/g;
        while (queue.length > 0) {
            const name = queue.pop();
            if (seen.has(name))
                continue;
            seen.add(name);
            const fn = byName.get(name);
            if (!fn)
                continue;
            bodies.push(fn.body);
            callRe.lastIndex = 0;
            let cm;
            while ((cm = callRe.exec(fn.body)) !== null) {
                const callee = cm[1];
                if (!seen.has(callee) && byName.has(callee))
                    queue.push(callee);
            }
        }
        return bodies.join('\n');
    };
    return { vertex: collect('vertex'), fragment: collect('fragment') };
}
function hasName(text, name) {
    if (!text)
        return false;
    return new RegExp(`\\b${name}\\b`).test(text);
}
function baseType(typeText) {
    const lt = typeText.indexOf('<');
    return (lt >= 0 ? typeText.slice(0, lt) : typeText).trim().toLowerCase();
}
function templateArgs(typeText) {
    const lt = typeText.indexOf('<');
    const gt = typeText.lastIndexOf('>');
    if (lt < 0 || gt < lt)
        return [];
    return typeText.slice(lt + 1, gt).split(',').map((s) => s.trim().toLowerCase());
}
function viewDimensionOf(suffix) {
    if (suffix.endsWith('2d_array'))
        return '2d-array';
    if (suffix.endsWith('cube_array'))
        return 'cube-array';
    if (suffix.endsWith('cube'))
        return 'cube';
    if (suffix.endsWith('3d'))
        return '3d';
    if (suffix.endsWith('1d'))
        return '1d';
    return '2d';
}
function classifyBinding(addressSpace, typeText) {
    const space = addressSpace.trim().toLowerCase();
    if (space) {
        const parts = space.split(',').map((s) => s.trim());
        if (parts[0] === 'uniform')
            return { kind: 'uniform' };
        if (parts[0] === 'storage') {
            const access = parts[1] ?? 'read';
            return { kind: access === 'read_write' ? 'storage-read-write' : 'storage-read' };
        }
        // private / workgroup / function 等地址空间不是绑定资源。
        return null;
    }
    const base = baseType(typeText);
    if (base === 'sampler')
        return { kind: 'sampler', samplerType: 'filtering' };
    if (base === 'sampler_comparison')
        return { kind: 'sampler', samplerType: 'comparison' };
    if (base === 'texture_external')
        return { kind: 'texture', sampleType: 'float', viewDimension: '2d' };
    if (base.startsWith('texture_storage_')) {
        const suffix = base.slice('texture_storage_'.length);
        const args = templateArgs(typeText);
        const format = (args[0] ?? 'rgba8unorm');
        const accessWgsl = args[1] ?? 'write';
        const storageAccess = accessWgsl === 'read' ? 'read-only' : accessWgsl === 'read_write' ? 'read-write' : 'write-only';
        return {
            kind: 'storage-texture',
            viewDimension: viewDimensionOf(suffix),
            storageFormat: format,
            storageAccess,
        };
    }
    if (base.startsWith('texture_depth_')) {
        const suffix = base.slice('texture_depth_'.length);
        return {
            kind: 'texture',
            sampleType: 'depth',
            viewDimension: viewDimensionOf(suffix),
            multisampled: suffix.includes('multisampled'),
        };
    }
    if (base.startsWith('texture_')) {
        const suffix = base.slice('texture_'.length);
        const args = templateArgs(typeText);
        const sampleType = args[0] === 'i32' ? 'sint' : args[0] === 'u32' ? 'uint' : 'float';
        return {
            kind: 'texture',
            sampleType,
            viewDimension: viewDimensionOf(suffix),
            multisampled: suffix.includes('multisampled'),
        };
    }
    return null;
}
function roundUp(value, alignment) {
    if (alignment <= 1)
        return value;
    return Math.ceil(value / alignment) * alignment;
}
/** 按顶层分隔符切分（忽略 <...> 与 (...) 内部的分隔符）。 */
function splitTopLevel(text, separators) {
    const parts = [];
    let angle = 0;
    let paren = 0;
    let start = 0;
    for (let i = 0; i < text.length; i++) {
        const ch = text[i];
        if (ch === '<')
            angle++;
        else if (ch === '>')
            angle = Math.max(0, angle - 1);
        else if (ch === '(')
            paren++;
        else if (ch === ')')
            paren = Math.max(0, paren - 1);
        else if (angle === 0 && paren === 0 && separators.includes(ch)) {
            parts.push(text.slice(start, i));
            start = i + 1;
        }
    }
    parts.push(text.slice(start));
    return parts;
}
function parseRawStructs(code) {
    const structs = new Map();
    const re = /\bstruct\s+([A-Za-z_]\w*)\s*\{([^}]*)\}/g;
    let m;
    while ((m = re.exec(code)) !== null) {
        structs.set(m[1], { name: m[1], body: m[2] });
    }
    return structs;
}
function parseTypeName(typeText) {
    const text = typeText.trim();
    const lt = text.indexOf('<');
    if (lt < 0) {
        return { name: text, base: text.toLowerCase(), args: [] };
    }
    const gt = text.lastIndexOf('>');
    const name = text.slice(0, lt).trim();
    const inner = gt > lt ? text.slice(lt + 1, gt) : '';
    const args = splitTopLevel(inner, ',').map((s) => s.trim()).filter((s) => s.length > 0);
    return { name, base: name.toLowerCase(), args };
}
function vectorLayout(count) {
    if (count === 2)
        return { align: 8, size: 8, kind: 'vec2' };
    if (count === 3)
        return { align: 16, size: 12, kind: 'vec3' };
    return { align: 16, size: 16, kind: 'vec4' };
}
function layoutStruct(name, structs, cache, visiting) {
    const cached = cache.get(name);
    if (cached)
        return cached;
    const raw = structs.get(name);
    if (!raw)
        return { align: 16, size: 0, kind: 'other' };
    if (visiting.has(name))
        return { align: 16, size: 0, kind: 'other', fields: [] };
    visiting.add(name);
    const fields = [];
    let cursor = 0;
    let maxAlign = 1;
    for (const memberText of splitTopLevel(raw.body, ',;')) {
        let rest = memberText.trim();
        if (rest.length === 0)
            continue;
        let explicitAlign = 0;
        let explicitSize = 0;
        while (rest.startsWith('@')) {
            const open = rest.indexOf('(');
            const close = open >= 0 ? rest.indexOf(')', open) : -1;
            if (open < 0 || close < 0)
                break;
            const attrName = rest.slice(1, open).trim().toLowerCase();
            const attrArg = rest.slice(open + 1, close).trim();
            if (attrName === 'align')
                explicitAlign = parseInt(attrArg, 10) || 0;
            else if (attrName === 'size')
                explicitSize = parseInt(attrArg, 10) || 0;
            rest = rest.slice(close + 1).trim();
        }
        const colon = rest.indexOf(':');
        if (colon < 0)
            continue;
        const fieldName = rest.slice(0, colon).trim();
        const typeText = rest.slice(colon + 1).trim();
        if (!fieldName || !typeText)
            continue;
        const memberLayout = layoutOfType(typeText, structs, cache, visiting);
        const memberAlign = explicitAlign > 0 ? explicitAlign : Math.max(1, memberLayout.align);
        const offset = roundUp(cursor, memberAlign);
        const occupy = explicitSize > 0 ? explicitSize : memberLayout.size;
        fields.push({
            name: fieldName,
            offset,
            size: memberLayout.size,
            kind: memberLayout.kind,
        });
        cursor = offset + occupy;
        if (memberAlign > maxAlign)
            maxAlign = memberAlign;
    }
    visiting.delete(name);
    const align = Math.max(16, roundUp(maxAlign, 16));
    const size = roundUp(cursor, align);
    const layout = { align, size, kind: 'other', fields };
    cache.set(name, layout);
    return layout;
}
function layoutOfType(typeText, structs, cache, visiting) {
    const parsed = parseTypeName(typeText);
    const base = parsed.base;
    if (base === 'f32')
        return { align: 4, size: 4, kind: 'f32' };
    if (base === 'i32')
        return { align: 4, size: 4, kind: 'i32' };
    if (base === 'u32')
        return { align: 4, size: 4, kind: 'u32' };
    if (base === 'vec2')
        return vectorLayout(2);
    if (base === 'vec3')
        return vectorLayout(3);
    if (base === 'vec4')
        return vectorLayout(4);
    const matrix = /^mat([234])x([234])$/.exec(base);
    if (matrix) {
        const columns = parseInt(matrix[1], 10);
        const rows = parseInt(matrix[2], 10);
        const column = vectorLayout(rows);
        const columnStride = roundUp(column.size, column.align);
        const kind = columns === 2 && rows === 2 ? 'mat2'
            : columns === 3 && rows === 3 ? 'mat3'
                : columns === 4 && rows === 4 ? 'mat4' : 'other';
        return { align: column.align, size: columnStride * columns, kind };
    }
    if (base === 'array') {
        if (parsed.args.length === 0)
            return { align: 16, size: 0, kind: 'other' };
        const element = layoutOfType(parsed.args[0], structs, cache, visiting);
        const align = roundUp(Math.max(1, element.align), 16);
        const stride = roundUp(element.size, align);
        const count = parsed.args.length > 1 ? parseInt(parsed.args[1], 10) || 0 : 0;
        return { align, size: stride * count, kind: 'other' };
    }
    if (structs.has(parsed.name)) {
        return layoutStruct(parsed.name, structs, cache, visiting);
    }
    return { align: 16, size: 0, kind: 'other' };
}
function buildReflectedUniform(group, binding, name, typeText, structs, cache) {
    const layout = layoutOfType(typeText, structs, cache, new Set());
    if (layout.size <= 0)
        return null;
    const fields = layout.fields && layout.fields.length > 0
        ? layout.fields
        : [{ name, offset: 0, size: layout.size, kind: layout.kind }];
    return {
        group,
        binding,
        name,
        typeName: typeText.trim(),
        size: layout.size,
        fields,
    };
}
/** 反射一段 WGSL：扫描 @group/@binding 变量声明，得到按组划分、含类型与阶段可见性的绑定表。 */
export function reflectWgsl(source) {
    const code = stripComments(source);
    const stages = collectStageBodies(extractFunctions(code));
    const groups = new Map();
    const uniforms = [];
    const structs = parseRawStructs(code);
    const structLayoutCache = new Map();
    const bindingRe = /(@group\s*\(\s*(\d+)\s*\)\s*@binding\s*\(\s*(\d+)\s*\)|@binding\s*\(\s*(\d+)\s*\)\s*@group\s*\(\s*(\d+)\s*\))\s*var\s*(?:<([^>]*)>)?\s*([A-Za-z_]\w*)\s*:\s*([^;]+);/g;
    let m;
    while ((m = bindingRe.exec(code)) !== null) {
        const group = parseInt(m[2] ?? m[5], 10);
        const binding = parseInt(m[3] ?? m[4], 10);
        const addressSpace = m[6] ?? '';
        const name = m[7];
        const typeText = m[8];
        const info = classifyBinding(addressSpace, typeText);
        if (!info)
            continue;
        let visibility = 0;
        if (hasName(stages.vertex, name))
            visibility |= STAGE_VERTEX;
        if (hasName(stages.fragment, name))
            visibility |= STAGE_FRAGMENT;
        // 声明了但当前入口点没直接/间接引用（或解析不到入口函数）时保守地标两阶段，布局仍合法。
        if (visibility === 0)
            visibility = STAGE_VERTEX | STAGE_FRAGMENT;
        const reflected = { group, binding, name, visibility, ...info };
        let list = groups.get(group);
        if (!list) {
            list = [];
            groups.set(group, list);
        }
        const index = list.findIndex((b) => b.binding === binding);
        if (index >= 0)
            list[index] = reflected;
        else
            list.push(reflected);
        if (info.kind === 'uniform') {
            const uniform = buildReflectedUniform(group, binding, name, typeText, structs, structLayoutCache);
            if (uniform) {
                const existing = uniforms.findIndex((u) => u.group === group && u.binding === binding);
                if (existing >= 0)
                    uniforms[existing] = uniform;
                else
                    uniforms.push(uniform);
            }
        }
    }
    for (const list of groups.values())
        list.sort((a, b) => a.binding - b.binding);
    uniforms.sort((a, b) => a.group - b.group || a.binding - b.binding);
    return { groups, uniforms };
}
/** 合并顶点/片元（或多个）着色器反射；同一 binding 的阶段可见性取并集。 */
export function mergeReflectedGroups(reflections) {
    const merged = new Map();
    for (const reflection of reflections) {
        if (!reflection)
            continue;
        for (const [group, bindings] of reflection.groups) {
            let byBinding = merged.get(group);
            if (!byBinding) {
                byBinding = new Map();
                merged.set(group, byBinding);
            }
            for (const b of bindings) {
                const existing = byBinding.get(b.binding);
                if (existing)
                    existing.visibility |= b.visibility;
                else
                    byBinding.set(b.binding, { ...b });
            }
        }
    }
    const result = new Map();
    for (const [group, byBinding] of merged) {
        result.set(group, Array.from(byBinding.values()).sort((a, b) => a.binding - b.binding));
    }
    return result;
}
/** 把一条反射结果转成 GPUBindGroupLayoutEntry（这是自动生成布局的唯一入口）。 */
export function toBindGroupLayoutEntry(b) {
    const entry = { binding: b.binding, visibility: b.visibility };
    switch (b.kind) {
        case 'uniform':
            entry.buffer = { type: 'uniform' };
            break;
        case 'storage-read':
            entry.buffer = { type: 'read-only-storage' };
            break;
        case 'storage-read-write':
            entry.buffer = { type: 'storage' };
            break;
        case 'texture':
            entry.texture = {
                sampleType: b.sampleType ?? 'float',
                viewDimension: b.viewDimension ?? '2d',
            };
            if (b.multisampled)
                entry.texture.multisampled = true;
            break;
        case 'sampler':
            entry.sampler = { type: b.samplerType ?? 'filtering' };
            break;
        case 'storage-texture':
            entry.storageTexture = {
                access: b.storageAccess ?? 'write-only',
                format: b.storageFormat ?? 'rgba8unorm',
                viewDimension: b.viewDimension ?? '2d',
            };
            break;
    }
    return entry;
}
