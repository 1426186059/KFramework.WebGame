// 所有跨 C#/JS 边界的整数句柄表，统一放在本文件。
//
// 背景：C# 侧只持有 int 句柄（值类型，无 finalizer），JS 侧按对象类别维护
// id → 原生对象 的映射。0 约定为 null，id 从 1 开始自增。
// 每类对象独立计数器 + 独立字典：类型安全、查找快、不会跨类串号。
//
// 注意：audio / Canvas2D 的句柄由 C# 侧生成，TS 只负责登记（set），
// 因此 HandleTable 同时提供 alloc() / set() 两种登记方式。

class HandleTable<T extends object> {
    private _nextId = 0;
    private readonly _byId = new Map<number, T>();

    /** 只分配一个 id，不登记对象（用于先要 id、后构造对象的场景）。 */
    alloc(): number {
        return ++this._nextId;
    }

    /** 登记一个新对象，返回新句柄（0 永远保留给 null）。 */
    create(obj: T): number {
        const id = this.alloc();
        this._byId.set(id, obj);
        return id;
    }

    /** 用外部指定的 id 登记对象（C# 侧生成句柄的后端走这里）。 */
    set(id: number, obj: T): void {
        if (!id) return;
        this._byId.set(id, obj);
        if (id >= this._nextId) this._nextId = id + 1;
    }

    /** 句柄 → 原生对象；句柄为 0 或已删除时返回 null。 */
    get(id: number): T | null {
        if (!id) return null;
        return this._byId.get(id) ?? null;
    }

    /** 句柄是否已登记。 */
    has(id: number): boolean {
        return !!id && this._byId.has(id);
    }

    /** 删除句柄并从字典移除；句柄 0 为 no-op。 */
    delete(id: number): void {
        if (!id) return;
        this._byId.delete(id);
    }
}

// ---------- WebGL2（render_webgl20.ts） ----------
export const webglShaderHandles = new HandleTable<WebGLShader>();
export const webglProgramHandles = new HandleTable<WebGLProgram>();
export const webglLocationHandles = new HandleTable<WebGLUniformLocation>();
export const webglBufferHandles = new HandleTable<WebGLBuffer>();
export const webglVaoHandles = new HandleTable<WebGLVertexArrayObject>();
export const webglFramebufferHandles = new HandleTable<WebGLFramebuffer>();
export const webglRenderbufferHandles = new HandleTable<WebGLRenderbuffer>();
export const webglTextureHandles = new HandleTable<WebGLTexture>();

// ---------- WebGPU（render_webgpu.ts） ----------
// 用 @webgpu/types 提供的真实 WebGPU 类型（见 src/types.d.ts 的 reference）。
export const webgpuShaderHandles = new HandleTable<GPUShaderModule>();
export const webgpuPipelineHandles = new HandleTable<GPURenderPipeline>();
export const webgpuBufferHandles = new HandleTable<GPUBuffer>();
export const webgpuTextureHandles = new HandleTable<GPUTexture>();
export const webgpuSamplerHandles = new HandleTable<GPUSampler>();
export const webgpuBindGroupHandles = new HandleTable<GPUBindGroup>();

// ---------- 音频（audio.ts） ----------
export interface AudioInstanceHandle {
    buffer: AudioBuffer;
    source: AudioBufferSourceNode | null;
    gain: GainNode;
    panner: StereoPannerNode;
    loop: boolean;
    volume: number;
    pitch: number;
    pan: number;
    startedAt: number;
    offset: number;
    playing: boolean;
    paused: boolean;
}

export const audioBufferHandles = new HandleTable<AudioBuffer>();
export const audioInstanceHandles = new HandleTable<AudioInstanceHandle>();

// ---------- WebSocket（net_websocket.ts） ----------
export interface WebSocketHandle {
    readonly handle: number;
    readonly readyState: number;
    send(data: MemoryView_Span): boolean;
    close(): void;
}

export const webSocketHandles = new HandleTable<WebSocketHandle>();

// ---------- Canvas2D（render_canvas2d.ts） ----------
export interface Canvas2dSurfaceHandle {
    id: number;
    canvas: HTMLCanvasElement;
    ctx: CanvasRenderingContext2D;
    lastWidth: number;
    lastHeight: number;
    scissorActive: boolean;
}

export const canvas2dTextureHandles = new HandleTable<HTMLCanvasElement>();
export const canvas2dTargetHandles = new HandleTable<Canvas2dSurfaceHandle>();
