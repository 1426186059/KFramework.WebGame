// 本地资源服务器（Node，仅开发用）：把客户端资源目录通过 HTTP 暴露给浏览器页面。
// 目的：资源动辄 8GB+，不复制进 wwwroot（省磁盘），让浏览器直接从源目录按需拉取。
//
// 用法（一般由同目录 start-assets.bat 调用，root 指向仓库根的 Mir2Res/）：
//   node asset-server.js --port 5080 --root "<Mir2 资源根目录>"
//
// 路径映射（root = Mir2Res）：
//   /MyRes/Localization/... -> MyRes/Localization/  语言包（Chinese.json）
//   /MyRes/Sound/...        -> MyRes/Sound/         音效 wav + SoundList.lst
//   /MyRes/Login/...        -> MyRes/Login/         登录 UI 美术 PNG
//   /resource/...           -> resource/            图集 png / json / fnt 与 default.res.json
//   /assets/...             -> assets/              地图瓦片 jpg、音频 assets/resource/audio/{id}.mp3
//   旧 /Localization/、/Sound/ 前缀自动回落到 /MyRes/ 同名目录（兼容历史写法）
//
// ===== CDN 布局适配（客户端已按线上 CDN 的同一套路径取数）=====
// 客户端路径：模型 assets/resource/{版本}/model/{模型}/{帧}.png（版本来自 Mir2Res/resourceVersion.json），
//             UI 图集 resource/{哈希前2}/{哈希}_{体积}.json|png（来自 Mir2Res/allmanifest<版本>.json）。
// 本地镜像落盘是「无版本段 + manifest key 原路径」，故这里：
//   1) 命中本地原路径 -> 直接返回；
//   2) 未命中 -> 按 CDN 规则映射回本地实际文件（{版本}/ 段剥掉；哈希路径查 manifest 反查 key）；
//   3) 还找不到 -> 回源线上 CDN，流式回给浏览器并异步落盘到本地（下次直接命中）。
// 这样本地已有的资源零复制可用，缺的资源自动补齐，客户端始终用与 CDN 一致的路径。
// 特性：CORS（跨域必需）、Range（为按需分段加载预留）、防目录穿越。

const http = require('http');
const https = require('https');
const fs = require('fs');
const path = require('path');
const url = require('url');

function parseArgs() {
  const args = process.argv.slice(2);
  const opt = { port: 5080, root: process.cwd() };
  for (let i = 0; i < args.length; i++) {
    if (args[i] === '--port') opt.port = parseInt(args[++i], 10);
    else if (args[i] === '--root') opt.root = args[++i];
  }
  return opt;
}

const { port, root } = parseArgs();
const rootResolved = path.resolve(root);

// 回源地址：线上原始传奇 CDN（命名空间固定 fugu_20201203）。
const CDN_ORIGIN = 'https://cdn.yscq-wy.yscq.com/fugu_20201203';

const CORS = {
  'Access-Control-Allow-Origin': '*',
  'Access-Control-Allow-Headers': '*',
  'Access-Control-Allow-Methods': 'GET,HEAD,OPTIONS',
  'Access-Control-Expose-Headers': 'Content-Length,Content-Range',
};

const MIME = {
  '.lib': 'application/octet-stream',
  '.zl': 'application/octet-stream',
  '.db': 'application/octet-stream',
  '.dat': 'application/octet-stream',
  '.map': 'application/octet-stream',
  '.wav': 'audio/wav',
  '.mp3': 'audio/mpeg',
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.bmp': 'image/bmp',
  '.ini': 'text/plain',
  '.txt': 'text/plain; charset=utf-8',
  '.lst': 'text/plain; charset=utf-8',
  '.fnt': 'text/plain; charset=utf-8',
  '.json': 'application/json',
};

