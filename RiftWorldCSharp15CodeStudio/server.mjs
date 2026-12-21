import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import crypto from 'node:crypto';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { analyzeCSharp } from './preflight.mjs';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const CONFIG_PATH = path.join(HERE, 'config', 'settings.json');
const CONFIG = JSON.parse(fs.readFileSync(CONFIG_PATH, 'utf8'));
const BACKEND_ROOT = path.resolve(process.env.RIFTWORLD_BACKEND_ROOT || CONFIG.backendRoot);
const DATABASE = CONFIG.database;
const PORT = Number(process.env.RIFTWORLD_CODE_STUDIO_PORT || CONFIG.port || 4175);
const HOST = '127.0.0.1';
const SESSION_TOKEN = crypto.randomBytes(32).toString('hex');
const DRAFT_ROOT = path.join(HERE, 'drafts');
const BACKUP_ROOT = path.join(os.homedir(), 'AppData', 'Local', 'RiftWorldCodeStudio', 'Backups');
const MAX_BODY = 2 * 1024 * 1024;
let buildInProgress = false;
let publishInProgress = false;
let lastBuildSucceeded = false;
let lastBuildAt = null;

const SECTION_DEFS = [
  { id: 'overview', title: 'Overview', keywords: ['admin', 'health', 'status', 'module', 'audit'], purpose: 'Backend diagnostics, module health and cross-system status.' },
  { id: 'players', title: 'Players & Characters', keywords: ['player', 'character', 'experience', 'xp', 'gold', 'inventory'], purpose: 'Character lifecycle, player state, persistence, XP and inventory.' },
  { id: 'world-rules', title: 'World Rules', keywords: ['worldrule', 'world_rule', 'rule', 'world'], purpose: 'World conditions, rule evaluation and shared world configuration.' },
  { id: 'abilities', title: 'Abilities', keywords: ['ability', 'spell', 'skill', 'cooldown', 'effect'], purpose: 'Ability definitions, targeting, cooldowns and server-side effects.' },
  { id: 'plots', title: 'Plots & Ownership', keywords: ['plot', 'owner', 'ownership', 'presence'], purpose: 'Plot ownership, permissions, plot state and owner interactions.' },
  { id: 'gates', title: 'Gate & Admission', keywords: ['gate', 'admission', 'access', 'permission', 'occupant'], purpose: 'Gate admission decisions, access rules, keys and owner overrides.' },
  { id: 'economy', title: 'Town Economy', keywords: ['town', 'economy', 'trade', 'shop', 'price', 'gold'], purpose: 'Trading, prices, transactions, shops and economy rules.' },
  { id: 'worldstream', title: 'WorldStream', keywords: ['worldstream', 'world_stream', 'chunk', 'stream'], purpose: 'World chunk streaming, synchronization and stream persistence.' },
  { id: 'dungeons', title: 'Dungeons', keywords: ['dungeon', 'encounter', 'boss', 'instance'], purpose: 'Dungeon instances, encounters, progression and rewards.' },
  { id: 'world3d', title: 'World3D Cloud', keywords: ['cloudscene', 'cloud_scene', 'world3d', 'scene', 'layout'], purpose: 'Cloud scene storage, revisions, chunk uploads and scene access.' },
  { id: 'audits', title: 'Activity & Audits', keywords: ['audit', 'activity', 'event', 'log'], purpose: 'Audit records, activity history and event processing.' },
  { id: 'modules', title: 'Module Manager', keywords: ['module', 'reducer', 'table', 'stdb', 'union'], purpose: 'Shared module code, reducers, tables, union types and backend composition.' },
];

const MIME = new Map([
  ['.html', 'text/html; charset=utf-8'], ['.css', 'text/css; charset=utf-8'],
  ['.js', 'text/javascript; charset=utf-8'], ['.json', 'application/json; charset=utf-8'],
  ['.svg', 'image/svg+xml'],
]);

function send(res, status, value) {
  const data = Buffer.from(JSON.stringify(value));
  res.writeHead(status, {
    'Content-Type': 'application/json; charset=utf-8',
    'Content-Length': data.length,
    'Cache-Control': 'no-store',
    'X-Content-Type-Options': 'nosniff',
    'Referrer-Policy': 'no-referrer',
  });
  res.end(data);
}

