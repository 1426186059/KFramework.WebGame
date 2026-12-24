// 所有跨 C#/JS 边界的整数句柄表，统一放在本文件。
//
// 背景：C# 侧只持有 int 句柄（值类型，无 finalizer），JS 侧按对象类别维护
// id → 原生对象 的映射。0 约定为 null，id 从 1 开始自增。
// 每类对象独立计数器 + 独立字典：类型安全、查找快、不会跨类串号。
//
// 句柄只能由本文件的 HandleTable 分配（create），不允许外部指定 id 登记。
class HandleTable {
    _nextId = 0;
    _byId = new Map();
    /** 登记一个新对象，返回新句柄（0 永远保留给 null）。 */
    create(obj) {
        const id = ++this._nextId;
        this._byId.set(id, obj);
        return id;
    }
    /** 句柄 → 原生对象；句柄为 0 或已删除时返回 null。 */
    get(id) {
        if (!id)
            return null;
        return this._byId.get(id) ?? null;
    }
    /** 句柄是否已登记。 */
    has(id) {
        return !!id && this._byId.has(id);
    }
    /** 删除句柄并从字典移除；句柄 0 为 no-op。 */
    delete(id) {
        if (!id)
            return;
        this._byId.delete(id);
    }
}
// ---------- WebGL2（render_webgl20.ts） ----------
export const webglShaderHandles = new HandleTable();
export const webglProgramHandles = new HandleTable();
export const webglLocationHandles = new HandleTable();
export const webglBufferHandles = new HandleTable();
export const webglVaoHandles = new HandleTable();
export const webglFramebufferHandles = new HandleTable();
export const webglRenderbufferHandles = new HandleTable();
export const webglTextureHandles = new HandleTable();
// ---------- WebGPU（render_webgpu.ts） ----------
// 用 @webgpu/types 提供的真实 WebGPU 类型（见 src/types.d.ts 的 reference）。
export const webgpuShaderHandles = new HandleTable();
export const webgpuPipelineHandles = new HandleTable();
export const webgpuBufferHandles = new HandleTable();
export const webgpuTextureHandles = new HandleTable();
export const webgpuSamplerHandles = new HandleTable();
export const webgpuBindGroupHandles = new HandleTable();
export const audioBufferHandles = new HandleTable();
export const audioInstanceHandles = new HandleTable();
export const webSocketHandles = new HandleTable();
export const canvas2dTextureHandles = new HandleTable();
export const csharpWorkerHandles = new HandleTable();
