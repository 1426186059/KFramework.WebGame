// 纹理解码 Worker 任务：把 createImageBitmap + OffscreenCanvas drawImage + getImageData 这条链
// 放在 Worker 线程，主线程只做「字节 transfer 过去 → 收 RGBA8 ArrayBuffer」，占 CPU 的
// getImageData 同步回读不阻塞渲染帧。
//
// 由 JSEngineWorker.entry.ts 在收到主线程的 init 消息后【动态 import】进来（见该文件说明），
// 本文件因此不能有任何静态 import：指纹化部署下 Worker realm 拿不到页面 import map，
// 静态 import 的明文名会 404；解码所需的 MIME / ImageBitmapOptions 由主线程算好后随请求传入。
//
// 请求: { buffer: ArrayBuffer, mime: string, options: ImageBitmapOptions }
// 返回: { w, h, pixels: ArrayBuffer }，pixels 写入 transferOut 零拷贝回传。

// 复用一张 OffscreenCanvas：避免每张图新建/销毁；willReadFrequently 让 getImageData 走 CPU 内存，免 GPU→CPU 回读。
// 并发安全：resize→clearRect→drawImage→getImageData 全在同一同步块，中间无 await，不会被交错的解码打断。
let sharedCanvas: OffscreenCanvas | null = null;
let sharedCtx: OffscreenCanvasRenderingContext2D | null = null;

function readPixels(bitmap: ImageBitmap, w: number, h: number): Uint8ClampedArray {
    if (!sharedCanvas) {
        sharedCanvas = new OffscreenCanvas(w, h);
        sharedCtx = sharedCanvas.getContext('2d', { willReadFrequently: true });
    } else if (sharedCanvas.width !== w || sharedCanvas.height !== h) {
        sharedCanvas.width = w;
        sharedCanvas.height = h;
    }
    const c = sharedCtx!;
    c.clearRect(0, 0, w, h);
    c.drawImage(bitmap, 0, 0);
    return c.getImageData(0, 0, w, h).data;
}

export interface DecodeTexturePayload {
    buffer: ArrayBuffer;
    mime: string;
    options: ImageBitmapOptions;
}

export interface DecodeTextureResult {
    w: number;
    h: number;
    pixels: ArrayBuffer;
}

export async function decodeTexture(payload: DecodeTexturePayload, transferOut: Transferable[]): Promise<DecodeTextureResult> {
    let bitmap: ImageBitmap | null = null;
    try {
        const raw = new Uint8Array(payload.buffer);
        const blob = new Blob([raw as BlobPart], { type: payload.mime });
        bitmap = await createImageBitmap(blob, payload.options);
        const w = bitmap.width, h = bitmap.height;
        const image = readPixels(bitmap, w, h);
        // 取到像素后立刻释放 ImageBitmap，避免占用解码器资源。
        bitmap.close();
        bitmap = null;
        // ImageData.data 的 buffer 直接转移回主线程（零拷贝）。
        const pixels = image.buffer as ArrayBuffer;
        transferOut.push(pixels);
        return { w, h, pixels };
    } catch (e) {
        if (bitmap) bitmap.close();
        throw e;
    }
}
