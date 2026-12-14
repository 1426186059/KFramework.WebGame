// 引擎公共小工具：硬断言 + 模块 URL 解析。
//
// 为什么不用 console.assert：本引擎发布 Release 时会剥离所有 console.*（drop_console /
// 把 console 替换成空 stub），console.assert 属于 console.*，会被一并删除 ——
// 断言逻辑（条件为假才报错）随之整体消失。故所有契约检查统一走这里：
// 它只 throw，不依赖 console，Release 下依然生效。
//
// 用法：
//   import { assert, resolveModuleUrl } from './cusotm_func.js';
//   assert(cond, '出错信息');
//   const url = resolveModuleUrl('./xxx.js');

/**
 * 硬断言：条件为假则抛 {@link Error}。
 * @param cond 必须满足的条件
 * @param msg  失败时的错误信息（建议带上下文，便于定位）
 */
export function assert(cond: boolean, msg: string): void {
    if (!cond) throw new Error('[assert] ' + msg);
}

export function error(msg: string): void {
    throw new Error('[Exception] ' + msg); 
}

/**
 * 解析模块 URL：静态资源指纹化部署下，明文模块名只有页面 index.html 的 import map 认识
 * （映射到 xxx.<指纹>.js）。new URL 不走 import map，会拼出明文名 → 404；
 * import.meta.resolve 走页面 import map，能拿到带指纹的真实 URL。
 * 不支持 import.meta.resolve 的浏览器退回 new URL（未指纹化部署仍可用）。
 */
export function resolveModuleUrl(specifier: string): string {
    const meta = import.meta as ImportMeta & { resolve?: (specifier: string) => string };
    if (typeof meta.resolve === 'function') return meta.resolve(specifier);
    return new URL(specifier, import.meta.url).href;
}