// ===== manifest：哈希文件名 -> key 原路径 =====
// allmanifest 的 key 形如 "resource/assets/gameui4/window-sheet/y_common-sheet.json"，
// 值 { v: 哈希, s: 体积 }；CDN 真文件名 = resource/{v前2}/{v}_{s}{扩展名}。
function loadManifest() {
  const map = new Map();
  try {
    const files = fs.readdirSync(rootResolved).filter((f) => /^allmanifest.*\.json$/i.test(f));
    for (const f of files) {
      const dict = JSON.parse(fs.readFileSync(path.join(rootResolved, f), 'utf8'));
      for (const key of Object.keys(dict)) {
        const e = dict[key];
        if (!e || !e.v || e.v.length < 2) continue;
        const hashFile = ('resource/' + e.v.substring(0, 2) + '/' + e.v + '_' + e.s + path.extname(key)).toLowerCase();
        map.set(hashFile, key);
      }
    }
    console.log('[assets] manifest 映射: ' + map.size + ' 个哈希路径');
  } catch (e) {
    console.log('[assets] 未加载 allmanifest（缺文件时走原路径 + 回源）: ' + e.message);
  }
  return map;
}

const manifestMap = loadManifest();

// 把 CDN 路径映射成本地实际相对路径；无法映射返回 null。
function mapToLocalPath(pathname) {
  const rel = pathname.replace(/^\/+/, '');
  // 1) UI 图集/配置：resource/{哈希前2}/{哈希}_{体积}.ext -> manifest key 原路径
  const key = manifestMap.get(rel.toLowerCase());
  if (key) return key;
  // 2) 带版本段资源（模型/图标）：assets/resource/{版本}/xxx -> assets/resource/xxx
  const m = /^assets\/resource\/\d+(?:\.\d+)+\/(.+)$/i.exec(rel);
  if (m) return 'assets/resource/' + m[1];
  return null;
}

function sendFile(filePath, st, req, res) {
  const type = MIME[path.extname(filePath).toLowerCase()] || 'application/octet-stream';
  const headers = { ...CORS, 'Content-Type': type, 'Accept-Ranges': 'bytes' };
  const range = req.headers.range;

  if (range) {
    const m = /bytes=(\d*)-(\d*)/.exec(range);
    if (m) {
      const start = m[1] ? parseInt(m[1], 10) : 0;
      const end = m[2] ? parseInt(m[2], 10) : st.size - 1;
      if (start >= st.size || start > end) {
        res.writeHead(416, { ...headers, 'Content-Range': 'bytes */' + st.size });
        return res.end();
      }
      const last = Math.min(end, st.size - 1);
      res.writeHead(206, {
        ...headers,
        'Content-Range': 'bytes ' + start + '-' + last + '/' + st.size,
        'Content-Length': last - start + 1,
      });
      const stream = fs.createReadStream(filePath, { start, end: last });
      stream.on('error', (e) => { if (!res.headersSent) res.writeHead(500, CORS); res.end('read error: ' + e.message); });
      return stream.pipe(res);
    }
  }

  res.writeHead(200, { ...headers, 'Content-Length': st.size });
  const stream = fs.createReadStream(filePath);
  stream.on('error', (e) => { if (!res.headersSent) res.writeHead(500, CORS); res.end('read error: ' + e.message); });
  stream.pipe(res);
}

