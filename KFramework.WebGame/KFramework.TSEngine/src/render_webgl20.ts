// 【依赖 C#】由 KFramework.MonoGame.JSBind_WEBGL20 经 [JSImport(module: "render_webgl20")] 调用；编译产物 render_webgl20.js 由各示例 SyncJsEngine 复制到 wwwroot/jsengine。
// WebGL 2.0 绑定层。C# 侧通过 [JSImport("函数名", "gl")] 调用这里的导出函数。
//
// 重要：.NET 传入的 Span<T> 在 JS 侧是 MemoryView_Span（不是 TypedArray），
// 必须经 copyIntoCache（复用缓冲）转换后才能交给 WebGL。
// 另外 C# 侧的 [JSImport] 函数名必须与这里的导出名完全一致，且不能带点号。

import { getCanvas } from './html_canvas.js';
import { ByteCache } from './custom_data_byte_cache.js';
import {
    webglShaderHandles, webglProgramHandles, webglLocationHandles, webglBufferHandles,
    webglVaoHandles, webglFramebufferHandles, webglRenderbufferHandles, webglTextureHandles,
} from './js_handle.js';

// ============ 模块级字段（本模块持有的全部可变状态，集中放在文件开头便于一眼看全）============

let canvas: HTMLCanvasElement | null = null;
let gl: WebGL2RenderingContext | null = null;

// 画布元素本身由 html_canvas 统一管理：页面里有就用它，没有则自动创建一块全屏默认画布。
// 照 MonoGame（Platform/GraphicsDeviceManager.SDL.cs:52-56）：MSAA 必须在**创建上下文之前**设好属性，
// 建完就改不了。浏览器同理 —— antialias 是 getContext 的参数，所以入口是 Game / GraphicsDevice 的构造参数。
const contextAttributes: WebGLContextAttributes = {
    alpha: false,
    antialias: false,
    depth: true,
    // 模板缓冲必须在建上下文时申请，之后改不了（与 antialias 同理）。
    // 默认帧缓冲没有模板缓冲时，STENCIL_TEST 开了也无处可写，StencilState 形同虚设。
    stencil: true,
    premultipliedAlpha: false,
    preserveDrawingBuffer: false,
    powerPreference: 'high-performance',
};

// 复用的字节缓冲：统一用 ByteCache（见 custom_data_byte_cache.ts）。
// MemoryView 不暴露 .buffer，只能 copyTo 出副本 —— 拷贝免不掉，但【分配】可以免。
// 刻意【按用途分开】而不是共用一个实例：三者大小差异极大（矩阵固定 64B / 顶点每帧几十 KB /
// 纹理可达数 MB），共用会让一次大纹理上传把顶点那块撑到 MB 级并一直占着，反之亦然；
// 分开才能各自稳定在自己该有的量级。
// 容量上限默认 65535（ushort 最大值），小用途够用；但顶点 / 纹理远超它，必须显式放宽：
//   顶点 —— 单批上限 = MaxBatchSize(4096) × 4 顶点 × 20 字节 ≈ 320KB，放宽到 1MB；
//   纹理 —— 1024² RGBA 就是 4MB，放宽到 32MB（覆盖到 2048²）。
const _cacheMatrix = new ByteCache(64);                       // uniformMatrix4fv：16 个 float，用默认上限
const _cacheVertex = new ByteCache(64 * 1024, 1024 * 1024);   // bufferData / bufferSubData
const _cacheTexture = new ByteCache(2048, 32 * 1024 * 1024);  // texImage2D / texSubImage2D / compressedTexImage2D

let _cacheMatrixF32: Float32Array | null = null;   // 矩阵还原用的 Float32Array 视图（建在 _cacheMatrix 的缓冲上）

// 整数句柄映射统一放在 js_handle.ts（按对象类别各一张字典），本文件只负责调用。

// ============ 模块级字段结束 ============

function gpu(): WebGL2RenderingContext {
    if (!gl) throw new Error('[gl] WebGL2 上下文尚未初始化');
    return gl;
}

/** 设置是否启用 MSAA（必须在 initContext 之前调用，上下文建好后改无效）。 */
export function setAntialias(enabled: boolean): void {
    contextAttributes.antialias = !!enabled;
}

/**
 * 设置画布上下文属性（alpha / premultipliedAlpha / preserveDrawingBuffer / depth / stencil /
 * powerPreference / desynchronized）。必须在 initContext 之前调用 —— getContext 之后这些属性不可改。
 * 对应 C# WebGLContextSetting，由 WebGl20Backend.InitializeAsync 下发；默认参数即引擎历史写死值。
 */