function safePath(root, relative) {
  if (typeof relative !== 'string' || !relative || relative.includes('\0')) throw new Error('Invalid file path.');
  const normalized = relative.replaceAll('\\', '/');
  if (normalized.startsWith('/') || /^[a-zA-Z]:/.test(normalized)) throw new Error('Absolute paths are not allowed.');
  const result = path.resolve(root, normalized);
  const rel = path.relative(root, result);
  if (rel.startsWith('..') || path.isAbsolute(rel)) throw new Error('Path is outside the allowed workspace.');
  if (path.extname(result).toLowerCase() !== '.cs') throw new Error('Only C# .cs files can be opened or saved in this editor.');
  return result;
}

function getLocation(rel) {
  if (typeof rel !== 'string') throw new Error('A file path is required.');
  if (rel.startsWith('drafts/')) return { root: DRAFT_ROOT, rel: rel.slice('drafts/'.length), area: 'drafts' };
  if (rel.startsWith('backend/')) return { root: BACKEND_ROOT, rel: rel.slice('backend/'.length), area: 'backend' };
  throw new Error('Unknown file workspace.');
}

function assertLocalRequest(req, requireToken = true) {
  const allowedHosts = new Set([`127.0.0.1:${PORT}`, `localhost:${PORT}`]);
  if (!allowedHosts.has(req.headers.host)) throw new Error('Request host is not allowed.');
  const origin = req.headers.origin;
  if (origin && origin !== `http://127.0.0.1:${PORT}` && origin !== `http://localhost:${PORT}`) throw new Error('Cross-origin request blocked.');
  if (requireToken && req.headers['x-riftworld-token'] !== SESSION_TOKEN) throw new Error('Local session token missing or invalid. Refresh the page and try again.');
}

async function readBody(req) {
  const chunks = [];
  let total = 0;
  for await (const chunk of req) {
    total += chunk.length;
    if (total > MAX_BODY) throw new Error('Request body is too large.');
    chunks.push(chunk);
  }
  return JSON.parse(Buffer.concat(chunks).toString('utf8') || '{}');
}

function shouldSkipDirectory(name) {
  return ['.git', '.vs', 'bin', 'obj', 'node_modules', '_backups', 'backups', 'Backups', 'TestResults'].includes(name);
}

function walkCsFiles(root, prefix = '') {
  if (!fs.existsSync(root)) return [];
  let entries;
  try { entries = fs.readdirSync(root, { withFileTypes: true }); } catch { return []; }
  const found = [];
  for (const entry of entries) {
    if (entry.name.startsWith('.')) continue;
    const rel = prefix ? `${prefix}/${entry.name}` : entry.name;
    const full = path.join(root, entry.name);
    if (entry.isDirectory()) {
      if (!shouldSkipDirectory(entry.name)) found.push(...walkCsFiles(full, rel));
    } else if (entry.isFile() && entry.name.toLowerCase().endsWith('.cs')) {
      found.push(rel.replaceAll('\\', '/'));
    }
    if (found.length >= 3000) break;
  }
  return found;
}

function sectionFiles(sectionId) {
  const section = SECTION_DEFS.find(x => x.id === sectionId) || SECTION_DEFS[0];
  const backend = walkCsFiles(BACKEND_ROOT).map(p => ({ path: `backend/${p}`, area: 'backend' }));
  const drafts = walkCsFiles(DRAFT_ROOT).map(p => ({ path: `drafts/${p}`, area: 'drafts' }));
  const all = [...backend, ...drafts].sort((a, b) => a.path.localeCompare(b.path));
  const scored = all.map(file => {
    const base = path.basename(file.path).toLowerCase();
    const score = section.keywords.reduce((n, key) => n + (base.includes(key.toLowerCase()) ? 2 : 0), 0);
    return { ...file, score };
  }).filter(x => x.score > 0).sort((a, b) => b.score - a.score || a.path.localeCompare(b.path));
  return { section, matches: scored.slice(0, 250), all: all.slice(0, 3000), allCount: all.length };
}

function createBackup(target, relative) {
  const stamp = new Date().toISOString().replace(/[:.]/g, '-');
  const backupPath = path.join(BACKUP_ROOT, stamp, relative.replaceAll('/', path.sep));
  fs.mkdirSync(path.dirname(backupPath), { recursive: true });
  fs.copyFileSync(target, backupPath);
  return backupPath;
}

