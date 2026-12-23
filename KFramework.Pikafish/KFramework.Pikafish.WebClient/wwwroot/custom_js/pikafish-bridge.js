// pikafish-js Worker 宿主：C# 通过 [JSImport] 推送命令、每帧拉取 WorkerToMain 消息。
// 本模块不注册 [JSExport] 回调，避免改动 KFramework.TSEngine 生成的 jsengine/main.js。
let engineWorker = null;
let pendingMessages = [];
// 与 C# 侧 EngineMessageType / EngineErrorCode 数值保持一致。
const MESSAGE_TYPE = { NET_PROGRESS: 0, READY: 1, STDERR: 2, ERROR: 3, LINE: 4 };
const ERROR_CODE = { UNSUPPORTED_ENV: 0, WORKER_ERROR: 2 };

function start(workerUrl, initJson) {
  stop();
  if (typeof Worker === 'undefined') {
    console.error('[pikafish-bridge] Web Workers are required to run Pikafish.');
    pendingMessages.push({
      type: MESSAGE_TYPE.ERROR, code: ERROR_CODE.UNSUPPORTED_ENV, message: 'Web Workers are required to run Pikafish.',
    });
    return;
  }
  try {
    engineWorker = new Worker(workerUrl, { type: 'classic', name: 'pikafish-engine' });
  } catch (error) {
    console.error('[pikafish-bridge] 创建 Worker 失败:', workerUrl, error);
    pendingMessages.push({
      type: MESSAGE_TYPE.ERROR, code: ERROR_CODE.WORKER_ERROR, message: String(error),
    });
    return;
  }
  engineWorker.onmessage = (event) => {
    if (event.data && event.data.type === MESSAGE_TYPE.ERROR) {
      console.error('[pikafish-bridge] Worker error:', JSON.stringify(event.data));
    }
    if (event.data && (event.data.type === MESSAGE_TYPE.STDERR
      || (event.data.type === MESSAGE_TYPE.LINE
        && /CRITICAL|ERROR/i.test(event.data.line?.raw || '')))) {
      console.log('[pikafish-bridge] engine:', JSON.stringify(event.data));
    }
    pendingMessages.push(event.data);
  };
  engineWorker.onerror = (event) => {
    console.error('[pikafish-bridge] Worker 错误:', workerUrl, event.message || event);
    pendingMessages.push({
      type: MESSAGE_TYPE.ERROR, code: ERROR_CODE.WORKER_ERROR, message: event.message || 'Engine worker crashed.',
    });
  };
  // Worker 内 importScripts()/fetch() 的相对路径相对 /custom_js/engine.worker.js 解析，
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
  } catch {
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
    } catch {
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
  } catch {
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

// ---- C# 引擎（KFramework.Pikafish.Engine）加载 NNUE 权重用的带进度下载 ----
let fetchJob = null;

function beginNetFetch(url) {
  fetchJob = { loaded: 0, total: 0, done: false, error: '', bytes: null };
  const job = fetchJob;
  fetch(absoluteUrl(url)).then(async (response) => {
    if (!response.ok) throw new Error('HTTP ' + response.status);
    const length = Number(response.headers.get('Content-Length') || 0);
    job.total = Number.isFinite(length) && length > 0 ? length : 0;
    if (!response.body || typeof response.body.getReader !== 'function') {
      const buffer = await response.arrayBuffer();
      job.bytes = new Uint8Array(buffer);
      job.loaded = buffer.byteLength;
      if (!job.total) job.total = buffer.byteLength;
      return;
    }
    const reader = response.body.getReader();
    const chunks = [];
    for (;;) {
      const { done, value } = await reader.read();
      if (done) break;
      if (value && value.length > 0) {
        chunks.push(value);
        job.loaded += value.length;
      }
    }
    const merged = new Uint8Array(job.loaded);
    let offset = 0;
    for (const chunk of chunks) {
      merged.set(chunk, offset);
      offset += chunk.length;
    }
    job.bytes = merged;
    if (!job.total) job.total = merged.length;
  }).then(() => {
    if (fetchJob === job) job.done = true;
  }).catch((error) => {
    if (fetchJob === job) {
      job.error = String(error && error.message ? error.message : error);
      job.done = true;
    }
  });
}

function getNetFetchProgress() {
  if (!fetchJob) return '';
  return JSON.stringify({
    loaded: fetchJob.loaded,
    total: fetchJob.total,
    done: fetchJob.done,
    error: fetchJob.error,
  });
}

function takeNetFetchBytes() {
  const job = fetchJob;
  fetchJob = null;
  return job && job.bytes ? job.bytes : new Uint8Array(0);
}

export { start, sendCommand, takeMessages, stop, getCapabilities, beginNetFetch, getNetFetchProgress, takeNetFetchBytes };