export function setCanvasContext(
    alpha: boolean, premultipliedAlpha: boolean, preserveDrawingBuffer: boolean,
    depth: boolean, stencil: boolean, powerPreference: string, desynchronized: boolean,
): void {
    contextAttributes.alpha = !!alpha;
    contextAttributes.premultipliedAlpha = !!premultipliedAlpha;
    contextAttributes.preserveDrawingBuffer = !!preserveDrawingBuffer;
    contextAttributes.depth = !!depth;
    contextAttributes.stencil = !!stencil;
    // WebGLContextAttributes.powerPreference 类型为 WebGLPowerPreference 联合类型；空串回落到默认。
    contextAttributes.powerPreference = (powerPreference || 'default') as WebGLPowerPreference;
    contextAttributes.desynchronized = !!desynchronized;
}

/** 当前是否启用 MSAA。 */
export function getAntialias(): boolean {
    return !!contextAttributes.antialias;
}

export function initContext(): boolean {
    const element = getCanvas();
    if (!element) {
        console.error('[gl] 无法创建或找到画布元素');
        return false;
    }

    canvas = element;
    gl = canvas.getContext('webgl2', contextAttributes);

    if (!gl) {
        console.error('[gl] 当前浏览器不支持 WebGL 2.0');
        return false;
    }

    // 上下文丢失 / 恢复日志：丢失时 preventDefault 以便浏览器能派发 restored 事件（本框架不自动重建资源，
    // 丢失后由用户刷新页面恢复）。
    const c = canvas; // 闭包捕获非 null 引用，避开 TS 对“可能为 null”的窄化报错
    c.addEventListener('webglcontextlost', (e: Event) => {
        e.preventDefault();
        console.error('[gl] WebGL 上下文已丢失，渲染将暂停（刷新页面可恢复）。');
    });
    c.addEventListener('webglcontextrestored', () => {
        console.log('[gl] WebGL 上下文已恢复。');
    });

    gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, false);
    return true;
}

export function getCanvasElement(): HTMLCanvasElement | null {
    return canvas;
}

export function isContextLost(): boolean {
    return !gl || gl.isContextLost();
}

export function getParameterInt(pname: number): number {
    return (gpu().getParameter(pname) as number) | 0;
}

export function getParameterString(pname: number): string {
    return String(gpu().getParameter(pname));
}

export function getError(): number {
    return gpu().getError() | 0;
}

/** 读取一个像素（x/y 为 WebGL 坐标，原点在左下角），用于自检"到底画出来没有"。 */
export function readPixel(x: number, y: number, out: MemoryView_Span | Uint8Array): void {
    const pixels = new Uint8Array(4);
    gpu().readPixels(x, y, 1, 1, gpu().RGBA, gpu().UNSIGNED_BYTE, pixels);

    if (out instanceof Uint8Array) {
        out.set(pixels);
        return;
    }
    out.set(pixels, 0);
}

/** 读取矩形区域像素（x/y 为 WebGL 坐标，原点在左下角），写入 out（Uint8Array，长度需 w*h*4）。 */
export function readPixels(x: number, y: number, w: number, h: number, out: MemoryView_Span | Uint8Array): void {
    const dst = new Uint8Array(w * h * 4);
    gpu().readPixels(x, y, w, h, gpu().RGBA, gpu().UNSIGNED_BYTE, dst);
    out.set(dst);
}

// ---------- 字节视图转换 ----------

// 转换逻辑统一在 ByteCache（custom_data_byte_cache.ts）里，本节只按用途分流到对应的实例。

/** 顶点 / 索引缓冲用。 */
function toVertexBytes(view: MemoryView_Span | Uint8Array | null): Uint8Array | null {
    return _cacheVertex.copyFrom(view);
}

/** 纹理上传用。 */
function toTextureBytes(view: MemoryView_Span | Uint8Array | null): Uint8Array | null {
    return _cacheTexture.copyFrom(view);
}

// ---------- 着色器 ----------

// 以下函数与 C# 的接口全部用 int 句柄（0 = null），原生对象从各类 HandleTable 取。

