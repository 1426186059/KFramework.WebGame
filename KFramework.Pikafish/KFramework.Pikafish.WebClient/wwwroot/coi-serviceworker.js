/* 静态托管无法配置 COOP/COEP 响应头时的跨源隔离垫片。
 * 为页面与嵌套的 engine/pthread Worker 补上 COOP/COEP，开启 SharedArrayBuffer。 */
self.addEventListener('install', () => {
  self.skipWaiting();
});

self.addEventListener('activate', (event) => {
  event.waitUntil(self.clients.claim());
});

self.addEventListener('message', (event) => {
  if (event.data && event.data.type === 'claim') self.clients.claim();
});

self.addEventListener('fetch', (event) => {
  if (event.request.method !== 'GET') return;
  const url = new URL(event.request.url);
  if (url.origin !== self.location.origin) return;

  event.respondWith(
    fetch(event.request).then((response) => {
      if (response.status === 0) return response;
      const headers = new Headers(response.headers);
      // fetch() 返回的响应体已自动解压，必须去掉编码与长度头，否则模块脚本会被二次解压而加载失败。
      headers.delete('content-encoding');
      headers.delete('content-length');
      headers.set('Cross-Origin-Opener-Policy', 'same-origin');
      headers.set('Cross-Origin-Embedder-Policy', 'require-corp');
      headers.set('Cross-Origin-Resource-Policy', 'cross-origin');
      return new Response(response.body, {
        status: response.status,
        statusText: response.statusText,
        headers,
      });
    }).catch(() => Response.error()),
  );
});
