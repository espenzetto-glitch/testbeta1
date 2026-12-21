const state = { token: '', sections: [], section: 'overview', files: [], showAll: false, activePath: '', original: '', status: null, toastTimer: 0 };
const $ = id => document.getElementById(id);
const icons = {overview:'◫',players:'♟', 'world-rules':'⚙',abilities:'✧',plots:'⌂',gates:'⛨',economy:'¤',worldstream:'◎',dungeons:'⌘',world3d:'▧',audits:'≋',modules:'▦'};

async function api(url, options = {}) {
  const headers = new Headers(options.headers || {});
  if (options.method && options.method !== 'GET') {
    headers.set('Content-Type', 'application/json');
    headers.set('X-RiftWorld-Token', state.token);
  }
  const response = await fetch(url, { ...options, headers, cache: 'no-store' });
  const data = await response.json().catch(() => ({}));
  if (!response.ok) throw new Error(data.error || `Request failed (${response.status})`);
  return data;
}
function toast(message) {
  $('toast').textContent = message; $('toast').classList.add('show');
  clearTimeout(state.toastTimer); state.toastTimer = setTimeout(() => $('toast').classList.remove('show'), 3500);
}
function setOutput(text, mode = '') { const box = $('buildOutput'); box.textContent = text; box.className = `output-box ${mode}`; }
function renderSections() {
  $('sectionNav').replaceChildren();
  for (const item of state.sections) {
    const button = document.createElement('button'); button.className = `nav-item${item.id === state.section ? ' active' : ''}`;
    button.innerHTML = `<span class="nav-icon">${icons[item.id] || '•'}</span><span></span>`;
    button.lastElementChild.textContent = item.title;
    button.addEventListener('click', () => selectSection(item.id));
    $('sectionNav').append(button);
  }
}
async function selectSection(id) {
  state.section = id; state.showAll = false; state.activePath = ''; state.original = ''; $('pageTitle').textContent = state.sections.find(x => x.id === id)?.title || 'Code Studio';
  $('activeFile').textContent = 'No file selected'; $('fileMeta').textContent = 'Select a source file on the left.';
  $('codeEditor').value = ''; $('codeEditor').disabled = true; $('saveFile').disabled = true; updateDirty();
  renderSections(); await loadFiles();
}
async function loadFiles() {
  try {
    const data = await api(`/api/files?section=${encodeURIComponent(state.section)}${state.showAll ? '&all=1' : ''}`);
    state.files = state.showAll ? (data.all || []) : (data.matches || []);
    $('sectionDescription').textContent = data.section.purpose;
    $('fileSummary').textContent = state.showAll ? `Showing ${state.files.length} backend and draft C# files` : `${state.files.length} suggested file${state.files.length === 1 ? '' : 's'} · ${data.allCount} total C# files in workspace`;
    $('allFiles').textContent = state.showAll ? 'Show section suggestions' : 'Show all C# files';
    renderFiles();
  } catch (error) { $('fileList').innerHTML = `<div class="empty-list">${escapeHtml(error.message)}</div>`; }
}
function renderFiles() {
  const filter = $('fileSearch').value.trim().toLowerCase();
  const list = $('fileList'); list.replaceChildren();
  const visible = state.files.filter(x => x.path.toLowerCase().includes(filter));
  if (!visible.length) { const empty = document.createElement('div'); empty.className = 'empty-list'; empty.textContent = state.files.length ? 'No matching source files.' : 'No filename match for this section. Choose another section or use search after refreshing.'; list.append(empty); return; }
  for (const item of visible) {
    const button = document.createElement('button'); button.className = `file-entry${state.activePath === item.path ? ' active' : ''}`;
    const bullet = document.createElement('span'); bullet.className = 'file-bullet'; bullet.textContent = '●';
    const file = document.createElement('span'); file.className = 'file-path'; file.textContent = item.path.replace(/^(backend|drafts)\//, ''); file.title = item.path;
    const area = document.createElement('span'); area.className = 'area-tag'; area.textContent = item.area;
    button.append(bullet, file, area); button.addEventListener('click', () => openFile(item.path)); list.append(button);
  }
}
async function openFile(filePath) {
  try {
    const data = await api(`/api/file?path=${encodeURIComponent(filePath)}`);
    state.activePath = data.path; state.original = data.content; $('activeFile').textContent = data.path;
    $('fileMeta').textContent = `${data.area.toUpperCase()} · ${data.bytes.toLocaleString()} bytes · UTF-8`;
    $('codeEditor').value = data.content; $('codeEditor').disabled = false; $('saveFile').disabled = false;
    renderFiles(); updateDirty(); updateLineNumbers(); $('codeEditor').focus();
  } catch (error) { toast(error.message); }
}
function updateDirty() {
  const dirty = state.activePath && $('codeEditor').value !== state.original;
  $('dirtyState').textContent = dirty ? 'Unsaved changes' : 'No changes'; $('dirtyState').classList.toggle('dirty', !!dirty);
  $('saveFile').disabled = !state.activePath || !dirty;
}
function updateLineNumbers() {
  const count = Math.max(1, $('codeEditor').value.split('\n').length);
  $('lineNumbers').textContent = Array.from({length: count}, (_, i) => i + 1).join('\n');
  $('lineNumbers').scrollTop = $('codeEditor').scrollTop;
}
async function saveFile() {
  if (!state.activePath) return;
  try {
    const result = await api('/api/save', { method: 'POST', body: JSON.stringify({ path: state.activePath, content: $('codeEditor').value }) });
    state.original = $('codeEditor').value; updateDirty();
    $('fileMeta').textContent = `${state.activePath.startsWith('drafts/') ? 'DRAFT' : 'BACKEND'} · ${result.bytes.toLocaleString()} bytes · backup created`;
    toast(`Saved. Backup: ${result.backup}`);
  } catch (error) { toast(error.message); }
}
async function refreshStatus() {
  try {
    state.status = await api('/api/status');
    $('backendStatus').textContent = state.status.projectExists ? 'Project found' : 'Project not found';
    $('dotnetVersion').textContent = state.status.dotnetVersion;
    $('databaseName').textContent = state.status.database;
    $('buildStatus').textContent = state.status.lastBuildSucceeded ? `Success · ${new Date(state.status.lastBuildAt).toLocaleTimeString()}` : 'Not built';
    $('connectionChip').textContent = state.status.projectExists ? 'Backend detected' : 'Backend missing';
    $('connectionChip').classList.toggle('subdued', !state.status.projectExists);
    $('publishBackend').disabled = !state.status.lastBuildSucceeded || state.status.publishInProgress;
  } catch (error) { $('backendStatus').textContent = error.message; $('connectionChip').textContent = 'Backend unavailable'; }
}
// RIFTWORLD_PREFLIGHT_UI_V1
function renderPreflight(result) {
  const summary = $('preflightSummary');
  const list = $('preflightDiagnostics');
  list.replaceChildren();
  const errors = result.totals?.error || 0;
  const warnings = result.totals?.warning || 0;
  const info = result.totals?.info || 0;
  summary.className = `preflight-summary ${errors ? 'has-errors' : warnings ? 'has-warnings' : 'is-clean'}`;
  summary.textContent = `${result.filesScanned} file(s) scanned · ${errors} error(s) · ${warnings} warning(s) · ${info} note(s)${result.skippedFiles ? ` · ${result.skippedFiles} file(s) skipped` : ''}${result.truncated ? ' · scan limit reached' : ''}`;

  if (result.activeDraftExcluded) {
    const note = document.createElement('div');
    note.className = 'preflight-note';
    note.textContent = 'The selected file is a draft, so it was not included in the backend-wide scan. Choose Active file to scan that draft.';
    list.append(note);
  }

  if (!result.diagnostics?.length) {
    const clean = document.createElement('div');
    clean.className = 'preflight-empty';
    clean.textContent = errors || warnings ? 'Diagnostics were truncated by the display limit.' : 'No common static issues were detected. Continue with a real backend build.';
    list.append(clean);
  } else {
    for (const item of result.diagnostics) {
      const row = document.createElement('article');
      row.className = `preflight-diagnostic ${item.severity}`;
      const top = document.createElement('div'); top.className = 'preflight-diagnostic-top';
      const badge = document.createElement('span'); badge.className = `preflight-severity ${item.severity}`; badge.textContent = item.severity.toUpperCase();
      const code = document.createElement('code'); code.textContent = item.code;
      const location = document.createElement('span'); location.className = 'preflight-location'; location.textContent = `${item.path}:${item.line}:${item.column}`;
      top.append(badge, code, location);
      const message = document.createElement('p'); message.textContent = item.message;
      row.append(top, message); list.append(row);
    }
  }

  const disclaimer = document.createElement('div');
  disclaimer.className = 'preflight-note';
  disclaimer.textContent = result.message || 'Static checks are not a substitute for a compiler build.';
  list.append(disclaimer);
}

async function runPreflight() {
  const scope = $('preflightScope').value;
  if (scope === 'active' && !state.activePath) { toast('Open a C# file or draft before scanning the active file.'); return; }
  const button = $('runPreflight');
  button.disabled = true;
  button.textContent = 'Scanning…';
  $('preflightSummary').className = 'preflight-summary';
  $('preflightSummary').textContent = 'Checking C# source…';
  $('preflightDiagnostics').replaceChildren();
  try {
    const body = { scope };
    if (state.activePath) {
      body.path = state.activePath;
      body.content = $('codeEditor').value;
    }
    const result = await api('/api/preflight', { method: 'POST', body: JSON.stringify(body) });
    renderPreflight(result);
    toast(`Preflight complete: ${result.totals.error} error(s), ${result.totals.warning} warning(s).`);
  } catch (error) {
    $('preflightSummary').className = 'preflight-summary has-errors';
    $('preflightSummary').textContent = error.message;
    toast('Preflight scan failed.');
  } finally {
    button.disabled = false;
    button.textContent = 'Run preflight';
  }
}
async function buildBackend() {
  if (state.activePath?.startsWith('backend/') && $('codeEditor').value !== state.original) {
    toast('Save the active backend file before building. The build can only compile saved source files.');
    return;
  }
  const preflightButton = $('buildBackend');
  preflightButton.disabled = true;
  setOutput('Running pre-build static checks…');
  try {
    const body = { scope: 'backend' };
    if (state.activePath) { body.path = state.activePath; body.content = $('codeEditor').value; }
    const preflight = await api('/api/preflight', { method: 'POST', body: JSON.stringify(body) });
    renderPreflight(preflight);
    if ((preflight.totals?.error || 0) > 0) {
      setOutput(`Build blocked by preflight: ${preflight.totals.error} error(s) found. Review the diagnostics above and fix them before building.`, 'error');
      toast('Build blocked: preflight errors must be fixed first.');
      return;
    }
    const warnings = preflight.totals?.warning || 0;
    if (warnings > 0 && !window.confirm(`Preflight found ${warnings} warning(s). Review them before continuing. Build anyway?`)) {
      setOutput('Build cancelled after preflight warnings. No compiler build was started.');
      return;
    }
  } catch (error) {
    setOutput(`Preflight could not complete. Build cancelled.
${error.message}`, 'error');
    toast('Preflight failed; build was not started.');
    return;
  } finally {
    preflightButton.disabled = false;
  }
  $('buildBackend').disabled = true; $('publishBackend').disabled = true; setOutput('Building StdbModule.csproj…\nThis may take a few minutes.');
  try {
    const result = await api('/api/build', { method: 'POST', body: '{}' });
    setOutput(result.output || 'Build completed with no console output.', 'success');
    toast('Backend build succeeded.');
  } catch (error) { setOutput(error.message, 'error'); toast('Backend build failed.'); }
  finally { $('buildBackend').disabled = false; await refreshStatus(); }
}
async function createDraft() {
  const name = $('draftName').value.trim();
  try {
    const result = await api('/api/create-draft', { method: 'POST', body: JSON.stringify({ name }) });
    $('draftDialog').close(); $('fileSearch').value = ''; state.showAll = true; await loadFiles(); await openFile(result.path); toast('Draft created outside the backend build.');
  } catch (error) { toast(error.message); }
}
async function publishBackend() {
  const db = state.status?.database || '';
  const expected = `PUBLISH ${db}`;
  if ($('publishConfirm').value.trim() !== expected) { toast('Confirmation text does not match. Publishing cancelled.'); return; }
  $('confirmPublish').disabled = true; setOutput('Publishing to existing Maincloud database…\nThe CLI may take several minutes.'); $('publishDialog').close();
  try {
    const result = await api('/api/publish', { method: 'POST', body: JSON.stringify({ database: db, confirmation: expected }) });
    setOutput(result.output || 'Publish completed.', 'success'); toast('Maincloud publish completed.');
  } catch (error) { setOutput(error.message, 'error'); toast('Publish did not complete.'); }
  finally { $('confirmPublish').disabled = false; await refreshStatus(); }
}
function escapeHtml(value) { return String(value).replace(/[&<>"']/g, ch => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[ch])); }

$('fileSearch').addEventListener('input', renderFiles);
$('refreshFiles').addEventListener('click', loadFiles);
$('allFiles').addEventListener('click', async () => { state.showAll = !state.showAll; await loadFiles(); });
$('saveFile').addEventListener('click', saveFile);
$('runPreflight').addEventListener('click', runPreflight);
$('buildBackend').addEventListener('click', buildBackend);
$('newDraft').addEventListener('click', () => $('draftDialog').showModal());
$('createDraft').addEventListener('click', event => { event.preventDefault(); createDraft(); });
$('publishBackend').addEventListener('click', () => {
  if (!state.status?.lastBuildSucceeded) return;
  $('publishDb').value = state.status.database; $('publishConfirm').value = ''; $('publishDialog').showModal();
});
$('confirmPublish').addEventListener('click', event => { event.preventDefault(); publishBackend(); });
$('codeEditor').addEventListener('input', () => { updateDirty(); updateLineNumbers(); });
$('codeEditor').addEventListener('scroll', updateLineNumbers);
$('codeEditor').addEventListener('keydown', event => {
  if (event.key === 'Tab') {
    event.preventDefault(); const start = event.target.selectionStart; const end = event.target.selectionEnd;
    event.target.setRangeText('    ', start, end, 'end'); updateDirty(); updateLineNumbers();
  }
  if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 's') { event.preventDefault(); saveFile(); }
});
window.addEventListener('beforeunload', event => { if (state.activePath && $('codeEditor').value !== state.original) { event.preventDefault(); event.returnValue = ''; } });

(async function init() {
  try {
    const session = await api('/api/session'); state.token = session.token;
    state.sections = await api('/api/sections'); renderSections();
    await refreshStatus(); await selectSection('overview');
  } catch (error) { setOutput(error.message, 'error'); toast(error.message); }
})();
