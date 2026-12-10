import { legacyWorker } from './android-existing.js';
import home from './index.html';
import app from './app.js.txt';
import windowsCss from './windows.css';
import updateManifest from './windows-update.json.txt';

import updateDownloadsJson from './windows-update-downloads.json.txt';
const UPDATE_DOWNLOADS = JSON.parse(updateDownloadsJson);

const RELEASE_ROOT = 'https://github.com/hamidkiller-u/nexora-windows/releases/download/';
// This commit is replaced with the publication commit before deployment.
const MEDIA_ROOT = 'https://raw.githubusercontent.com/hamidkiller-u/nexora-windows/df0914cf7e2af477115d1ee80e386bc1e5a9133e/docs/assets/';

function protect(response) {
  const result = new Response(response.body, response);
  result.headers.set('X-Content-Type-Options', 'nosniff');
  result.headers.set('Referrer-Policy', 'strict-origin-when-cross-origin');
  result.headers.set('X-Frame-Options', 'DENY');
  return result;
}

function text(request, body, type, cache = 'no-cache') {
  return protect(new Response(request.method === 'HEAD' ? null : body, {
    headers: {'Content-Type': type + '; charset=utf-8', 'Cache-Control': cache}
  }));
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    const path = url.pathname;
    if ((request.method === 'GET' || request.method === 'HEAD')) {
      if (path === '/' || path === '/index.html') return text(request, home, 'text/html');
      if (path === '/app.js') return text(request, app, 'text/javascript');
      if (path === '/windows.css') return text(request, windowsCss, 'text/css');
      if (path === '/windows-update.json') return text(request, updateManifest, 'application/json', 'no-cache, no-store, must-revalidate');
      const sourceMatch = /^\/downloads\/Nexora-Source-(\d+\.\d+\.\d+)\.zip$/.exec(path);
      if (sourceMatch) {
        const upstream = await fetch('https://codeload.github.com/hamidkiller-u/nexora-windows/zip/refs/tags/v' + sourceMatch[1], {method: request.method, redirect: 'follow'});
        const result = protect(upstream);
        result.headers.set('Content-Type', 'application/zip');
        result.headers.set('Content-Disposition', 'attachment; filename="Nexora-Source-' + sourceMatch[1] + '.zip"');
        return result;
      }
      const match = /^\/downloads\/(Nexora-Setup-(\d+\.\d+\.\d+)-(?:x64|x86)\.exe|Nexora-Windows-Update-\d+\.\d+\.\d+-to-(\d+\.\d+\.\d+)-(?:x64|x86|any)\.zip)$/.exec(path);
      if (match) {
        const headers = new Headers();
        for (const name of ['Range', 'If-Range', 'If-None-Match']) {
          if (request.headers.has(name)) headers.set(name, request.headers.get(name));
        }
        const upstreamUrl = UPDATE_DOWNLOADS[match[1]] || RELEASE_ROOT + 'v' + (match[2] || match[3]) + '/' + match[1];
        const upstream = await fetch(upstreamUrl, {method: request.method, headers, redirect: 'follow'});
        const result = protect(upstream);
        result.headers.set('Content-Type', 'application/octet-stream');
        result.headers.set('Content-Disposition', 'attachment; filename="' + match[1] + '"');
        result.headers.set('Accept-Ranges', 'bytes');
        return result;
      }
      if (path === '/media/windows-teaser.mp4' || path === '/media/windows-poster.jpg') {
        const video = path.endsWith('.mp4');
        const filename = video ? 'windows-teaser.mp4' : 'windows-poster.jpg';
        const headers = new Headers();
        for (const name of ['Range', 'If-None-Match', 'If-Modified-Since', 'If-Range']) {
          if (request.headers.has(name)) headers.set(name, request.headers.get(name));
        }
        const upstream = await fetch(MEDIA_ROOT + filename, {method: request.method, headers, cf: {cacheTtl: 86400, cacheEverything: true}});
        const result = protect(upstream);
        result.headers.set('Content-Type', video ? 'video/mp4' : 'image/jpeg');
        result.headers.set('Content-Disposition', 'inline');
        result.headers.set('Accept-Ranges', 'bytes');
        result.headers.set('Cache-Control', upstream.ok ? 'public, max-age=3600' : 'no-store');
        return result;
      }
    }
    return legacyWorker.fetch(request, env);
  }
};
