"use strict";
(() => {
  var NET_PATH = "/pikafish.nnue";
  var CACHE_NAME = "pikafish-net-v1";
  function startEngineWorker(scope) {
    const state = { command: null, ready: false };
    const post = (message) => scope.postMessage(message);
    const describeError = (error) => {
      if (error instanceof Error) return error.message || String(error);
      if (error && typeof error === "object") {
        const parts = [];
        if (error.name) parts.push(String(error.name));
        if (error.message) parts.push(String(error.message));
        if (error.filename) parts.push(String(error.filename));
        if (error.lineno) parts.push("line " + error.lineno);
        if (parts.length) return parts.join(": ");
        try { return JSON.stringify(error); } catch { return Object.prototype.toString.call(error); }
      }
      return String(error);
    };
    // Worker → 主线程的消息类型，数值与 C# 侧 EngineMessageType 保持一致。
    const MESSAGE_TYPE = { NET_PROGRESS: 0, READY: 1, STDERR: 2, ERROR: 3, LINE: 4 };
    // 错误码名称 → C# EngineErrorCode 数值（未识别的错误码归为 ENGINE_CRASHED）。
    const ERROR_CODE = {
      UNSUPPORTED_ENV: 0,
      BUILD_UNAVAILABLE: 1,
      WORKER_ERROR: 2,
      ASSET_LOAD_FAILED: 3,
      NET_SOURCE_INVALID: 4,
      NET_LOAD_FAILED: 5,
      NET_HASH_MISMATCH: 6,
      NET_WRITE_FAILED: 7,
      ENGINE_INIT_FAILED: 8,
      ENGINE_CRASHED: 9,
      INVALID_FEN: 10,
      INVALID_MOVE: 11,
      INVALID_OPTION: 12,
      SEARCH_ABORTED: 13,
      DISPOSED: 14,
    };
    const toErrorCode = (code) => (Object.prototype.hasOwnProperty.call(ERROR_CODE, code) ? ERROR_CODE[code] : 9);
    const fail = (code, error, fatal = false) => {
      post({
        type: MESSAGE_TYPE.ERROR,
        code: toErrorCode(code),
        message: describeError(error),
        fatal
      });
    };
    // 引擎输出行的 DTO 种类，数值与 C# 侧 EngineLineKind 保持一致。
    const LINE_KIND = { OTHER: 0, INFO: 1, BESTMOVE: 2, READYOK: 3 };
    const isInt = (value) => value !== undefined && value !== null && /^[+-]?\d+$/.test(String(value));
    const toInt = (value) => (isInt(value) ? Number(value) : 0);
    const SQUARE_FILES = "abcdefghi";
    const parseSquare = (token) => {
      if (typeof token !== "string" || token.length !== 2) return null;
      const file = SQUARE_FILES.indexOf(token[0].toLowerCase());
      const rankChar = token[1];
      if (file < 0 || rankChar < "0" || rankChar > "9") return null;
      return { file, rank: rankChar.charCodeAt(0) - 48 };
    };
    const parseUcciMove = (token) => {
      if (typeof token !== "string") return null;
      const text = token.trim().toLowerCase();
      if (text.length !== 4) return null;
      const from = parseSquare(text.slice(0, 2));
      const to = parseSquare(text.slice(2, 4));
      return from && to ? { from, to } : null;
    };
    const parseBestmove = (line) => {
      const tokens = line.trim().split(/\s+/).filter(Boolean);
      if (tokens.length < 2 || tokens[0] !== "bestmove") return null;
      let ponder = null;
      const ponderIndex = tokens.indexOf("ponder");
      if (ponderIndex > 0 && ponderIndex + 1 < tokens.length) ponder = tokens[ponderIndex + 1];
      return { bestmove: tokens[1], ponder };
    };
    const parseInfoLine = (line) => {
      const trimmed = line.trim();
      if (!trimmed.startsWith("info")) return null;
      const tokens = trimmed.split(/\s+/).filter(Boolean);
      const info = { raw: trimmed };
      for (let index = 1; index < tokens.length; index++) {
        const token = tokens[index];
        switch (token) {
          case "depth": info.depth = toInt(tokens[++index]); break;
          case "seldepth": info.seldepth = toInt(tokens[++index]); break;
          case "multipv": info.multipv = toInt(tokens[++index]); break;
          case "nodes": info.nodes = toInt(tokens[++index]); break;
          case "nps": info.nps = toInt(tokens[++index]); break;
          case "hashfull": info.hashfull = toInt(tokens[++index]); break;
          case "tbhits": info.tbhits = toInt(tokens[++index]); break;
          case "time": info.time = toInt(tokens[++index]); break;
          case "currmove": info.currmove = parseUcciMove(tokens[++index]); break;
          case "currmovenumber": info.currmovenumber = toInt(tokens[++index]); break;
          case "score": {
            const type = tokens[++index];
            const valueToken = tokens[++index];
            if ((type === "cp" || type === "mate") && isInt(valueToken)) {
              const boundToken = index + 1 < tokens.length ? tokens[index + 1] : null;
              const bound = boundToken === "lowerbound" ? 0 : boundToken === "upperbound" ? 1 : null;
              if (bound !== null) index++;
              info.score = { type: type === "mate" ? 1 : 0, value: Number(valueToken) };
              if (bound !== null) info.score.bound = bound;
            }
            break;
          }
          case "wdl": {
            const win = toInt(tokens[++index]);
            const draw = toInt(tokens[++index]);
            const loss = toInt(tokens[++index]);
            info.wdl = [win, draw, loss];
            break;
          }
          case "pv": {
            const pv = [];
            for (let i = index + 1; i < tokens.length; i++) {
              const move = parseUcciMove(tokens[i]);
              if (move) pv.push(move);
            }
            info.pv = pv;
            index = tokens.length;
            break;
          }
          case "string":
            info.string = tokens.slice(index + 1).join(" ");
            index = tokens.length;
            break;
        }
      }
      return info;
    };
    const buildEngineLine = (rawLine) => {
      const raw = String(rawLine);
      const trimmed = raw.trim();
      const line = { raw, kind: LINE_KIND.OTHER };
      if (!trimmed) return line;
      if (trimmed === "readyok") {
        line.kind = LINE_KIND.READYOK;
        return line;
      }
      const best = parseBestmove(trimmed);
      if (best) {
        line.kind = LINE_KIND.BESTMOVE;
        line.bestmove = parseUcciMove(best.bestmove);
        if (best.ponder !== null) line.ponder = parseUcciMove(best.ponder);
        return line;
      }
      const info = parseInfoLine(trimmed);
      if (info) {
        line.kind = LINE_KIND.INFO;
        line.info = info;
      }
      return line;
    };
    scope.addEventListener("message", async (event) => {
      const message = event.data;
      if (!message || typeof message !== "object") return;
      if (message.type === "init") {
        try {
          await initialize(message);
          post({ type: MESSAGE_TYPE.READY, netBytes, netCached: cached });
        } catch (error) {
          fail(errorCode(error), error, true);
        }
        return;
      }
      if (message.type === "command") {
        if (!state.ready || !state.command) {
          post({ type: MESSAGE_TYPE.ERROR, code: toErrorCode("ENGINE_INIT_FAILED"), message: "Engine is not ready." });
          return;
        }
        try {
          state.command(message.command);
        } catch (error) {
          post({
            type: MESSAGE_TYPE.ERROR,
            code: toErrorCode("ENGINE_CRASHED"),
            message: `command "${message.command}": ${describeError(error)}`
          });
        }
        return;
      }
      if (message.type === "dispose") {
        state.ready = false;
        state.command = null;
        scope.close();
      }
    });
    let netBytes = 0;
    let cached = false;
    async function initialize(message) {
      const result = await loadNet(message.net, message.verifyNet);
      netBytes = result.bytes.byteLength;
      cached = result.cached;
      importScripts(message.jsUrl);
      const factory = scope.Pikafish;
      if (typeof factory !== "function") {
        throw Object.assign(new Error("Pikafish factory missing after importScripts()."), {
          code: "ASSET_LOAD_FAILED"
        });
      }
      const module = await factory({
        locateFile: (file) => file.endsWith(".wasm") ? message.wasmUrl : file,
        mainScriptUrlOrBlob: message.jsUrl,
        print: (line) => post({ type: MESSAGE_TYPE.LINE, line: buildEngineLine(line) }),
        printErr: (line) => post({ type: MESSAGE_TYPE.STDERR, line: { raw: String(line), kind: LINE_KIND.OTHER } }),
        noInitialRun: true
      });
      module.FS.writeFile(NET_PATH, result.bytes);
      const initializeEngine = module.cwrap("pikafish_initialize", null, []);
      state.command = module.cwrap("pikafish_command", null, ["string"]);
      initializeEngine();
      try {
        module.FS.unlink?.(NET_PATH);
      } catch {
      }
      state.ready = true;
      post({
        type: MESSAGE_TYPE.NET_PROGRESS,
        loaded: result.bytes.byteLength,
        total: result.bytes.byteLength,
        cached: result.cached
      });
    }
    async function loadNet(source, verify) {
      const cacheable = source.cache !== false && !!source.sha256 && typeof caches !== "undefined";
      const key = cacheable ? cacheKey(source.sha256) : null;
      if (key) {
        const cache = await caches.open(CACHE_NAME);
        const hit = await cache.match(key);
        if (hit) {
          const bytes2 = new Uint8Array(await hit.arrayBuffer());
          try {
            await verifyHash(bytes2, source.sha256, verify);
            post({
              type: MESSAGE_TYPE.NET_PROGRESS,
              loaded: bytes2.byteLength,
              total: bytes2.byteLength,
              cached: true
            });
            return { bytes: bytes2, cached: true };
          } catch (error) {
            await cache.delete(key).catch(() => void 0);
            if (error && typeof error === "object" && "code" in error && error.code === "NET_HASH_MISMATCH") {
              post({ type: MESSAGE_TYPE.STDERR, line: { raw: "Cached NNUE failed verification; downloading again.", kind: LINE_KIND.OTHER } });
            } else {
              throw error;
            }
          }
        }
      }
      const response = await fetch(source.url);
      if (!response.ok) {
        throw Object.assign(new Error(`Network fetch failed: HTTP ${response.status}`), {
          code: "NET_LOAD_FAILED"
        });
      }
      const total = Number(response.headers.get("content-length") ?? 0) || 0;
      let bytes;
      if (!response.body) {
        bytes = new Uint8Array(await response.arrayBuffer());
        post({ type: MESSAGE_TYPE.NET_PROGRESS, loaded: bytes.byteLength, total: total || bytes.byteLength });
      } else {
        const reader = response.body.getReader();
        const chunks = [];
        let loaded = 0;
        for (; ; ) {
          const { done, value } = await reader.read();
          if (done) break;
          if (!value) continue;
          chunks.push(value);
          loaded += value.byteLength;
          post({ type: MESSAGE_TYPE.NET_PROGRESS, loaded, total });
        }
        bytes = new Uint8Array(loaded);
        let offset = 0;
        for (const chunk of chunks) {
          bytes.set(chunk, offset);
          offset += chunk.byteLength;
        }
      }
      await verifyHash(bytes, source.sha256, verify);
      if (key) {
        const cache = await caches.open(CACHE_NAME);
        await cache.put(
          key,
          new Response(toArrayBuffer(bytes), {
            headers: { "Content-Type": "application/octet-stream" }
          })
        ).catch(() => void 0);
      }
      return { bytes, cached: false };
    }
  }
  async function verifyHash(bytes, expected, verify) {
    if (!expected || !verify) return;
    if (!globalThis.crypto?.subtle) {
      throw Object.assign(new Error("SHA-256 verification is unavailable in this context."), {
        code: "NET_HASH_MISMATCH"
      });
    }
    const digest = await crypto.subtle.digest("SHA-256", toArrayBuffer(bytes));
    const actual = Array.from(new Uint8Array(digest)).map((byte) => byte.toString(16).padStart(2, "0")).join("");
    if (actual !== expected.toLowerCase()) {
      throw Object.assign(new Error(`NNUE SHA-256 mismatch: expected ${expected}, got ${actual}`), {
        code: "NET_HASH_MISMATCH"
      });
    }
  }
  function cacheKey(sha256) {
    return new Request(`https://pikafish-js.local/net/${sha256.toLowerCase()}`);
  }
  function toArrayBuffer(bytes) {
    if (bytes.byteOffset === 0 && bytes.byteLength === bytes.buffer.byteLength) {
      return bytes.buffer;
    }
    return bytes.slice().buffer;
  }
  function errorCode(error) {
    if (error && typeof error === "object" && "code" in error && typeof error.code === "string") {
      return error.code;
    }
    return "ENGINE_INIT_FAILED";
  }

  startEngineWorker(self);
})();