function runProcess(command, args, cwd, timeoutMs = 300000, onChunk = null) {
  return new Promise((resolve) => {
    let output = '';
    let settled = false;
    let child;
    try {
      child = spawn(command, args, { cwd, windowsHide: true, shell: false, stdio: ['pipe', 'pipe', 'pipe'] });
    } catch (error) {
      resolve({ code: -1, output: String(error) });
      return;
    }
    const finish = (code) => {
      if (settled) return;
      settled = true;
      clearTimeout(timer);
      resolve({ code: Number.isInteger(code) ? code : -1, output: output.slice(-60000) });
    };
    const collect = (chunk) => {
      const value = chunk.toString();
      output += value;
      if (output.length > 100000) output = output.slice(-100000);
      if (onChunk) onChunk(value, child);
    };
    child.stdout.on('data', collect);
    child.stderr.on('data', collect);
    child.on('error', error => { output += `\n${error.message}`; finish(-1); });
    child.on('close', finish);
    const timer = setTimeout(() => {
      output += '\nProcess timed out and was terminated.';
      child.kill('SIGTERM');
      setTimeout(() => child.kill('SIGKILL'), 2500).unref();
      finish(-1);
    }, timeoutMs);
  });
}

async function handleApi(req, res, url) {
  if (req.method === 'GET' && url.pathname === '/api/session') {
    assertLocalRequest(req, false);
    return send(res, 200, { token: SESSION_TOKEN });
  }

  assertLocalRequest(req, req.method !== 'GET');

  if (req.method === 'GET' && url.pathname === '/api/status') {
    const project = path.join(BACKEND_ROOT, 'StdbModule.csproj');
    const dotnet = await runProcess(process.platform === 'win32' ? 'dotnet.exe' : 'dotnet', ['--version'], BACKEND_ROOT, 10000);
    const cli = await runProcess(process.platform === 'win32' ? 'spacetime.exe' : 'spacetime', ['--version'], BACKEND_ROOT, 10000);
    return send(res, 200, {
      backendRoot: BACKEND_ROOT,
      projectExists: fs.existsSync(project),
      database: DATABASE,
      dotnetVersion: dotnet.output.trim().split(/\r?\n/).slice(-1)[0] || 'Not found',
      spacetimeCli: cli.code === 0 ? 'Available' : 'Not detected in PATH',
      lastBuildSucceeded,
      lastBuildAt,
      buildInProgress,
      publishInProgress,
    });
  }

  if (req.method === 'GET' && url.pathname === '/api/sections') return send(res, 200, SECTION_DEFS);

  if (req.method === 'GET' && url.pathname === '/api/files') {
    const result = sectionFiles(url.searchParams.get('section') || 'overview');
    return send(res, 200, result);
  }

  if (req.method === 'GET' && url.pathname === '/api/file') {
    const loc = getLocation(url.searchParams.get('path'));
    const target = safePath(loc.root, loc.rel);
    if (!fs.existsSync(target) || !fs.statSync(target).isFile()) return send(res, 404, { error: 'File not found.' });
    const content = fs.readFileSync(target, 'utf8');
    return send(res, 200, { path: `${loc.area}/${loc.rel.replaceAll('\\', '/')}`, content, bytes: Buffer.byteLength(content), area: loc.area });
  }

  if (req.method === 'POST' && url.pathname === '/api/save') {
    const body = await readBody(req);
    const loc = getLocation(body.path);
    const target = safePath(loc.root, loc.rel);
    if (typeof body.content !== 'string') return send(res, 400, { error: 'File content must be text.' });
    if (Buffer.byteLength(body.content, 'utf8') > MAX_BODY) return send(res, 413, { error: 'Source file is too large.' });
    if (!fs.existsSync(target)) return send(res, 404, { error: 'File does not exist. Use New Draft to create draft files.' });
    const backup = createBackup(target, `${loc.area}/${loc.rel}`);
    const temp = `${target}.riftworld-tmp`;
    fs.writeFileSync(temp, body.content, 'utf8');
    fs.renameSync(temp, target);
    return send(res, 200, { saved: true, backup, path: body.path, bytes: Buffer.byteLength(body.content) });
  }

  if (req.method === 'POST' && url.pathname === '/api/create-draft') {
    const body = await readBody(req);
    const name = String(body.name || '').trim();
    if (!/^[A-Za-z0-9._-]+\.cs$/.test(name)) return send(res, 400, { error: 'Draft name must be a simple .cs filename.' });
    const target = path.join(DRAFT_ROOT, name);
    if (fs.existsSync(target)) return send(res, 409, { error: 'A draft with this name already exists.' });
    fs.mkdirSync(DRAFT_ROOT, { recursive: true });
    const template = `// RiftWorld C# 15 draft\n// This file is stored outside the backend build until you deliberately move it.\n// Copy the namespace, partial type and union conventions from the existing backend.\n\n`;
    fs.writeFileSync(target, template, 'utf8');
    return send(res, 201, { created: true, path: `drafts/${name}`, content: template });
  }

  // RIFTWORLD_PREFLIGHT_ANALYZER_V1
  if (req.method === 'POST' && url.pathname === '/api/preflight') {
    const body = await readBody(req);
    const scope = body.scope === 'backend' ? 'backend' : 'active';
    const diagnostics = [];
    const totals = { error: 0, warning: 0, info: 0 };
    let filesScanned = 0;
    let bytesScanned = 0;
    let skippedFiles = 0;
    let truncated = false;
    const MAX_FILE_BYTES = 2 * 1024 * 1024;
    const MAX_TOTAL_BYTES = 80 * 1024 * 1024;
    const MAX_DIAGNOSTICS = 1000;

    const addDiagnostics = (items) => {
      for (const item of items) {
        if (totals[item.severity] !== undefined) totals[item.severity]++;
        if (diagnostics.length < MAX_DIAGNOSTICS) diagnostics.push(item);
        else truncated = true;
      }
    };

    if (scope === 'active') {
      const loc = getLocation(body.path);
      const target = safePath(loc.root, loc.rel);
      if (!fs.existsSync(target) || !fs.statSync(target).isFile()) return send(res, 404, { error: 'Active source file not found.' });
      const source = typeof body.content === 'string' ? body.content : fs.readFileSync(target, 'utf8');
      if (Buffer.byteLength(source, 'utf8') > MAX_FILE_BYTES) return send(res, 413, { error: 'Active source file exceeds the 2 MiB preflight limit.' });
      filesScanned = 1;
      bytesScanned = Buffer.byteLength(source, 'utf8');
      addDiagnostics(analyzeCSharp(source, `${loc.area}/${loc.rel.replaceAll('\\', '/')}`));
    } else {
      const allFiles = walkCsFiles(BACKEND_ROOT);
      const overridePath = typeof body.path === 'string' && body.path.startsWith('backend/') ? body.path : '';
      let overrideContent = typeof body.content === 'string' ? body.content : null;
      if (overrideContent !== null && Buffer.byteLength(overrideContent, 'utf8') > MAX_FILE_BYTES) {
        return send(res, 413, { error: 'Unsaved active source file exceeds the 2 MiB preflight limit.' });
      }
      for (const relative of allFiles) {
        if (filesScanned >= 3000 || bytesScanned >= MAX_TOTAL_BYTES) { truncated = true; break; }
        const target = safePath(BACKEND_ROOT, relative);
        let source;
        const publicPath = `backend/${relative}`;
        if (overridePath === publicPath && overrideContent !== null) {
          source = overrideContent;
          overrideContent = null;
        } else {
          try {
            const stat = fs.statSync(target);
            if (stat.size > MAX_FILE_BYTES) { skippedFiles++; continue; }
            source = fs.readFileSync(target, 'utf8');
          } catch {
            skippedFiles++;
            continue;
          }
        }
        const size = Buffer.byteLength(source, 'utf8');
        if (bytesScanned + size > MAX_TOTAL_BYTES) { truncated = true; break; }
        bytesScanned += size;
        filesScanned++;
        addDiagnostics(analyzeCSharp(source, publicPath));
      }
    }

    const activeDraftExcluded = scope === 'backend' && typeof body.path === 'string' && body.path.startsWith('drafts/');
    return send(res, 200, {
      scope, filesScanned, bytesScanned, skippedFiles, truncated,
      activeDraftExcluded,
      diagnostics, totals,
      staticOnly: true,
      message: 'Static preflight checks are heuristic. A successful scan does not replace dotnet build or guarantee that all compiler/runtime errors are absent.'
    });
  }
  if (req.method === 'POST' && url.pathname === '/api/build') {
    if (buildInProgress || publishInProgress) return send(res, 409, { error: 'A build or publish is already running.' });
    const project = path.join(BACKEND_ROOT, 'StdbModule.csproj');
    if (!fs.existsSync(project)) return send(res, 400, { error: `Backend project not found: ${project}` });
    buildInProgress = true;
    lastBuildSucceeded = false;
    const result = await runProcess(process.platform === 'win32' ? 'dotnet.exe' : 'dotnet', ['build', 'StdbModule.csproj', '-c', 'Release'], BACKEND_ROOT, 360000);
    buildInProgress = false;
    lastBuildSucceeded = result.code === 0;
    lastBuildAt = new Date().toISOString();
    return send(res, result.code === 0 ? 200 : 500, { success: result.code === 0, exitCode: result.code, output: result.output, buildAt: lastBuildAt });
  }

  if (req.method === 'POST' && url.pathname === '/api/publish') {
    const body = await readBody(req);
    if (body.database !== DATABASE || body.confirmation !== `PUBLISH ${DATABASE}`) return send(res, 400, { error: `Type PUBLISH ${DATABASE} and confirm the exact database name.` });
    if (!lastBuildSucceeded) return send(res, 409, { error: 'A successful Code Studio build is required before publishing.' });
    if (buildInProgress || publishInProgress) return send(res, 409, { error: 'A build or publish is already running.' });
    const wasm = path.join(BACKEND_ROOT, 'bin', 'Release', 'net10.0', 'wasi-wasm', 'publish', 'StdbModule.wasm');
    if (!fs.existsSync(wasm)) return send(res, 400, { error: `Expected WASM not found: ${wasm}` });
    const buffer = fs.readFileSync(wasm);
    if (buffer.length < 1024 * 1024 || buffer.subarray(0, 4).toString('hex') !== '0061736d') return send(res, 400, { error: 'The generated WASM failed size or magic-byte validation. Publish cancelled.' });
    publishInProgress = true;
    const args = ['publish', DATABASE, '--server', 'maincloud', '--bin-path', wasm, '--delete-data=never', '--no-config'];
    const result = await runProcess(process.platform === 'win32' ? 'spacetime.exe' : 'spacetime', args, BACKEND_ROOT, 360000, (chunk, child) => {
      if (/\[y\/N\]|\[Y\/n\]|\(y\/n\)|\(Y\/N\)/.test(chunk)) child.stdin.write('y\n');
    });
    publishInProgress = false;
    return send(res, result.code === 0 ? 200 : 500, { success: result.code === 0, exitCode: result.code, output: result.output, database: DATABASE, wasmBytes: buffer.length });
  }

  return send(res, 404, { error: 'Unknown API endpoint.' });
}

