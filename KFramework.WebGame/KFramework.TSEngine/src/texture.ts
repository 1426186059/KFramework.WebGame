// 【依赖 C#】由 KFramework.MonoGame.JSBind_Texture 经 [JSImport(module: "texture")] 调用（含 KTX2/Basis 转码）；产物 texture.js 由 SyncJsEngine 复制。

import { sharedBytesOf } from './custom_data_byte_cache.js';
import { assert, resolveModuleUrl } from './cusotm_func.js';
import { getBitmapDecodeFlags, getImageDecodeMethod } from './JSEngineSetting.js';
import { callWorker } from './JSEngineWorker.js';
import { mimeFromBytes, bitmapOptions } from './texture_codec.js';

// 取图像源字节：优先【零拷贝】拿共享托管内存的视图；拿不到才退回 slice() 拷一份。
// 注意：视图只用于主线程读取并复制成独立 ArrayBuffer 传给 Worker；绝不 transfer 共享的 WASM 内存。
function sourceBytes(view: MemoryView_ArraySegment | Uint8Array): Uint8Array {
    const shared = sharedBytesOf(view);
    if (shared) return shared;
    const sliced = (view as MemoryView_ArraySegment).slice();
    return new Uint8Array(sliced.buffer, sliced.byteOffset, sliced.byteLength);
}

// 未知尺寸解码的像素缓存：decodeImageToRgbaAsync1 按 token 入缓存，getImageData(token) 取回后清空。
// 用 Map + token 取代单例 _lastDecoded：主线程里多个瓦片 async 解码会交错（await createImageBitmap 让出后，
// 其他瓦片的 decode 续体可能先写入/取走单例），单例会被互相覆盖或提前取空，导致部分 getImageData 落空
// （"未知尺寸"）。每请求一个 token，彻底并发安全。
const _decodeCache = new Map<number, { width: number; height: number; data: Uint8Array }>();

// ---------- 纹理解码 Worker 调度（走通用 JSEngineWorker） ----------
// 真正的解码 + drawImage + getImageData 在 texture.worker.ts 的任务函数里跑，占 CPU 的
// getImageData 同步回读不阻塞渲染帧（PixiJS preferWorkers 同理）。
// 解码选项 flags 主线程从 JSEngineSetting.ts 全局读取后随请求传入，Worker 不再单独同步设置。

interface DecodeResult { w: number; h: number; pixels: ArrayBuffer }

// <img> 标签 + img.decode() 方案（方法 1）：Worker 无 DOM/Image，只能在主线程执行。
// 复用一张 canvas 做 drawImage + getImageData，占 CPU 的回读仍是同步的。
let _imgCanvas: HTMLCanvasElement | null = null;
let _imgCtx: CanvasRenderingContext2D | null = null;

async function decodeViaImgElement(owned: Uint8Array): Promise<DecodeResult> {
    const blob = new Blob([owned as BlobPart], { type: mimeFromBytes(owned) });
    const url = URL.createObjectURL(blob);
    try {
        const img = new Image();
        img.src = url;
        await img.decode();
        const w = img.naturalWidth, h = img.naturalHeight;
        if (!_imgCanvas) {
            _imgCanvas = document.createElement('canvas');
            _imgCtx = _imgCanvas.getContext('2d', { willReadFrequently: true });
        }
        if (_imgCanvas.width !== w || _imgCanvas.height !== h) {
            _imgCanvas.width = w;
            _imgCanvas.height = h;
        }
        const c = _imgCtx!;
        c.clearRect(0, 0, w, h);
        c.drawImage(img, 0, 0);
        const image = c.getImageData(0, 0, w, h).data;
        return { w, h, pixels: (image.buffer as ArrayBuffer) };
    } finally {
        URL.revokeObjectURL(url);
    }
}

// 把字节复制成独立 ArrayBuffer 并 transfer 给 Worker（共享的 WASM 内存不可 transfer）。
// 解码方案从 JSEngineSetting.ts 全局读取，随请求一并传递：
//   0 = createImageBitmap（Worker 任务）；1 = <img> 标签（主线程，Worker 无 DOM）。
// MIME 与 ImageBitmapOptions 也在主线程算好一起传：Worker realm 拿不到页面 import map，
// 不能静态 import texture_codec.js，所以选项一律由主线程备好（texture_codec.ts 仍是唯一实现）。
function dispatchDecode(raw: Uint8Array): Promise<DecodeResult> {
    const owned = new Uint8Array(raw.byteLength);
    owned.set(raw);
    if (getImageDecodeMethod() !== 0) {
        return decodeViaImgElement(owned);
    }
    return callWorker<DecodeResult>('decodeTexture', {
        buffer: owned.buffer,
        mime: mimeFromBytes(owned),
        options: bitmapOptions(getBitmapDecodeFlags()),
    }, [owned.buffer]);
}

