var __defProp = Object.defineProperty;
var __name = (target, value) => __defProp(target, "name", { value, configurable: true });

// worker.js
var APK = "/downloads/Nexora-Android-2.3.0.apk";
var LEGACY_APK = "/downloads/Nexora-Android-2.1.0-preview.apk";
async function download(request, env, manifestPath = "/downloads/apk-manifest.json", contentType = "application/vnd.android.package-archive") {
  const metadata = await env.ASSETS.fetch(new Request(new URL(manifestPath, request.url)));
  if (!metadata.ok) return new Response("Download is being prepared", { status: 503 });
  const manifest = await metadata.json();
  const etag = '"' + manifest.sha256 + '"';
  const headers = new Headers({
    "Content-Type": contentType,
    "Content-Disposition": 'attachment; filename="' + manifest.name + '"',
    "Accept-Ranges": "bytes",
    "ETag": etag,
    "Cache-Control": "no-cache",
    "X-Nexora-Build": String(manifest.build),
    "X-Content-Type-Options": "nosniff"
  });
  if (request.headers.get("If-None-Match") === etag && !request.headers.has("Range"))
    return new Response(null, { status: 304, headers });
  let start = 0, end = manifest.size - 1, status = 200;
  const range = request.headers.get("Range");
  if (range && (!request.headers.has("If-Range") || request.headers.get("If-Range") === etag)) {
    const match = /^bytes=(\d*)-(\d*)$/.exec(range);
    if (!match || !match[1] && !match[2]) {
      headers.set("Content-Range", "bytes */" + manifest.size);
      return new Response(null, { status: 416, headers });
    }
    if (!match[1]) start = Math.max(0, manifest.size - Number(match[2]));
    else {
      start = Number(match[1]);
      if (match[2]) end = Math.min(end, Number(match[2]));
    }
    if (!Number.isSafeInteger(start) || !Number.isSafeInteger(end) || start > end || start >= manifest.size) {
      headers.set("Content-Range", "bytes */" + manifest.size);
      return new Response(null, { status: 416, headers });
    }
    status = 206;
    headers.set("Content-Range", `bytes ${start}-${end}/${manifest.size}`);
  }
  headers.set("Content-Length", String(end - start + 1));
  if (request.method === "HEAD") return new Response(null, { status, headers });
  let offset = 0;
  const selected = [];
  for (const part of manifest.parts) {
    const partEnd = offset + part.size - 1;
    if (end >= offset && start <= partEnd)
      selected.push({ name: part.name, start: Math.max(0, start - offset), end: Math.min(part.size - 1, end - offset) });
    offset += part.size;
  }
  let index = 0, reader, skip = 0, remaining = 0;
  const stream = new ReadableStream({
    async pull(controller) {
      try {
        while (true) {
          if (!reader) {
            if (index === selected.length) {
              controller.close();
              return;
            }
            const part = selected[index++];
            const response = await env.ASSETS.fetch(new Request(
              new URL("/downloads/" + part.name, request.url),
              { headers: { Range: `bytes=${part.start}-${part.end}` } }
            ));
            if (response.status !== 200 && response.status !== 206 || !response.body)
              throw new Error("Download part unavailable");
            skip = response.status === 200 ? part.start : 0;
            remaining = part.end - part.start + 1;
            reader = response.body.getReader();
          }
          const next = await reader.read();
          if (next.done) {
            reader.releaseLock();
            reader = void 0;
            if (remaining !== 0) throw new Error("Incomplete download part");
            continue;
          }
          let chunk = next.value;
          if (skip >= chunk.byteLength) {
            skip -= chunk.byteLength;
            continue;
          }
          if (skip) {
            chunk = chunk.subarray(skip);
            skip = 0;
          }
          const length = Math.min(remaining, chunk.byteLength);
          if (length) controller.enqueue(chunk.subarray(0, length));
          remaining -= length;
          if (remaining === 0) {
            await reader.cancel();
            reader.releaseLock();
            reader = void 0;
          }
          if (length) return;
        }
      } catch (error) {
        controller.error(error);
      }
    },
    async cancel(reason) {
      if (reader) await reader.cancel(reason);
    }
  });
  return new Response(stream, { status, headers });
}
__name(download, "download");
var worker_default = {
  async fetch(request, env) {
    const path = new URL(request.url).pathname;
    if ((request.method === "GET" || request.method === "HEAD") &&
        (path === "/downloads/Nexora-Android-2.5.3.apk" || /^\/downloads\/Nexora-delta-\d+-213\.nxd$/.test(path) || /^\/media\/android-(?:features|poster|interface)-build213\.(?:mp4|jpg)$/.test(path))) {
      const target=new URL(request.url);target.protocol="https:";target.host="nexora-android-downloads.kingcjhemidrezarivaz1396477.workers.dev";
      return fetch(new Request(target,request));
    }
    if ((request.method === "GET" || request.method === "HEAD") && path === "/downloads/Nexora-2.5.3-build213-source.zip") return Response.redirect("https://github.com/hamidkiller-u/nexora-android/archive/refs/tags/v2.5.3-build213.zip",307);

    if ((request.method === "GET" || request.method === "HEAD") &&
        (path === "/downloads/Nexora-Android-2.5.1.apk" || path === "/downloads/Nexora-2.5.1-build210-source.zip" || /^\/downloads\/Nexora-delta-(206|207|208|209)-210\.nxd$/.test(path))) {
      const target=new URL(request.url);target.protocol="https:";target.host="nexora-android-downloads.kingcjhemidrezarivaz1396477.workers.dev";
      return fetch(new Request(target,request));
    }

    if ((request.method === "GET" || request.method === "HEAD") &&
        (path === "/downloads/Nexora-Android-2.5.0.apk" || path === "/downloads/Nexora-2.5.0-build209-source.zip" || /^\/downloads\/Nexora-delta-(206|207|208)-209\.nxd$/.test(path))) {
      const target=new URL(request.url);target.protocol="https:";target.host="nexora-android-downloads.kingcjhemidrezarivaz1396477.workers.dev";
      return fetch(new Request(target,request));
    }

    if ((path === APK || path === LEGACY_APK) && (request.method === "GET" || request.method === "HEAD")) return download(request, env);
    if (path === "/downloads/Nexora-2.3.0-build204-source.zip" && (request.method === "GET" || request.method === "HEAD"))
      return download(request, env, "/downloads/source-manifest.json", "application/zip");
    if ((request.method === "GET" || request.method === "HEAD") &&
        (path === "/android-update.json" || path === "/downloads/Nexora-Android-2.3.1.apk" || path === "/downloads/Nexora-2.3.1-build205-source.zip")) {
      const target = new URL(request.url);
      target.protocol = "https:";
      target.host = "nexora-android-downloads.kingcjhemidrezarivaz1396477.workers.dev";
      return fetch(new Request(target, request));
    }
    if ((request.method === "GET" || request.method === "HEAD") &&
        (path === "/android-update.json" || path === "/downloads/Nexora-Android-2.3.1.apk" || path === "/downloads/Nexora-2.3.1-build205-source.zip")) {
      const target = new URL(request.url);
      target.protocol = "https:";
      target.host = "nexora-android-downloads.kingcjhemidrezarivaz1396477.workers.dev";
      return fetch(new Request(target, request));
    }
    if ((request.method === "GET" || request.method === "HEAD") &&
        (path === "/downloads/Nexora-Android-2.4.0.apk" || path === "/downloads/Nexora-2.4.0-build206-source.zip" || /^\/downloads\/Nexora-delta-\d+-206\.nxd$/.test(path))) {
      const target = new URL(request.url); target.protocol="https:"; target.host="nexora-android-downloads.kingcjhemidrezarivaz1396477.workers.dev";
      return fetch(new Request(target, request));
    }
    if ((request.method === "GET" || request.method === "HEAD") &&
        (path === "/downloads/Nexora-Android-2.4.1.apk" || path === "/downloads/Nexora-2.4.1-build207-source.zip" || /^\/downloads\/Nexora-delta-\d+-207\.nxd$/.test(path))) {
      const target = new URL(request.url); target.protocol="https:"; target.host="nexora-android-downloads.kingcjhemidrezarivaz1396477.workers.dev";
      return fetch(new Request(target, request));
    }
    if ((request.method === "GET" || request.method === "HEAD") &&
        (path === "/downloads/Nexora-Android-2.4.2.apk" || path === "/downloads/Nexora-2.4.2-build208-source.zip" || /^\/downloads\/Nexora-delta-(206|207)-208\.nxd$/.test(path))) {
      const target=new URL(request.url);target.protocol="https:";target.host="nexora-android-downloads.kingcjhemidrezarivaz1396477.workers.dev";
      return fetch(new Request(target,request));
    }
    const response = await env.ASSETS.fetch(request);
    const result = new Response(response.body, response);
    result.headers.set("X-Content-Type-Options", "nosniff");
    result.headers.set("Referrer-Policy", "strict-origin-when-cross-origin");
    result.headers.set("X-Frame-Options", "DENY");
    if (path === "/android-update.json") result.headers.set("Cache-Control", "no-cache");
    return result;
  }
};
export {
  worker_default as legacyWorker
};
//# sourceMappingURL=worker.js.map
