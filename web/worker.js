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


// Buffer small updates from bounded upstream ranges so old clients also recover.
const UPDATE_PACKAGES = {"Nexora-Windows-Update-0.9.10-to-0.9.18-x64.zip":{"size":3825921,"sha256":"cff330db79d1361b5a7aa63053a16b0d114152304b7f8a0e0da90096ffe4a5a3"},"Nexora-Windows-Update-0.9.10-to-0.9.18-x86.zip":{"size":3812149,"sha256":"ea0b01f659e1d170fdce774ef75c8ec4645eb15a1b85467217e5c90d97778cc0"},"Nexora-Windows-Update-0.9.11-to-0.9.18-x64.zip":{"size":3826144,"sha256":"553adbadf479a6d63b9a15c922847194ecdea5de71dc5f877f26343ff8751ca6"},"Nexora-Windows-Update-0.9.11-to-0.9.18-x86.zip":{"size":3812372,"sha256":"2d4a2fab365fb4d5463d98f6f227a90e35bd970549b21d1795dceca519958ff8"},"Nexora-Windows-Update-0.9.12-to-0.9.18-x64.zip":{"size":3826361,"sha256":"f93b6a77c5dcd814c5e89975bb0a226e0256f6de101bc30813e740d9528164cb"},"Nexora-Windows-Update-0.9.12-to-0.9.18-x86.zip":{"size":3812577,"sha256":"9fd58820523b43b823622f78ded8c0a81ee3e536ee2bb68da7ea1e184fc1a627"},"Nexora-Windows-Update-0.9.13-to-0.9.18-x64.zip":{"size":3819391,"sha256":"dba1b3284701c2a274ad9fa8dce43f51448b260c4bac1fa5f800b6db738a98c9"},"Nexora-Windows-Update-0.9.13-to-0.9.18-x86.zip":{"size":3805605,"sha256":"2818e03e080f2314efeac0f172e6211368580de642a26994a443fbc08d7a123a"},"Nexora-Windows-Update-0.9.15-to-0.9.18-x64.zip":{"size":3819570,"sha256":"bfb42dd5521cfba0e6b3560e1a975f4ef3c61916879ca5e4f954fbfeb71e019d"},"Nexora-Windows-Update-0.9.15-to-0.9.18-x86.zip":{"size":3805788,"sha256":"bfb00432134a9f1b29667f1fde0d51276d8ab25620971f9500568b8c416e958f"},"Nexora-Windows-Update-0.9.17-to-0.9.18-x64.zip":{"size":3819754,"sha256":"fda8738bef02ad0cdf10053106ce82bb1adda5d09714a3e4dc6e109d485b7714"},"Nexora-Windows-Update-0.9.17-to-0.9.18-x86.zip":{"size":3805973,"sha256":"51117fddcdda038bb14d1511052008104bd625ec2624b6452894020063b63059"},"Nexora-Windows-Update-0.9.4-to-0.9.18-x64.zip":{"size":3824612,"sha256":"8fb7767abce65674e5f5ec63268b61f93e0ab464984a8d83d822bb37369257ee"},"Nexora-Windows-Update-0.9.4-to-0.9.18-x86.zip":{"size":3810842,"sha256":"a284376b2811af0e38de605f5362f99ac8f3024c53cd4df744d3f73aab54c1ec"},"Nexora-Windows-Update-0.9.5-to-0.9.18-x64.zip":{"size":3824835,"sha256":"ac11510fd87f2c55d65a6d739ba1c9ff8aef33cea93c0a1f8c7e0b9d53f181d9"},"Nexora-Windows-Update-0.9.5-to-0.9.18-x86.zip":{"size":3811063,"sha256":"55ab2ca5adad337fbb7047144dea570c3a8c6633721bc51fb10d5129aa35d1c2"},"Nexora-Windows-Update-0.9.6-to-0.9.18-x64.zip":{"size":3825058,"sha256":"dfebbb17a9907d8b99a1d85ddac2fe94dc7c688a8d6ee364d100b48dbef8d125"},"Nexora-Windows-Update-0.9.6-to-0.9.18-x86.zip":{"size":3811283,"sha256":"fce4795b73213b65c4b129dae228d7c0c3b82a2b9d24d08562ad15f64b0ff61e"},"Nexora-Windows-Update-0.9.7-to-0.9.18-x64.zip":{"size":3825274,"sha256":"9d3be71c679246ad08e87444837e5078f352e04cd3d0a0f9cc1812f25c5abf38"},"Nexora-Windows-Update-0.9.7-to-0.9.18-x86.zip":{"size":3811496,"sha256":"ca0a65d57f31e40975d3db072207e2704f1fa1eac87107a83dea44d93f4d673c"},"Nexora-Windows-Update-0.9.8-to-0.9.18-x64.zip":{"size":3825487,"sha256":"e51a2cf89892af7cd590b6264ba373a4f68b9443f8141f0faa4058dc6827e08e"},"Nexora-Windows-Update-0.9.8-to-0.9.18-x86.zip":{"size":3811711,"sha256":"831e78f55728bc73f6dc99a14ee3ddea3a49a6bb50be6a1d578fd6d98ccbd236"},"Nexora-Windows-Update-0.9.9-to-0.9.18-x64.zip":{"size":3825705,"sha256":"df897226d103dd21f571c138026e4343460f34d5052a72f0f9503c564cde3fdd"},"Nexora-Windows-Update-0.9.9-to-0.9.18-x86.zip":{"size":3811927,"sha256":"69b2c52c08e4bd4431764529191261ff78c93b2a89df5ce98e3d816be85bc1d5"},"Nexora-Windows-Update-0.9.3-to-0.9.12-any.zip":{"size":1546018,"sha256":"6f500f60d7643df9d5f21dd636c42f95b7f9dd41a5315e7603a449a4ee5ef540"},"Nexora-Windows-Update-0.9.10-to-0.9.19-x64.zip":{"size":3712520,"sha256":"6678d7828b29456f0486d9aab715c62cde543229141e6be73a79e7d6644d2396"},"Nexora-Windows-Update-0.9.10-to-0.9.19-x86.zip":{"size":3712515,"sha256":"e0b69b77fb65f15b2668d085a8007d85633e52c572508a3cf5a15da06b5b6959"},"Nexora-Windows-Update-0.9.11-to-0.9.19-x64.zip":{"size":3712521,"sha256":"bc9ba1fc62bec85015e42abf079593f6202c411e4b22c2113d7f3b23be56d602"},"Nexora-Windows-Update-0.9.11-to-0.9.19-x86.zip":{"size":3712517,"sha256":"5a60a63b1146e043a9145c544b0381ed5068c7257b1fa3de16ebf86d3ee104b5"},"Nexora-Windows-Update-0.9.12-to-0.9.19-x64.zip":{"size":3712519,"sha256":"eda9a1415c4f944f744d43bdfeb2fcced23b2e00309304f3dda90580952191a3"},"Nexora-Windows-Update-0.9.12-to-0.9.19-x86.zip":{"size":3712515,"sha256":"8a3de4a551c152bcfdc142eb297bae01696ca8ae8091519817c3f454d92af388"},"Nexora-Windows-Update-0.9.13-to-0.9.19-x64.zip":{"size":3712517,"sha256":"d4ece68cec38f6e7f7c886e69709ec748f8ff03eff5bd10237f9f72deb5d8ce8"},"Nexora-Windows-Update-0.9.13-to-0.9.19-x86.zip":{"size":3712516,"sha256":"6de714affbdce1c6805e96946509e595ac935c872627a6459b8385e7b0346b98"},"Nexora-Windows-Update-0.9.15-to-0.9.19-x64.zip":{"size":3712520,"sha256":"34159f5ee548b18950b5a1e7a85513b60236b49bdd3935b749e75112d735ac30"},"Nexora-Windows-Update-0.9.15-to-0.9.19-x86.zip":{"size":3712516,"sha256":"4768110757cda80c563162a3167f5fd0b032af463b65eee1508af60fc7a8a2a2"},"Nexora-Windows-Update-0.9.17-to-0.9.19-x64.zip":{"size":3712521,"sha256":"6c681f940a593dd773a2165ca4c1a81278d8b580fefea1a0f9584b3f9b1af7d8"},"Nexora-Windows-Update-0.9.17-to-0.9.19-x86.zip":{"size":3712517,"sha256":"72cd19fdcb2475168d02b98d610bdad088a6a242dce701ddb321e79280f7e9a5"},"Nexora-Windows-Update-0.9.18-to-0.9.19-x64.zip":{"size":3712519,"sha256":"7e28c3f0c4f764ca54a732e84387fc9e9c53a9cc0f9cef583d2505f1e5393239"},"Nexora-Windows-Update-0.9.18-to-0.9.19-x86.zip":{"size":3712517,"sha256":"d3fb1ce3d0d3936bf5097b31184757fb02de2c66a42b69aa0ae3825807581c9f"},"Nexora-Windows-Update-0.9.4-to-0.9.19-x64.zip":{"size":3712519,"sha256":"dd68bcad571338d5490ee2801946e9a3fe5636161de666a41613071e96c9b64a"},"Nexora-Windows-Update-0.9.4-to-0.9.19-x86.zip":{"size":3712516,"sha256":"110e50c0f4ef6e9a296ec08c0b6bb7da5b6c0e7570020c76ba83d38ed407da1f"},"Nexora-Windows-Update-0.9.5-to-0.9.19-x64.zip":{"size":3712520,"sha256":"49882e75a1e2ab3c4773789aacb1fac18bd69ddea17cff2856376489e3337153"},"Nexora-Windows-Update-0.9.5-to-0.9.19-x86.zip":{"size":3712515,"sha256":"d79b79e1ae045a5390199387f25b3cb100e48627730a52e95c01b9c6466711a8"},"Nexora-Windows-Update-0.9.6-to-0.9.19-x64.zip":{"size":3712518,"sha256":"379c006c07b409860ac3913dc5fbdcf9b5535a32c44b5063af65663ab34d31d3"},"Nexora-Windows-Update-0.9.6-to-0.9.19-x86.zip":{"size":3712515,"sha256":"3e90a89507c4a355197431c6380c04c1f023800f1b0bf7d70a0b0366a7644598"},"Nexora-Windows-Update-0.9.7-to-0.9.19-x64.zip":{"size":3712518,"sha256":"64e2bf4c746c6f9756eb7621cb42d8f8d8699175b8e27216c00c89030cc3d822"},"Nexora-Windows-Update-0.9.7-to-0.9.19-x86.zip":{"size":3712513,"sha256":"5786b598dbab21a851ef13b92b8cc120a46c3ffefcfc6bc884316ab890b67654"},"Nexora-Windows-Update-0.9.8-to-0.9.19-x64.zip":{"size":3712520,"sha256":"d2fdf64df252138b5c50b211938c93aaccaa99a5c492629fa4a65e7fe45c7e1b"},"Nexora-Windows-Update-0.9.8-to-0.9.19-x86.zip":{"size":3712513,"sha256":"17e0b3f122ce14627697c5c379a148adeec37ebd69eb09534909202bbbac3ce3"},"Nexora-Windows-Update-0.9.9-to-0.9.19-x64.zip":{"size":3712517,"sha256":"439c52da7b36e5851aaa92219437e4cc9ca4c33a0a55eab5e6d1e94e199f7fce"},"Nexora-Windows-Update-0.9.9-to-0.9.19-x86.zip":{"size":3712513,"sha256":"90114e9f905ed370103b51f01c9d2549dcffdad49d0437b6733906df6445c993"},"Nexora-Windows-Update-0.9.10-to-0.9.20-x64.zip":{"size":3691338,"sha256":"df3b2c4ce6a58469e3a8a2a7dfcfe2680809daa61f70c1c3940f5dc9542448be"},"Nexora-Windows-Update-0.9.10-to-0.9.20-x86.zip":{"size":3691656,"sha256":"4f63fd24d9a9a5397feca6fe8698bcf56a854b5427ff2216d49fa99d3654960c"},"Nexora-Windows-Update-0.9.11-to-0.9.20-x64.zip":{"size":3691340,"sha256":"38d5905caa88b2257191b4c699c2b67964a0ca1deabb724770e237432760bcfd"},"Nexora-Windows-Update-0.9.11-to-0.9.20-x86.zip":{"size":3691659,"sha256":"9d34876842742004e2f210890540146ed2a901b80f2daa9c26224f7101a6bc65"},"Nexora-Windows-Update-0.9.12-to-0.9.20-x64.zip":{"size":3691338,"sha256":"b016542cb2f6262c45960e7668a42f3d448147d59f8a2be6aa7af58504e5875e"},"Nexora-Windows-Update-0.9.12-to-0.9.20-x86.zip":{"size":3691655,"sha256":"70618850118d0d298a8bd42d076f85b94737f65814a9c8b6cedb7d46e02b8fcd"},"Nexora-Windows-Update-0.9.13-to-0.9.20-x64.zip":{"size":3691338,"sha256":"ac4c19998b4db9bee5c8adfe0eb78705da748a3f353398b9b2c8920fb29a10d9"},"Nexora-Windows-Update-0.9.13-to-0.9.20-x86.zip":{"size":3691655,"sha256":"b81ff9dd4112fd5135a4b5b49b2d9383ab62153eb5040bfa565716b1a1c06daa"},"Nexora-Windows-Update-0.9.15-to-0.9.20-x64.zip":{"size":3691338,"sha256":"bebdb9509f7b117fdd811c1c2908d6efdbf2e97347d78909b738ea3dfc64710b"},"Nexora-Windows-Update-0.9.15-to-0.9.20-x86.zip":{"size":3691656,"sha256":"0d33710b132ea58dd7cc7f29a54ec8aa4dffa6839a7a01e2a3a70b4c65d28150"},"Nexora-Windows-Update-0.9.17-to-0.9.20-x64.zip":{"size":3691341,"sha256":"fb743dc2d93e4ef9be3faf0a1db9e00f808e55bb454f20c64df5a4cd0ec31c41"},"Nexora-Windows-Update-0.9.17-to-0.9.20-x86.zip":{"size":3691655,"sha256":"cd4d1d4493e3eb7bdd416fde815ebae4fe2dca8ffe7b4613dc3062c78fe46230"},"Nexora-Windows-Update-0.9.18-to-0.9.20-x64.zip":{"size":3691339,"sha256":"367f598eba3708a1d0a23aa141bbe70ff9d17af13a69b8193bfe5a12ae69f2d7"},"Nexora-Windows-Update-0.9.18-to-0.9.20-x86.zip":{"size":3691656,"sha256":"a0e36eedd0f4ac2bd3b01b0aec4cb4c823d7987e98eb03bc4eb3a8966867b74d"},"Nexora-Windows-Update-0.9.19-to-0.9.20-x64.zip":{"size":3691222,"sha256":"9199cedce9bba0a367b3f80dc13c33498658a20bed8e274e2e66674fce6893d5"},"Nexora-Windows-Update-0.9.19-to-0.9.20-x86.zip":{"size":3691539,"sha256":"40df619b651ed9356d35b99283951c0f69222ea2c92f815298b6fa0f5815c0fa"},"Nexora-Windows-Update-0.9.4-to-0.9.20-x64.zip":{"size":3691340,"sha256":"9a962f48563bcfd5ea113cf5b3401ae02fb9e79d35edfde7e25aa0a6aad38fe0"},"Nexora-Windows-Update-0.9.4-to-0.9.20-x86.zip":{"size":3691655,"sha256":"069f8b77f8b91fc376ba102a0e671760d816fbd65d9471d346ce6b0adf374cc3"},"Nexora-Windows-Update-0.9.5-to-0.9.20-x64.zip":{"size":3691338,"sha256":"7a1bda7a4146ef52149132cefc70603d413ed73b50b74930cd778b1cb6074cda"},"Nexora-Windows-Update-0.9.5-to-0.9.20-x86.zip":{"size":3691657,"sha256":"aaaa1615cd1616e02281e9cbb495bf6a0ebcfff9b45b29e3b2788407303873e6"},"Nexora-Windows-Update-0.9.6-to-0.9.20-x64.zip":{"size":3691338,"sha256":"4b49042acb9713d18495f1530eba945499dec388110cb0036e2a0c81ea9d4c6b"},"Nexora-Windows-Update-0.9.6-to-0.9.20-x86.zip":{"size":3691656,"sha256":"1990d5c3666e863e79c991498acb2ad04bc867dfb6936e4f3172afa21784df01"},"Nexora-Windows-Update-0.9.7-to-0.9.20-x64.zip":{"size":3691336,"sha256":"4570a3934b6a18669de67fea5220142cd1047e89658fa814d6aaa9ab19660b5a"},"Nexora-Windows-Update-0.9.7-to-0.9.20-x86.zip":{"size":3691654,"sha256":"cd8d6ccc16931477a348cbd598883cb1eb1348c48f7677383ff38155d2817b5d"},"Nexora-Windows-Update-0.9.8-to-0.9.20-x64.zip":{"size":3691337,"sha256":"f911e88da630850f731d179ebce0169e399d0edaec7063b9167cf283d96d869d"},"Nexora-Windows-Update-0.9.8-to-0.9.20-x86.zip":{"size":3691655,"sha256":"2fe2af9c08b03946a664136ccfd3d94a25088f13205e909bb49360bf6d519fb6"},"Nexora-Windows-Update-0.9.9-to-0.9.20-x64.zip":{"size":3691336,"sha256":"22c265008ecca9407ac7b0cdfc283f17bb0c740c1a397ac89530bf0bfeae458d"},"Nexora-Windows-Update-0.9.9-to-0.9.20-x86.zip":{"size":3691655,"sha256":"1b45cb5ec06ac0c85d000753385c644360353ad0d6271b181b95b990efaf7678"}};
async function verifiedSmallUpdate(url, item) {
  const output = new Uint8Array(item.size);
  const chunkSize = 512 * 1024;
  const count = Math.ceil(item.size / chunkSize);
  for (let batch = 0; batch < count; batch += 4) {
    await Promise.all(Array.from({length: Math.min(4, count - batch)}, async (_, i) => {
      const start = (batch + i) * chunkSize;
      const end = Math.min(item.size - 1, start + chunkSize - 1);
      for (let attempt = 0; attempt < 2; attempt++) {
        try {
          const response = await fetch(url, {headers: {'Range': `bytes=${start}-${end}`}, redirect: 'follow', signal: AbortSignal.timeout(20000)});
          if (response.status !== 206 || response.headers.get('Content-Range') !== `bytes ${start}-${end}/${item.size}`) throw new Error('Update range mismatch');
          const body = new Uint8Array(await response.arrayBuffer());
          if (body.length !== end - start + 1) throw new Error('Incomplete update range');
          output.set(body, start);
          return;
        } catch (error) { if (attempt === 1) throw error; }
      }
    }));
  }
  const hash = Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256', output)), b => b.toString(16).padStart(2, '0')).join('');
  if (hash !== item.sha256) throw new Error('Update digest mismatch');
  return output;
}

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
        const item = UPDATE_PACKAGES[match[1]];
        if (request.method === 'GET' && item && item.size <= 8 * 1024 * 1024 &&
            (!headers.has('Range') || headers.get('Range') === `bytes=0-${item.size - 1}`)) {
          try {
            const body = await verifiedSmallUpdate(upstreamUrl, item);
            const ranged = headers.has('Range');
            const result = protect(new Response(body, {status: ranged ? 206 : 200, headers: {
              'Content-Type': 'application/octet-stream', 'Content-Length': String(body.length),
              'Content-Disposition': 'attachment; filename="' + match[1] + '"',
              'Cache-Control': 'no-store', 'Accept-Ranges': 'bytes'
            }}));
            if (ranged) result.headers.set('Content-Range', `bytes 0-${item.size - 1}/${item.size}`);
            return result;
          } catch (_) { return protect(new Response('Update temporarily unavailable; please retry.', {status: 502, headers: {'Cache-Control': 'no-store'}})); }
        }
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