export function createShader(type: number): number {
    const shader = gpu().createShader(type);
    return shader ? webglShaderHandles.create(shader) : 0;
}
export function shaderSource(shader: number, source: string): void {
    const s = webglShaderHandles.get(shader);
    if (s) gpu().shaderSource(s, source);
}
export function compileShader(shader: number): void {
    const s = webglShaderHandles.get(shader);
    if (s) gpu().compileShader(s);
}
export function getShaderParameter(shader: number, pname: number): number {
    const s = webglShaderHandles.get(shader);
    return s && gpu().getShaderParameter(s, pname) ? 1 : 0;
}
export function getShaderInfoLog(shader: number): string {
    const s = webglShaderHandles.get(shader);
    return s ? (gpu().getShaderInfoLog(s) ?? '') : '';
}
export function deleteShader(shader: number): void {
    const s = webglShaderHandles.get(shader);
    if (s) gpu().deleteShader(s);
    webglShaderHandles.delete(shader);
}

export function createProgram(): number {
    const program = gpu().createProgram();
    return program ? webglProgramHandles.create(program) : 0;
}
export function attachShader(program: number, shader: number): void {
    const p = webglProgramHandles.get(program);
    const s = webglShaderHandles.get(shader);
    if (p && s) gpu().attachShader(p, s);
}
export function linkProgram(program: number): void {
    const p = webglProgramHandles.get(program);
    if (p) gpu().linkProgram(p);
}
export function getProgramParameter(program: number, pname: number): number {
    const p = webglProgramHandles.get(program);
    return p && gpu().getProgramParameter(p, pname) ? 1 : 0;
}
export function getProgramInfoLog(program: number): string {
    const p = webglProgramHandles.get(program);
    return p ? (gpu().getProgramInfoLog(p) ?? '') : '';
}
export function useProgram(program: number): void {
    gpu().useProgram(webglProgramHandles.get(program));
}
export function deleteProgram(program: number): void {
    const p = webglProgramHandles.get(program);
    if (p) gpu().deleteProgram(p);
    webglProgramHandles.delete(program);
}

export function getUniformLocation(program: number, name: string): number {
    const p = webglProgramHandles.get(program);
    if (!p) return 0;
    const location = gpu().getUniformLocation(p, name);
    // uniform 不存在时 WebGL 返回 null —— 用 0 表示，不登记进字典。
    return location ? webglLocationHandles.create(location) : 0;
}
export function getAttribLocation(program: number, name: string): number {
    const p = webglProgramHandles.get(program);
    return p ? gpu().getAttribLocation(p, name) : -1;
}

// ---------- Uniform Buffer（UBO） ----------

// SRP Batcher 式"常量缓冲常驻 + 逐物体只改绑定"靠这三件事：
//   1) 着色器里声明 layout(std140) uniform 块（GLSL ES 3.00 没有 layout(binding=)，绑定点只能显式指定）；
//   2) uniformBlockBinding 把块绑到一个绑定点（一次即可）；
//   3) bindBufferRange 把缓冲的一段绑到该绑定点 —— 逐物体只是换个偏移，不上传任何字节。

/** 取 uniform block 的索引；块名不存在时返回 0xFFFFFFFF（C# 侧读到的就是 -1）。 */
export function getUniformBlockIndex(program: number, blockName: string): number {
    const p = webglProgramHandles.get(program);
    return p ? gpu().getUniformBlockIndex(p, blockName) : 0xFFFFFFFF;
}

/** 把一个 uniform block 绑定到指定绑定点（同一程序只需调用一次）。 */
export function uniformBlockBinding(program: number, blockIndex: number, bindingPoint: number): void {
    const p = webglProgramHandles.get(program);
    if (p) gpu().uniformBlockBinding(p, blockIndex, bindingPoint);
}

export function uniform1i(location: number, v: number): void {
    const loc = webglLocationHandles.get(location);
    if (loc) gpu().uniform1i(loc, v);
}
export function uniform1f(location: number, v: number): void {
    const loc = webglLocationHandles.get(location);
    if (loc) gpu().uniform1f(loc, v);
}
export function uniform4f(location: number, x: number, y: number, z: number, w: number): void {
    const loc = webglLocationHandles.get(location);
    if (loc) gpu().uniform4f(loc, x, y, z, w);
}
// 矩阵固定为 16 个 float（64 字节）：直接把 MemoryView 拷进复用的缓冲再还原成 Float32Array，
// 省掉一次中间分配 + 一次 set 拷贝（缓冲见文件开头）。