const server = http.createServer(async (req, res) => {
  try {
    const url = new URL(req.url, `http://${HOST}:${PORT}`);
    if (url.pathname.startsWith('/api/')) return await handleApi(req, res, url);
    if (req.method !== 'GET' && req.method !== 'HEAD') return send(res, 405, { error: 'Method not allowed.' });
    const pathname = decodeURIComponent(url.pathname === '/' ? '/index.html' : url.pathname);
    const target = path.resolve(HERE, 'web', `.${pathname}`);
    const relative = path.relative(path.join(HERE, 'web'), target);
    if (relative.startsWith('..') || path.isAbsolute(relative)) return send(res, 403, { error: 'Forbidden.' });
    if (!fs.existsSync(target) || !fs.statSync(target).isFile()) return send(res, 404, { error: 'Not found.' });
    const ext = path.extname(target).toLowerCase();
    const body = fs.readFileSync(target);
    res.writeHead(200, {
      'Content-Type': MIME.get(ext) || 'application/octet-stream',
      'Content-Length': body.length,
      'Cache-Control': 'no-store',
      'X-Content-Type-Options': 'nosniff',
      'Referrer-Policy': 'no-referrer',
      'Content-Security-Policy': "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'",
    });
    res.end(req.method === 'HEAD' ? undefined : body);
  } catch (error) {
    const message = error?.message || String(error);
    send(res, 400, { error: message });
  }
});

server.listen(PORT, HOST, () => {
  console.log('RiftWorld C# 15 Code Studio is running.');
  console.log(`URL: http://${HOST}:${PORT}`);
  console.log(`Backend: ${BACKEND_ROOT}`);
  console.log(`Database target: ${DATABASE}`);
  console.log('Local-only listener; no remote network binding.');
});

for (const signal of ['SIGINT', 'SIGTERM']) {
  process.on(signal, () => server.close(() => process.exit(0)));
}
