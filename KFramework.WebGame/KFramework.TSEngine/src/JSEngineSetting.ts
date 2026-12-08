// 引擎全局设置（TS 侧）：C# 侧 JSEngineSetting 在启动时经 [JSImport(module: "JSEngineSetting")]
// 把值写进来，浏览器侧各模块（含 Worker）直接读取，避免每个 API 调用都透传设置参数。
//
// 注意：Worker 与主线程是不同 JS 上下文，模块实例不共享。纹理解码请求由主线程从本模块读取
// 当前 flags 后随请求一并传入 Worker（见 texture.ts 的 dispatchDecode），无需单独同步设置到 Worker。

// JSImageBitmapOptionsFlags：与 C# 侧同名枚举的位值保持一致
//   bit0 = colorSpaceConversion:'none'
//   bit1 = premultiplyAlpha:'none'
//   bit2 = premultiplyAlpha:'premultiply'
let _bitmapDecodeFlags = 0;

// 图片解码方案（int 枚举，与 C# 侧 JSEngineSetting.ImageDecodeMethod 一致）：
//   0 = createImageBitmap（走 Worker）
//   1 = <img> 标签 + img.decode()（Worker 无 DOM，只能在主线程执行）
let _imageDecodeMethod = 0;

// C# 启动时 / 运行时切换时调用：一次性写入当前全部设置。
export function setSettings(flags: number, method: number): void {
    _bitmapDecodeFlags = flags;
    _imageDecodeMethod = method;
    console.log(`JSEngineSetting: bitmapDecodeFlags=${_bitmapDecodeFlags}, imageDecodeMethod=${_imageDecodeMethod}`);
}

export function getBitmapDecodeFlags(): number {
    return _bitmapDecodeFlags;
}

export function getImageDecodeMethod(): number {
    return _imageDecodeMethod;
}
