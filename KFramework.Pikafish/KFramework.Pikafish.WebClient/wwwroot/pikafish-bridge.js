// pikafish-js Worker 宿主：C# 通过 [JSImport] 推送命令、每帧拉取 WorkerToMain 消息。
// 本模块不注册 [JSExport] 回调，避免改动 KFramework.TSEngine 生成的 jsengine/main.js。
let engineWorker = null;
let pendingMessages = [];

function start(workerUrl, initJson) {
  stop();
  if (typeof Worker === 'undefined') {
    console.error('[pikafish-bridge] Web Workers are required to run Pikafish.');
    pendingMessages.push({
      type: 'error', code: 'UNSUPPORTED_ENV', message: 'Web Workers are required to run Pikafish.',
    });
    return;
  }
  try {
    engineWorker = new Worker(workerUrl, { type: 'classic', name: 'pikafish-engine' });
  } catch (error) {
    console.error('[pikafish-bridge] 创建 Worker 失败:', workerUrl, error);
    pendingMessages.push({
      type: 'error', code: 'WORKER_ERROR', message: String(error),
    });
    return;
  }
  engineWorker.onmessage = (event) => {
    if (event.data && event.data.type === 'error') {
      console.error('[pikafish-bridge] Worker error:', JSON.stringify(event.data));
    }
    if (event.data && (event.data.type === 'stderr'
      || (event.data.type === 'line' && /CRITICAL|ERROR/i.test(event.data.line || '')))) {
      console.log('[pikafish-bridge] engine:', JSON.stringify(event.data));
    }
    pendingMessages.push(event.data);
  };
  engineWorker.onerror = (event) => {
    console.error('[pikafish-bridge] Worker 错误:', workerUrl, event.message || event);
    pendingMessages.push({
      type: 'error', code: 'WORKER_ERROR', message: event.message || 'Engine worker crashed.',
    });
  };
  // Worker 内 importScripts()/fetch() 的相对路径相对 /engine/engine.worker.js 解析，
  // 而配置里的路径是相对页面根，必须在主线程先转成绝对 URL（对应 TS 版 absoluteUrl）。
  const init = JSON.parse(initJson);
  init.jsUrl = absoluteUrl(init.jsUrl);
  init.wasmUrl = absoluteUrl(init.wasmUrl);
  if (init.net && init.net.url) init.net.url = absoluteUrl(init.net.url);
  engineWorker.postMessage(init);
}

function absoluteUrl(value) {
  if (typeof value !== 'string' || !value) return value;
  try {
    return new URL(value, location.href).href;
  } catch (error) {
    return value;
  }
}

function sendCommand(command) {
  if (!engineWorker) return;
  engineWorker.postMessage({ type: 'command', command });
}

function takeMessages() {
  if (pendingMessages.length === 0) return '';
  const batch = pendingMessages;
  pendingMessages = [];
  return JSON.stringify(batch);
}

function stop() {
  if (engineWorker) {
    try {
      engineWorker.postMessage({ type: 'dispose' });
    } catch (error) {
      // Worker may already be gone.
    }
    engineWorker.terminate();
    engineWorker = null;
  }
  pendingMessages = [];
}

function getCapabilities() {
  const simdProbe = new Uint8Array([
    0, 97, 115, 109, 1, 0, 0, 0, 1, 5, 1, 96, 0, 1, 123, 3, 2, 1, 0, 10, 10, 1, 8, 0, 65, 0, 253, 15,
    253, 98, 11,
  ]);
  let simd = false;
  try {
    simd = WebAssembly.validate(simdProbe);
  } catch (error) {
    simd = false;
  }
  return JSON.stringify({
    webAssembly: typeof WebAssembly === 'object',
    simd,
    crossOriginIsolated: globalThis.crossOriginIsolated === true,
    sharedArrayBuffer: typeof SharedArrayBuffer !== 'undefined',
    deviceMemory: navigator.deviceMemory ?? null,
    hardwareConcurrency: Math.max(1, navigator.hardwareConcurrency || 1),
  });
}

export { start, sendCommand, takeMessages, stop, getCapabilities };
