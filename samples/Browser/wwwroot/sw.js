// Threads need a cross-origin isolated page. A server can send these headers itself; this adds them on a host that
// cannot, such as GitHub Pages. From https://github.com/dkaraush/tinyasr (Apache-2.0).
self.addEventListener("install", () => self.skipWaiting());
self.addEventListener("activate", e => e.waitUntil(self.clients.claim()));
self.addEventListener("fetch", e => {
  const request = e.request;
  if (request.cache === "only-if-cached" && request.mode !== "same-origin") return;
  e.respondWith(fetch(request).then(response => {
    if (response.status === 0) return response;
    const headers = new Headers(response.headers);
    headers.set("Cross-Origin-Opener-Policy", "same-origin");
    headers.set("Cross-Origin-Embedder-Policy", "require-corp");
    headers.set("Cross-Origin-Resource-Policy", "cross-origin");
    const empty = [101, 204, 205, 304].includes(response.status);
    return new Response(empty ? null : response.body, { status: response.status, statusText: response.statusText, headers });
  }));
});
