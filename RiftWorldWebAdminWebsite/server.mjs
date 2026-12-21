import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import { execFile } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const ROOT = path.dirname(fileURLToPath(import.meta.url));
const DIST = path.join(ROOT, 'dist');
const HOST = '127.0.0.1';
const PORT = 4174;
const ORIGIN = `http://${HOST}:${PORT}`;
const MAX_TOKEN_BYTES = 16 * 1024;

function tokenPaths() {
  const profile = (process.env.RIFTWORLD_PROFILE || 'default').trim() || 'default';
  const localAppData = process.env.LOCALAPPDATA || path.join(os.homedir(), 'AppData', 'Local');
  const appData = process.env.APPDATA || path.join(os.homedir(), 'AppData', 'Roaming');
  const primary = process.env.RIFTWORLD_TOKEN_PATH || (
    profile === 'default'
      ? (process.env.RIFTWORLD_ADMIN_TOKEN_PATH || path.join(localAppData, 'RiftWorld', 'spacetime-client-token.txt'))
      : path.join(appData, 'RiftWorld', `game-client-${profile}.token`)
  );
  const candidates = [primary];
  if (profile === 'default') candidates.push(path.join(appData, 'RiftWorld', 'game-client-default.token'));
  return { profile, primary, candidates: [...new Set(candidates)] };
}

function isMaincloudProfile() {
  const configured = process.env.RIFTWORLD_SERVER_URI || 'https://maincloud.spacetimedb.com';
  const database = process.env.RIFTWORLD_DATABASE || 'my-spacetime-app-xch90';
  if (database !== 'my-spacetime-app-xch90') return false;
  try {
    const endpoint = new URL(configured);
    return endpoint.hostname.toLowerCase() === 'maincloud.spacetimedb.com' &&
      (endpoint.protocol === 'https:' || endpoint.protocol === 'wss:');
  } catch {
    return false;
  }
}

function headers(contentType = 'application/json; charset=utf-8') {
  return {
    'Content-Type': contentType,
    'Cache-Control': 'no-store, max-age=0',
    'X-Content-Type-Options': 'nosniff',
    'Referrer-Policy': 'no-referrer',
    'Cross-Origin-Resource-Policy': 'same-origin',
    'Content-Security-Policy': "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self' wss://maincloud.spacetimedb.com https://maincloud.spacetimedb.com; object-src 'none'; base-uri 'none'; frame-ancestors 'none'",
  };
}

function sendJson(res, status, data) {
  res.writeHead(status, headers());
  res.end(JSON.stringify(data));
}

function requestIsSameOrigin(req) {
  const host = req.headers.host;
  const origin = req.headers.origin;
  return host === `${HOST}:${PORT}` && (!origin || origin === ORIGIN);
}

async function readRequestBody(req) {
  const chunks = [];
  let bytes = 0;
  for await (const chunk of req) {
    bytes += chunk.length;
    if (bytes > MAX_TOKEN_BYTES) throw new Error('Request body is too large.');
    chunks.push(chunk);
  }
  return Buffer.concat(chunks).toString('utf8');
}

const server = http.createServer(async (req, res) => {
  if (!requestIsSameOrigin(req)) {
    sendJson(res, 403, { ok: false, error: 'Local-only origin check failed.' });
    return;
  }

  const url = new URL(req.url || '/', ORIGIN);
  if (url.pathname === '/api/session' && req.method === 'GET') {
    if (!isMaincloudProfile()) {
      sendJson(res, 409, { ok: false, found: false, error: 'Game3D is not configured for the exact Maincloud server/database used by this website. No token was returned.' });
      return;
    }
    const { profile, candidates } = tokenPaths();
    for (const tokenPath of candidates) {
      try {
        const token = fs.readFileSync(tokenPath, 'utf8').trim();
        if (token) {
          sendJson(res, 200, { ok: true, found: true, profile, token });
          return;
        }
      } catch { /* Try the next existing Game3D token path. */ }
    }
    sendJson(res, 404, { ok: true, found: false, profile, error: 'No Maincloud Game3D token was found. Start Game3D with the default profile, connect to Maincloud once, then reload this page.' });
    return;
  }

  if (url.pathname === '/api/session' && req.method === 'POST') {
    if (!isMaincloudProfile()) {
      sendJson(res, 409, { ok: false, error: 'Refusing to write a token because Game3D is not configured for this exact Maincloud server/database.' });
      return;
    }
    try {
      const body = JSON.parse(await readRequestBody(req));
      const token = typeof body.token === 'string' ? body.token.trim() : '';
      if (!token || token.length > MAX_TOKEN_BYTES) {
        sendJson(res, 400, { ok: false, error: 'Invalid token payload.' });
        return;
      }
      const { primary } = tokenPaths();
      fs.mkdirSync(path.dirname(primary), { recursive: true });
      fs.writeFileSync(primary, token, { encoding: 'utf8', mode: 0o600 });
      sendJson(res, 200, { ok: true, saved: true });
    } catch (error) {
      sendJson(res, 400, { ok: false, error: error?.message || 'Could not save the refreshed token.' });
    }
    return;
  }

  if (req.method !== 'GET' && req.method !== 'HEAD') {
    sendJson(res, 405, { ok: false, error: 'Method not allowed.' });
    return;
  }

  let requested;
  try { requested = decodeURIComponent(url.pathname); }
  catch { sendJson(res, 400, { ok: false, error: 'Invalid path.' }); return; }
  if (requested === '/') requested = '/index.html';
  const absolute = path.resolve(DIST, `.${requested}`);
  if (!absolute.startsWith(DIST + path.sep) && absolute !== path.join(DIST, 'index.html')) {
    sendJson(res, 403, { ok: false, error: 'Path outside web root.' });
    return;
  }

  let file = absolute;
  if (!fs.existsSync(file) || !fs.statSync(file).isFile()) file = path.join(DIST, 'index.html');
  if (!fs.existsSync(file)) {
    sendJson(res, 503, { ok: false, error: 'Website is not built. Run Build-WebAdminStudio.ps1 first.' });
    return;
  }

  const ext = path.extname(file).toLowerCase();
  const contentTypes = {
    '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8',
    '.css': 'text/css; charset=utf-8', '.svg': 'image/svg+xml', '.json': 'application/json; charset=utf-8',
    '.png': 'image/png', '.ico': 'image/x-icon', '.woff2': 'font/woff2',
  };
  res.writeHead(200, headers(contentTypes[ext] || 'application/octet-stream'));
  if (req.method === 'HEAD') res.end();
  else fs.createReadStream(file).pipe(res);
});

server.listen(PORT, HOST, () => {
  console.log('RiftWorld Web Admin Studio');
  console.log(`Local address: ${ORIGIN}`);
  console.log('Maincloud database: my-spacetime-app-xch90');
  console.log('Token source: the existing local Game3D profile token (never printed).');
  console.log('This helper only binds to 127.0.0.1. Press Ctrl+C to stop.');

  // Open only after the local listener is ready, avoiding a browser-start race.
  if (process.platform === 'win32' && process.env.RIFTWORLD_WEB_ADMIN_OPEN_BROWSER === '1') {
    execFile('cmd.exe', ['/c', 'start', '', ORIGIN], { windowsHide: true }, () => {});
  }
});
