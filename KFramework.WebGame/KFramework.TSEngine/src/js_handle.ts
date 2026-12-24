// 所有跨 C#/JS 边界的整数句柄表，统一放在本文件。
//
// 背景：C# 侧只持有 int 句柄（值类型，无 finalizer），JS 侧按对象类别维护
// id → 原生对象 的映射。0 约定为 null，id 从 1 开始自增。
// 每类对象独立计数器 + 独立字典：类型安全、查找快、不会跨类串号。
//
// 句柄只能由本文件的 HandleTable 分配（create），不允许外部指定 id 登记。

class HandleTable<T extends object> {
    private _nextId = 0;
    private readonly _byId = new Map<number, T>();

    /** 登记一个新对象，返回新句柄（0 永远保留给 null）。 */
    create(obj: T): number {
        const id = ++this._nextId;
        this._byId.set(id, obj);
        return id;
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
/** 解码是异步的：先登记占位对象，拿到句柄后把 buffer 填进去。 */
export interface AudioBufferHandle {
    buffer: AudioBuffer | null;
}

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

export const audioBufferHandles = new HandleTable<AudioBufferHandle>();
export const audioInstanceHandles = new HandleTable<AudioInstanceHandle>();

// ---------- WebSocket（net_websocket.ts） ----------
export interface WebSocketHandle {
    handle: number;
    readonly readyState: number;
    send(data: MemoryView_Span): boolean;
    close(): void;
}

export const webSocketHandles = new HandleTable<WebSocketHandle>();

// ---------- Canvas2D（render_canvas2d.ts） ----------
/** Canvas2D 的纹理和渲染目标都是同一张离屏 canvas，共用一张句柄表、一个 id。 */
export interface Canvas2dSurfaceHandle {
    id: number;
    canvas: HTMLCanvasElement;
    ctx: CanvasRenderingContext2D;
    lastWidth: number;
    lastHeight: number;
    scissorActive: boolean;
}

export const canvas2dTextureHandles = new HandleTable<Canvas2dSurfaceHandle>();

// ---------- 外部 Worker 桥接（csharp_worker_bridge.ts） ----------
/** 一次等待 Worker 回复的调用。 */
export interface CSharpWorkerPending {
    /** 收到 Worker 成功回复时调用，传入 result 字符串。 */
    resolve: (value: string) => void;
    /** Worker 报错、超时或 Worker 被销毁时调用。 */
    reject: (reason: Error) => void;
    /** 超时定时器句柄（timeoutMs <= 0 时不存在），回复到达后需清除。 */
    timeout?: ReturnType<typeof setTimeout>;
}

/** 一个已创建的模块 Worker：含句柄、Worker 实例、请求序号与该 Worker 自己的等待表。 */
export interface CSharpWorkerHandle {
    /** js_handle 分配的唯一句柄（从 1 开始），C# 侧按它定位该 Worker。 */
    id: number;
    /** 浏览器原生 Worker 实例，用于 postMessage / terminate。 */
    worker: Worker;
    /** 该 Worker 的请求编号计数器（每次 callAsync 先 ++ 再作为请求 id）。 */
    seq: number;
    /** 未完成调用表：请求 id → Promise 的 resolve/reject 与超时定时器。 */
    pending: Map<number, CSharpWorkerPending>;
}

export const csharpWorkerHandles = new HandleTable<CSharpWorkerHandle>();
