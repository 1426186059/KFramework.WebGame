// WebGL 原生对象的整数句柄注册表。
//
// 背景：C# 侧原来直接持有 JSObject（WebGLShader / WebGLProgram / WebGLBuffer ... 的托管包装）。
// JSObject 本身是托管对象、有自己的终结器；当持有它的 C# 对象被 GC 时，两者同时进终结队列、
// 顺序不定。JSObject 若先被回收，其内部 JS handle 归零，C# 再拿它调 [JSImport] 就抛
// ObjectDisposedException —— 在 finalizer 线程无人捕获会直接终止 WASM runtime。
//
// 解决：C# 侧一律只持有 int 句柄（值类型，无生命周期），JS 侧按对象类别各维护一张
// id → 原生对象 的字典。每类独立计数器 + 独立字典：类型安全、查找快、不会跨类串号。
// 句柄 0 约定为 null（对应 WebGL 的 null 对象），id 从 1 开始自增。

/** 单类 WebGL 对象的句柄表。T必须是对象；每实例自带计数器与字典，各类互不干扰。 */
class HandleTable<T extends object> {
    private _nextId = 0;
    private readonly _byId = new Map<number, T>();

    /** 登记一个原生对象，返回新句柄（0 永远保留给 null）。 */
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

    /** 删除句柄并从字典移除；句柄 0 为 no-op。 */
    delete(id: number): void {
        if (!id) return;
        this._byId.delete(id);
    }
}

export const shaderHandles = new HandleTable<WebGLShader>();
export const programHandles = new HandleTable<WebGLProgram>();
export const locationHandles = new HandleTable<WebGLUniformLocation>();
export const bufferHandles = new HandleTable<WebGLBuffer>();
export const vaoHandles = new HandleTable<WebGLVertexArrayObject>();
export const framebufferHandles = new HandleTable<WebGLFramebuffer>();
export const renderbufferHandles = new HandleTable<WebGLRenderbuffer>();
export const textureHandles = new HandleTable<WebGLTexture>();