export function uniformMatrix4fv(location: number, transpose: number, value: MemoryView_Span | Float32Array): void {
    // C# 侧以 16 个 float 的小端字节流传入，这里还原成 Float32Array。
    let matrix: Float32Array;
    if (value instanceof Float32Array) {
        matrix = value;
    } else {
        const n = value.byteLength;
        const buf = _cacheMatrix.copyFrom(value);
        if (buf === null) return;
        if (n === 64) {
            // 唯一实际会用到的尺寸：复用 Float32Array 视图，不必每次 new。
            // 【必须连 byteOffset 一起比对】C# 侧传进来的是托管数组（WebGL_ShaderProgram_2D_Default._matrixBuffer = new byte[64]），
            // 只在本次 JSImport 调用期间被固定，GC 一搬动它，下次的指针就变了；
            // 只比 .buffer 会让视图一直盯着【第一次的地址】，之后每次上传读的都是那块已经被释放/挪走的内存
            // —— 表现是投影矩阵逐渐变成垃圾（≈全 0），顶点全退化，整屏只剩清屏色（Release 下尤其明显，
            // 因为 GC 行为与 Debug 不同，且各 app 的分配节奏不同）。
            if (_cacheMatrixF32 === null
                || _cacheMatrixF32.buffer !== buf.buffer
                || _cacheMatrixF32.byteOffset !== buf.byteOffset)
                _cacheMatrixF32 = new Float32Array(buf.buffer, buf.byteOffset, 16);
            matrix = _cacheMatrixF32;
        } else {
            // 非常规尺寸（不会出现）：老老实实拷一份对齐的
            const aligned = new Uint8Array(buf.subarray(0, n));
            matrix = new Float32Array(aligned.buffer);
        }
    }

    const loc = webglLocationHandles.get(location);
    if (loc) gpu().uniformMatrix4fv(loc, transpose !== 0, matrix);
}

// ---------- 缓冲 ----------

export function createBuffer(): number {
    const buffer = gpu().createBuffer();
    return buffer ? webglBufferHandles.create(buffer) : 0;
}
export function bindBuffer(target: number, buffer: number): void { gpu().bindBuffer(target, webglBufferHandles.get(buffer)); }

/**
 * 把缓冲的一段范围绑到某个 UBO 绑定点。
 * ⚠️ offset 必须是 UNIFORM_BUFFER_OFFSET_ALIGNMENT 的整数倍（常见 256），
 * 所以"逐物体记录"的实际占位要按该值向上取整，不能直接用结构体大小。
 */
export function bindBufferRange(target: number, index: number, buffer: number, offset: number, size: number): void {
    const b = webglBufferHandles.get(buffer);
    if (b) gpu().bindBufferRange(target, index, b, offset, size);
}
export function bufferDataSize(target: number, size: number, usage: number): void 
{ 
    gpu().bufferData(target, size, usage); 
}

export function bufferData(target: number, data: MemoryView_Span | Uint8Array, usage: number): void {
    gpu().bufferData(target, toVertexBytes(data), usage);
}
export function bufferSubData(target: number, offset: number, data: MemoryView_Span | Uint8Array): void {
    gpu().bufferSubData(target, offset, toVertexBytes(data) ?? new Uint8Array(0));
}
export function deleteBuffer(buffer: number): void {
    const b = webglBufferHandles.get(buffer);
    if (b) gpu().deleteBuffer(b);
    webglBufferHandles.delete(buffer);
}

export function createVertexArray(): number {
    const vao = gpu().createVertexArray();
    return vao ? webglVaoHandles.create(vao) : 0;
}
export function deleteVertexArray(vao: number): void {
    const v = webglVaoHandles.get(vao);
    if (v) gpu().deleteVertexArray(v);
    webglVaoHandles.delete(vao);
}
export function bindVertexArray(vao: number): void { gpu().bindVertexArray(webglVaoHandles.get(vao)); }
export function enableVertexAttribArray(index: number): void { gpu().enableVertexAttribArray(index); }
export function vertexAttribPointer(
    index: number, 
    size: number, 
    type: number,
    normalized: number | boolean, 
    stride: number, 
    offset: number): void 
{
    gpu().vertexAttribPointer(index, size, type, !!normalized, stride, offset);
}

// 顶点属性的推进步长：0 = 每个顶点推进一条记录（普通属性），1 = 每个实例推进一条（GPU 实例化）。
// divisor 属于 VAO 状态，必须在绑定 VAO 之后设置。
export function vertexAttribDivisor(index: number, divisor: number): void 
{
    gpu().vertexAttribDivisor(index, divisor | 0);
}

export function createTexture(): number {
    const t = gpu().createTexture();
    return t ? webglTextureHandles.create(t) : 0;
}