// 纹理解码：借浏览器原生解码器把图像字节（PNG / WebP / JPG 等）解码为 RGBA8。
// C# 侧接口不变，字节经 MemoryView 跨界后复制成独立 ArrayBuffer。

// 未知尺寸（松散图片）：解码成功后把 RGBA8 像素暂存进 _lastDecoded 缓存，返回打包宽高的 int（(w << 16) | h：高 16 位宽、低 16 位高）；
// 调用方解出宽高后，用 getImageData 取回像素。失败（解码失败）返回 -1，不抛。
export async function decodeImageToRgbaAsync1(
    bytes: MemoryView_ArraySegment | Uint8Array,
    token: number,
): Promise<number> {
    try {
        const raw = sourceBytes(bytes) as Uint8Array;
        const result = await dispatchDecode(raw);
        const { w, h, pixels } = result;
        // 断言：宽高均不得大于 short 的最大值（32767），即 ≤ 32767；否则 (w<<16)|h 打包会失真/越界。
        assert(w <= 32767 && h <= 32767,
            `decodeImageToRgbaAsync1 尺寸越界：w=${w} h=${h}（须 ≤ 32767 / short.MaxValue）`);
        // 未知尺寸：按 token 缓存像素，供 getImageData(token) 取回（Map 隔离，不再用单例）
        _decodeCache.set(token, { width: w, height: h, data: new Uint8Array(pixels) });
        // 打包宽高：高 16 位存 w、低 16 位存 h，即 (w << 16) | h。
        return (w << 16) | h;
    } catch (e) {
        // 不再静默 return -1：把真实异常（如 MemoryView.set 构造器不匹配）打到控制台，便于定位根因
        console.error('[texture] decodeImageToRgbaAsync1 解码失败：', e);
        return -1;
    } finally {
        // 视图是 ArraySegment 版，pin 了托管数组，用完必须解 pin
        (bytes as MemoryView_ArraySegment).dispose?.();
    }
}

// 已知尺寸（资源包已带宽高）：解码后直接零拷贝写入 outSize(int[2]) 与 outPixels(长度 = 宽*高*4)，返回 true；
// 缓冲不足返回 false。失败（解码失败）返回 false，不抛。
export async function decodeImageToRgbaAsync2(
    bytes: MemoryView_ArraySegment | Uint8Array,
    outSize: MemoryView_ArraySegment | Int32Array,
    outPixels: MemoryView_ArraySegment | Uint8Array,
): Promise<boolean> {
    try {
        const raw = sourceBytes(bytes) as Uint8Array;
        const result = await dispatchDecode(raw);
        const { w, h, pixels } = result;
        const image = new Uint8Array(pixels);
        // 已知尺寸：直接写入预分配缓冲
        if (image.byteLength > outPixels.byteLength) return false;
        (outPixels as Uint8Array).set(image, 0);
        (outSize as Int32Array)[0] = w;
        (outSize as Int32Array)[1] = h;
        return true;
    } catch (e) {
        // 不再静默 return false：真实异常（如 MemoryView.set 构造器不匹配：Uint8ClampedArray !== Uint8Array）
        // 必须打到控制台，否则 C# 侧只会看到一句误导性的"纹理解码失败"。
        console.error('[texture] decodeImageToRgbaAsync2 解码失败：', e);
        return false;
    } finally {
        // 视图是 ArraySegment 版，pin 了托管数组，用完必须解 pin
        (bytes as MemoryView_ArraySegment).dispose?.();
        (outSize as MemoryView_ArraySegment)?.dispose?.();
        (outPixels as MemoryView_ArraySegment)?.dispose?.();
    }
}

// 取回「未知尺寸解码」缓存的 RGBA8 像素字节（C# 侧以同步 byte[] 导入）。
// 必须在 decodeImageToRgbaAsync1(bytes) 返回 ≥ 0 之后调用；否则抛错（上一步解码失败或未调用）。
// 直接返回缓存的 Uint8Array：C# 封送复制成新 byte[]，取走即清空缓存，避免多次加载堆积。
// 不再 async / 不再包 JSObject —— 同步返回 byte[] 在本互操作下可行（byte[] 同步封送 = 复制成新数组）。
export function getImageData(seq: number): Uint8Array {
    const cached = _decodeCache.get(seq);
    if (!cached)
        throw new Error('[texture] getImageData 前必须先成功调用 decodeImageToRgbaAsync1（未知尺寸）');
    _decodeCache.delete(seq);
    return cached.data;
}

