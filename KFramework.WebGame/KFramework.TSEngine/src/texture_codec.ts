// texture.ts 与 texture.worker.ts 共用的解码工具（MIME 嗅探 / ImageBitmapOptions）。
// 独立成模块，避免 worker 脚本重复一份逻辑；相对 import 必须带 .js 扩展名（浏览器原生 ESM）。

// 从 magic 字节推断图像 MIME 类型。
// createImageBitmap 对「无 type 的 Blob」在部分浏览器（尤其 WebP）无法嗅探而抛异常，显式设置 type 保证解码成功。
export function mimeFromBytes(b: Uint8Array): string {
    if (b.length >= 8 &&
        b[0] === 0x89 && b[1] === 0x50 && b[2] === 0x4E && b[3] === 0x47 &&
        b[4] === 0x0D && b[5] === 0x0A && b[6] === 0x1A && b[7] === 0x0A) {
        return 'image/png';
    }
    if (b.length >= 3 && b[0] === 0xFF && b[1] === 0xD8 && b[2] === 0xFF) {
        return 'image/jpeg';
    }
    if (b.length >= 12 && b[0] === 0x52 && b[1] === 0x49 && b[2] === 0x46 && b[3] === 0x46 &&
        b[8] === 0x57 && b[9] === 0x45 && b[10] === 0x42 && b[11] === 0x50) {
        return 'image/webp';
    }
    if (b.length >= 6 &&
        b[0] === 0x47 && b[1] === 0x49 && b[2] === 0x46 &&
        b[3] === 0x38 && (b[4] === 0x37 || b[4] === 0x39) && b[5] === 0x61) {
        return 'image/gif';
    }
    if (b.length >= 2 && b[0] === 0x42 && b[1] === 0x4D) {
        return 'image/bmp';
    }
    if (b.length >= 4 &&
        ((b[0] === 0x49 && b[1] === 0x49 && b[2] === 0x2A && b[3] === 0x00) ||
         (b[0] === 0x4D && b[1] === 0x4D && b[2] === 0x00 && b[3] === 0x2A))) {
        return 'image/tiff';
    }
    return '';
}

// createImageBitmap 选项：位标志映射成 ImageBitmapOptions。
// flags 由主线程从 JSEngineSetting.ts 全局读取后随解码请求传入 Worker（不逐次经 C# 透传）。
// premultiplyAlpha 两位互斥时后写覆盖先写。
export function bitmapOptions(flags: number): ImageBitmapOptions {
    const o: ImageBitmapOptions = {};
    if (flags & 1) o.colorSpaceConversion = 'none';
    if (flags & 2) o.premultiplyAlpha = 'none';
    if (flags & 4) o.premultiplyAlpha = 'premultiply';
    // imageOrientation / resizeWidth / resizeHeight / resizeQuality 不在位标志内：
    // 旋转对地图瓦片无意义，且本工程解码要求原尺寸，缩放会改变像素。
    return o;
}