export function bindTexture(target: number, texture: number): void {
    gpu().bindTexture(target, webglTextureHandles.get(texture));
}
export function texImage2D(
    target: number, 
    level: number, 
    internalFormat: number,
    width: number, 
    height: number, 
    border: number,
    format: number, 
    type: number, 
    data: MemoryView_Span | Uint8Array | null): void 
{
    gpu().texImage2D(target, level, internalFormat, width, height, border, format, type, toTextureBytes(data) ?? new Uint8Array(0));
}

export function texSubImage2D(
    target: number, level: number, xoffset: number, yoffset: number,
    width: number, height: number, format: number, type: number,
    data: MemoryView_Span | Uint8Array,
): void {
    gpu().texSubImage2D(target, level, xoffset, yoffset, width, height, format, type, toTextureBytes(data));
}

// ---------- 压缩纹理（KTX2 / Basis Universal） ----------

/** 查询 WebGL 扩展是否可用（如 'WEBGL_compressed_texture_astc'）。返回是否存在（boolean）。 */
export function hasExtension(name: string): boolean {
    return gpu().getExtension(name) != null;
}

/** 上传一块 GPU 压缩纹理数据（WebGL2 compressedTexImage2D）。 */
export function compressedTexImage2D(
    target: number, level: number, internalFormat: number,
    width: number, height: number, border: number,
    data: MemoryView_Span | Uint8Array | null,
): void {
    gpu().compressedTexImage2D(target, level, internalFormat, width, height, border, toTextureBytes(data) ?? new Uint8Array(0));
}
export function texParameteri(target: number, pname: number, param: number): void { gpu().texParameteri(target, pname, param); }
export function activeTexture(unit: number): void { gpu().activeTexture(unit); }
export function deleteTexture(texture: number): void {
    const t = webglTextureHandles.get(texture);
    if (t) gpu().deleteTexture(t);
    webglTextureHandles.delete(texture);
}
export function pixelStorei(pname: number, param: number): void { gpu().pixelStorei(pname, param); }
export function generateMipmap(target: number): void { gpu().generateMipmap(target); }

// ---------- 状态与绘制 ----------

export function enable(cap: number): void { gpu().enable(cap); }
export function disable(cap: number): void { gpu().disable(cap); }
export function blendFuncSeparate(srcRGB: number, dstRGB: number, srcA: number, dstA: number): void {
    gpu().blendFuncSeparate(srcRGB, dstRGB, srcA, dstA);
}
export function blendEquation(mode: number): void { gpu().blendEquation(mode); }

// RGB 与 Alpha 各自独立的混合方程（BlendOp 按下发需要它：颜色与 Alpha 的运算可能不同）。
export function blendEquationSeparate(modeRGB: number, modeAlpha: number): void { gpu().blendEquationSeparate(modeRGB, modeAlpha); }
export function clearColor(r: number, g: number, b: number, a: number): void { gpu().clearColor(r, g, b, a); }
export function clear(mask: number): void { gpu().clear(mask); }
export function viewport(x: number, y: number, width: number, height: number): void { gpu().viewport(x, y, width, height); }
export function scissor(x: number, y: number, width: number, height: number): void { gpu().scissor(x, y, width, height); }
export function drawElements(mode: number, count: number, type: number, offset: number): void {
    gpu().drawElements(mode, count, type, offset);
}
// 实例化索引绘制：一次 draw 画 instanceCount 个实例（配合 divisor=1 的逐实例属性）。
export function drawElementsInstanced(mode: number, count: number, type: number, offset: number, instanceCount: number): void {
    gpu().drawElementsInstanced(mode, count, type, offset, instanceCount | 0);
}
export function drawArrays(mode: number, first: number, count: number): void { gpu().drawArrays(mode, first, count); }

/** 分配一张未初始化的 2D 纹理存储（渲染目标用：内容由 GPU 绘制，不传像素数据）。 */
export function texImage2DStorage(
    target: number, level: number, internalFormat: number,
    width: number, height: number, format: number, type: number,
): void {
    gpu().texImage2D(target, level, internalFormat, width, height, 0, format, type, null);
}

// ---------- 帧缓冲（离屏渲染 / RenderTarget，照 MonoGame 的 FramebufferHelper） ----------