// ---------- KTX2（Basis Universal 超压缩）纹理上传 ----------

// 懒加载官方 Basis Universal 转码器（basis_transcoder.js + .wasm）。
// 文件随 tsengine 一起复制到 jsengine/deps/ktx2/，路径相对于本模块（deps/ktx2/）。
// 与 Worker 入口同理：静态资源指纹化部署下明文模块名只有页面 import map 认识，
// 必须用 resolveModuleUrl（import.meta.resolve）拿带指纹的真实 URL，new URL 会拼出明文名导致 404。
let _basis: any = null;

async function loadBasis(): Promise<any> {
    if (_basis) return _basis;
    const jsUrl = resolveModuleUrl('./deps/ktx2/basis_transcoder.js');
    await new Promise<void>((resolve, reject) => {
        const s = document.createElement('script');
        s.src = jsUrl;
        s.onload = () => resolve();
        s.onerror = () =>
            reject(new Error('[ktx2] 加载 basis_transcoder.js 失败：请确认其位于 jsengine/deps/ktx2/'));
        document.head.appendChild(s);
    });
    const factory: any = (window as any).BASIS || (globalThis as any).BASIS;
    if (!factory) throw new Error('[ktx2] basis_transcoder.js 未暴露 BASIS 全局');
    const mod: any = await factory({
        // wasm 与 basis_transcoder.js 同目录（deps/ktx2/），必须相对 jsUrl 解析；
        // 若相对 import.meta.url（本模块 texture.js 在 /jsengine/）会导致 wasm 404。
        // .wasm 目前不纳入 JS 指纹规则，故沿用 jsUrl 所在目录即可。
        locateFile: (p: string) => new URL(p, jsUrl).href,
    });
    mod.initializeBasis();
    _basis = mod;
    return mod;
}

/**
 * 借浏览器中的 Basis 转码器把 KTX2（Basis 超压缩）纹理转码为当前设备支持的 GPU 压缩格式，
 * 并直接上传到一张新建的 WebGL2 纹理。
 * @param bytes KTX2 文件字节
 * @param basisFormat 目标 Basis 转码格式枚举（cTFASTC_4x4=10 / cTFBC7_M5=7 / cTFBC3=3 / cTFETC2=1 / cTFPVRTC1_4_RGBA=9 / cTFRGBA32=13）
 * @param glFormat 对应的 WebGL 内部格式枚举（cTFRGBA32 回退时为 RGBA8）
 * @returns 新建的 WebGLTexture
 */
// outBuffer 是 C# 的 ArraySegment<byte> → MemoryView_ArraySegment：转码器要 Uint8Array，先转码到临时缓冲再拷回视图。
//
// 【bytes 这里刻意仍是 byte[]，不像上面两个方法那样走 MemoryView】
// 转码前要先 await loadBasis() 加载 Basis 转码器（首次是几百毫秒的网络往返），
// 而零拷贝视图跨 await 会因堆增长被 detach 而【静默失效】。
// 所以 JS 侧无论如何都得先有一份自有字节；改成 MemoryView 只是把拷贝从"跨界封送"
// 挪到"JS 侧 slice"，拷贝次数不变，反倒多付一次 pin。故维持 byte[]。
export async function transcodeKtx2Into(
    bytes: Uint8Array,
    basisFormat: number,
    outBuffer: MemoryView_ArraySegment | Uint8Array,
): Promise<void> {
    const mod = await loadBasis();
    const src = bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes);
    const ktx2File = new mod.KTX2File(src);
    try {
        if (!ktx2File.isValid())
            throw new Error('[ktx2] 无效的 KTX2 文件');
        if (!ktx2File.startTranscoding())
            throw new Error('[ktx2] Basis startTranscoding 失败');

        // 只转码基础级别（mip 0 / layer 0 / face 0）：GPU 上传延后到 C# 的 CreateCompressedTexture。
        const size = ktx2File.getImageTranscodedSizeInBytes(0, 0, 0, basisFormat);
        if (outBuffer.byteLength < size)
            throw new Error(`[ktx2] 输出缓冲 ${outBuffer.byteLength} 小于所需 ${size}（请检查 GetTranscodedSize）`);
        const dst = new Uint8Array(size);
        if (!ktx2File.transcodeImage(dst, 0, 0, 0, basisFormat, 0, -1, -1))
            throw new Error('[ktx2] 转码基础级别失败');
        (outBuffer as Uint8Array).set(dst, 0);
    } finally {
        ktx2File.close();
        ktx2File.delete();
        (outBuffer as MemoryView_ArraySegment).dispose?.();
    }
}
