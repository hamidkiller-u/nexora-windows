const FEED216 = "{\"latestVersionCode\": 216, \"minimumVersionCode\": 216, \"versionName\": \"2.5.6\", \"downloadUrl\": \"https://nexora.hamidgogoli.ir/downloads/Nexora-Android-2.5.6.apk\", \"sha256\": \"66a7be0de2c9e0335cc848df6071990b58f395ad8f74c768bb3e35d3981cdd5c\", \"notesFa\": \"\u0627\u0635\u0644\u0627\u062d \u0627\u062a\u0635\u0627\u0644 \u062f\u0633\u062a\u06cc \u062f\u0631 \u0634\u0628\u06a9\u0647 \u0636\u0639\u06cc\u0641\u060c \u067e\u06cc\u0646\u06af \u06af\u0631\u0648\u0647\u06cc\u060c \u0645\u0633\u06cc\u0631 \u0628\u0631\u0646\u0627\u0645\u0647\u200c\u0647\u0627\u06cc \u0645\u0646\u062a\u062e\u0628 \u0648 QR\u061b \u062f\u0631\u06cc\u0627\u0641\u062a \u062e\u0648\u062f\u06a9\u0627\u0631 \u062a\u063a\u06cc\u06cc\u0631\u0627\u062a \u0647\u0646\u06af\u0627\u0645 \u0628\u0627\u0632\u06a9\u0631\u062f\u0646 \u0628\u0631\u0646\u0627\u0645\u0647. \u0646\u0635\u0628 \u0628\u0627 \u062a\u0623\u06cc\u06cc\u062f \u0627\u0646\u062f\u0631\u0648\u06cc\u062f.\", \"notesEn\": \"Weak-network manual connection, batch probes, selected apps and QR fixes. Automatically downloads changes on opening. Android confirms installation.\", \"deltas\": [{\"fromVersionCode\": 208, \"url\": \"https://nexora.hamidgogoli.ir/downloads/Nexora-delta-208-216.nxd\", \"sha256\": \"b1cd8493f3de23a8bfafe67e9b0342bd0df682b4dc71e1ee6f9e495877b8fc42\", \"size\": 1094249, \"baseSha256\": \"80193db2a7d89ebaef8aca7b47e1c399fd0e1863dbc6c492f855504f362fd259\"}, {\"fromVersionCode\": 209, \"url\": \"https://nexora.hamidgogoli.ir/downloads/Nexora-delta-209-216.nxd\", \"sha256\": \"49603a664e2bf026dc58fcde26cea6a6ba589118291b59cedf72593a4ac6b154\", \"size\": 1094253, \"baseSha256\": \"8595b33004f7723ab5f16a49293bf0dc7741cce64fe961d4a19027f271dc8430\"}, {\"fromVersionCode\": 210, \"url\": \"https://nexora.hamidgogoli.ir/downloads/Nexora-delta-210-216.nxd\", \"sha256\": \"aa51ebe2e16f7fe1b6220bdbe5920391d2f264ba481e115c8f8a66ed41ea8160\", \"size\": 1094253, \"baseSha256\": \"dda872f9c725f7c3771edbf4649e7b48d4f08cdb419aba6a39ce72c57a85ff5f\"}, {\"fromVersionCode\": 211, \"url\": \"https://nexora.hamidgogoli.ir/downloads/Nexora-delta-211-216.nxd\", \"sha256\": \"2277a248c63a3e44d0261a3b41df5c636f5de0be70e86ed546ed92d4dd0d5f7b\", \"size\": 1094252, \"baseSha256\": \"20ddb6f011216d23236364567f41431277e77dffce3e18a3fe93f45ef92e1240\"}, {\"fromVersionCode\": 213, \"url\": \"https://nexora.hamidgogoli.ir/downloads/Nexora-delta-213-216.nxd\", \"sha256\": \"28870b26568c79a38446835319b46520bc84e820cf85f1502e209ba18775d35f\", \"size\": 1092200, \"baseSha256\": \"c19dbe7de0bbc0e87f41df19529b8e371feb2e309ad901d5db46657a33916119\"}, {\"fromVersionCode\": 214, \"url\": \"https://nexora.hamidgogoli.ir/downloads/Nexora-delta-214-216.nxd\", \"sha256\": \"ab56bac570cd90db971e1acb1af4e878ee805b7eaa5fa4def6c4ecc271bb8819\", \"size\": 1092109, \"baseSha256\": \"96f37b6131c283581375bf37d0257a8a620fa9a20b2189a699b2357203d308d4\"}, {\"fromVersionCode\": 215, \"url\": \"https://nexora.hamidgogoli.ir/downloads/Nexora-delta-215-216.nxd\", \"sha256\": \"0af0ae6762b12a77f841002a150e0f8a6461e991b56c5ba2cef33950fe26f807\", \"size\": 1092104, \"baseSha256\": \"937a915d33a659b543ad71bb8dfa457611a7dec917e0d558cf7acf60aaeb003f\"}]}";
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
    if (/^\/downloads\/Nexora-delta-\d+-216\.nxd$/.test(path)) { const target=new URL(request.url); target.host='nexora-android-updates.kingcjhemidrezarivaz1396477.workers.dev'; target.protocol='https:'; return fetch(new Request(target,request)); }

    if ((request.method === "GET" || request.method === "HEAD") && (path === "/downloads/Nexora-Android-2.5.6.apk" || /^\/downloads\/Nexora-delta-\d+-216\.nxd$/.test(path))) {
      const name = path.endsWith('.apk') ? 'Nexora-Android-2.5.6-build216.apk' : path.split('/').pop();
      return Response.redirect('https://github.com/hamidkiller-u/nexora-android/releases/download/v2.5.6-build216/'+name,307);
    }
    if (path === '/android-update.json') return new Response(FEED216,{headers:{'Content-Type':'application/json; charset=utf-8','Cache-Control':'no-cache'}});

    if ((request.method === "GET" || request.method === "HEAD") &&
        (path === "/downloads/Nexora-Android-2.5.6.apk" || /^\/downloads\/Nexora-delta-\d+-216\.nxd$/.test(path))) {
      const target=new URL(request.url);target.protocol="https:";target.host="nexora-android-downloads.kingcjhemidrezarivaz1396477.workers.dev";
      return fetch(new Request(target,request));
    }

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