export function createFramebuffer(): number {
    const fb = gpu().createFramebuffer();
    return fb ? webglFramebufferHandles.create(fb) : 0;
}
export function bindFramebuffer(target: number, framebuffer: number): void {
    gpu().bindFramebuffer(target, webglFramebufferHandles.get(framebuffer));
}
export function deleteFramebuffer(framebuffer: number): void {
    const fb = webglFramebufferHandles.get(framebuffer);
    if (fb) gpu().deleteFramebuffer(fb);
    webglFramebufferHandles.delete(framebuffer);
}
/** 把一张纹理挂到 FBO 的颜色附着点（attachment = COLOR_ATTACHMENT0 + i）。texture 为整数句柄（id），0 表示解挂。 */
export function framebufferTexture2D(
    target: number, attachment: number, texTarget: number,
    texture: number, level: number,
): void {
    gpu().framebufferTexture2D(target, attachment, texTarget, webglTextureHandles.get(texture), level);
}
/** 返回 FBO 完整性状态（FRAMEBUFFER_COMPLETE 表示可用）。 */
export function checkFramebufferStatus(target: number): number { return gpu().checkFramebufferStatus(target); }

export function createRenderbuffer(): number {
    const rb = gpu().createRenderbuffer();
    return rb ? webglRenderbufferHandles.create(rb) : 0;
}
export function bindRenderbuffer(target: number, renderbuffer: number): void {
    gpu().bindRenderbuffer(target, webglRenderbufferHandles.get(renderbuffer));
}
export function renderbufferStorage(target: number, internalFormat: number, width: number, height: number): void {
    gpu().renderbufferStorage(target, internalFormat, width, height);
}
/** 把 renderbuffer（深度 / 模板）挂到 FBO 的对应附着点。 */
export function framebufferRenderbuffer(
    target: number, attachment: number, rbTarget: number, renderbuffer: number,
): void {
    gpu().framebufferRenderbuffer(target, attachment, rbTarget, webglRenderbufferHandles.get(renderbuffer));
}
export function deleteRenderbuffer(renderbuffer: number): void {
    const rb = webglRenderbufferHandles.get(renderbuffer);
    if (rb) gpu().deleteRenderbuffer(rb);
    webglRenderbufferHandles.delete(renderbuffer);
}

/**
 * 分配多重采样 renderbuffer 存储（MSAA 颜色 / 深度附件）。samples 为每像素采样数。
 * 这是「离屏 FBO 级别」的多重采样：锯齿在渲染源头被磨平，
 * 与画布 getContext 的 antialias 无关（画布 antialias 只作用直接画到画布的几何体轮廓，够不到离屏纹理内容）。
 */
export function renderbufferStorageMultisample(
    target: number, samples: number, internalFormat: number, width: number, height: number,
): void {
    gpu().renderbufferStorageMultisample(target, samples, internalFormat, width, height);
}

/**
 * 把多重采样帧缓冲解析（resolve）到单采样帧缓冲。
 * 用途：把 MSAA 离屏目标 resolve 进普通纹理（RenderTarget2D.GLTexture），使其可被采样 / 画到屏幕。
 * 注意这只是「把多重采样结果拷成单采样纹理」——画布最终的 antialias 设置不会重算这一步的结果。
 */
export function blitFramebuffer(
    srcX0: number, srcY0: number, srcX1: number, srcY1: number,
    dstX0: number, dstY0: number, dstX1: number, dstY1: number,
    mask: number, filter: number,
): void {
    gpu().blitFramebuffer(srcX0, srcY0, srcX1, srcY1, dstX0, dstY0, dstX1, dstY1, mask, filter);
}

// ---------- 剔除 / 深度（照 MonoGame 的 RasterizerState / DepthStencilState 下发） ----------

export function cullFace(mode: number): void { gpu().cullFace(mode); }
export function frontFace(mode: number): void { gpu().frontFace(mode); }
export function depthMask(flag: boolean): void { gpu().depthMask(flag); }
export function depthFunc(func: number): void { gpu().depthFunc(func); }

// ---------- 模板（StencilState 下发） ----------
// 比较函数复用 depthFunc 那批常量：GL 的 stencilFunc 与 depthFunc 用的是同一组（NEVER/LESS/…/ALWAYS）。
export function stencilMask(mask: number): void { gpu().stencilMask(mask); }
export function stencilFunc(func: number, reference: number, mask: number): void { gpu().stencilFunc(func, reference, mask); }
export function stencilOp(fail: number, zfail: number, zpass: number): void { gpu().stencilOp(fail, zfail, zpass); }
export function stencilFuncSeparate(face: number, func: number, reference: number, mask: number): void { gpu().stencilFuncSeparate(face, func, reference, mask); }
export function stencilOpSeparate(face: number, fail: number, zfail: number, zpass: number): void { gpu().stencilOpSeparate(face, fail, zfail, zpass); }