// 只把「assets/resource/」「resource/」下的回源结果落盘（地图瓦片/音频本地已有，不重复占盘）。
function saveToLocal(pathname, buf) {
  if (!/^\/(assets\/resource|resource)\//i.test(pathname)) return;
  const p = path.resolve(rootResolved, '.' + path.normalize(pathname));
  if (!p.startsWith(rootResolved)) return;
  fs.mkdir(path.dirname(p), { recursive: true }, () => {
    fs.writeFile(p, buf, (err) => {
      if (err) console.log('[assets] 落盘失败 ' + pathname + ': ' + err.message);
    });
  });
}

// 回源线上 CDN：流式回给浏览器，同时收齐内容异步落盘。
function proxyFromCdn(pathname, query, res) {
  if (pathname.includes('..')) {
    res.writeHead(403, CORS);
    return res.end('forbidden');
  }
  const target = CDN_ORIGIN + pathname + (query || '');
  const lib = target.startsWith('https:') ? https : http;
  const reqUp = lib.get(target, { headers: { 'User-Agent': 'mir2-assets-local/1.0' } }, (r) => {
    if (r.statusCode !== 200) {
      r.resume();
      res.writeHead(r.statusCode === 404 ? 404 : 502, { ...CORS, 'Content-Type': 'text/plain; charset=utf-8' });
      return res.end('[assets] 回源失败 ' + r.statusCode + ': ' + pathname);
    }
    const headers = { ...CORS, 'Content-Type': r.headers['content-type'] || 'application/octet-stream' };
    if (r.headers['content-length']) headers['Content-Length'] = r.headers['content-length'];
    res.writeHead(200, headers);
    const chunks = [];
    r.on('data', (c) => { chunks.push(c); res.write(c); });
    r.on('end', () => {
      res.end();
      const buf = Buffer.concat(chunks);
      saveToLocal(pathname, buf);
      console.log('[assets] 回源并落盘 ' + pathname + ' (' + buf.length + ' 字节)');
    });
    r.on('error', () => { if (!res.headersSent) res.writeHead(502, CORS); res.end(); });
  });
  reqUp.on('error', (e) => {
    if (!res.headersSent) res.writeHead(502, { ...CORS, 'Content-Type': 'text/plain; charset=utf-8' });
    res.end('[assets] 回源异常: ' + e.message);
  });
}

const server = http.createServer((req, res) => {
  if (req.method === 'OPTIONS') {
    res.writeHead(204, CORS);
    return res.end();
  }

  let parsed;
  let pathname;
  try {
    parsed = url.parse(req.url);
    pathname = decodeURIComponent(parsed.pathname);
  } catch (e) {
    res.writeHead(400, CORS);
    return res.end('bad request');
  }

  // 客户端 ContentManager 用 http.BaseAddress + "/xxx" 拼串，可能带出 "//MyRes/..."，
  // 折叠开头的连续斜杠，避免被 url.parse 当成 protocol-relative 的 host 而丢掉目录名。
  pathname = '/' + pathname.replace(/^\/+/, '');
  // 语言包 / 音效已移到 Mir2Res/MyRes/ 下，旧 URL 继续兼容（客户端已改用 /MyRes/...）。
  pathname = pathname.replace(/^\/(Localization|Sound)\//i, '/MyRes/$1/');

  const filePath = path.resolve(rootResolved, '.' + path.normalize(pathname));

  if (!filePath.startsWith(rootResolved)) {
    res.writeHead(403, CORS);
    return res.end('forbidden');
  }

  const query = parsed.search || '';

  fs.stat(filePath, (err, st) => {
    if (!err && st.isFile()) return sendFile(filePath, st, req, res);

    // 本地没有该路径：按 CDN 规则映射回本地实际落盘布局。
    const mappedRel = mapToLocalPath(pathname);
    if (mappedRel) {
      const mappedPath = path.resolve(rootResolved, '.' + path.normalize('/' + mappedRel));
      if (mappedPath.startsWith(rootResolved)) {
        return fs.stat(mappedPath, (e2, s2) => {
          if (!e2 && s2.isFile()) return sendFile(mappedPath, s2, req, res);
          proxyFromCdn(pathname, query, res);
        });
      }
    }
    proxyFromCdn(pathname, query, res);
  });
});

// 监听失败必须给出人能看懂的原因：默认的 EADDRINUSE 是未捕获异常，
// 由 start-assets.bat 的 start 拉起的窗口会瞬间关闭，表现就是“启动不起来”。
server.on('error', (e) => {
  if (e.code === 'EADDRINUSE') {
    console.error('[assets] 端口 ' + port + ' 已被占用。');
    console.error('         多半是已有一个资源服务器在跑：浏览器直接访问 http://127.0.0.1:' + port + '/ 即可；');
    console.error('         若要再起一个，请换端口，例如：node asset-server.js --port 5081 --root "' + rootResolved + '"');
  } else if (e.code === 'EACCES') {
    console.error('[assets] 端口 ' + port + ' 无权限监听（被系统保留或需要管理员）。换端口：--port 5081');
  } else {
    console.error('[assets] 监听 ' + port + ' 失败: ' + (e.code || '?') + ' ' + e.message);
  }
  process.exit(1);
});

server.listen(port, '127.0.0.1', () => {
  console.log('[assets] root = ' + rootResolved);
  console.log('[assets] url  = http://127.0.0.1:' + port + '/   (CDN 路径 -> 本地镜像映射，未命中自动回源 ' + CDN_ORIGIN + ' 并落盘)');
});
