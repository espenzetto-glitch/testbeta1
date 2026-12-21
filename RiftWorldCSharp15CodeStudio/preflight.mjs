// RiftWorld Preflight Analyzer v1
// Static checks only. This is not a replacement for the Roslyn/.NET build.

function locationAt(source, index) {
  let line = 1;
  let column = 1;
  for (let i = 0; i < index && i < source.length; i++) {
    if (source[i] === '\n') { line++; column = 1; }
    else column++;
  }
  return { line, column };
}

function makeDiagnostic(code, severity, message, source, index, path) {
  return { code, severity, message, path, ...locationAt(source, index) };
}

function scanDelimiters(source, path, diagnostics) {
  const stack = [];
  let i = 0;
  let line = 1;
  let column = 1;
  const advance = () => {
    const ch = source[i++];
    if (ch === '\n') { line++; column = 1; }
    else column++;
    return ch;
  };
  const add = (code, severity, message, atLine, atColumn) => {
    diagnostics.push({ code, severity, message, path, line: atLine, column: atColumn });
  };
  const countRun = (ch) => {
    let n = 0;
    while (source[i + n] === ch) n++;
    return n;
  };

  while (i < source.length) {
    const ch = source[i];
    const next = source[i + 1];

    if (ch === '/' && next === '/') {
      advance(); advance();
      while (i < source.length && source[i] !== '\n') advance();
      continue;
    }
    if (ch === '/' && next === '*') {
      const startLine = line, startColumn = column;
      advance(); advance();
      let closed = false;
      while (i < source.length) {
        if (source[i] === '*' && source[i + 1] === '/') {
          advance(); advance(); closed = true; break;
        }
        advance();
      }
      if (!closed) add('RWPF0003', 'error', 'Unterminated block comment.', startLine, startColumn);
      continue;
    }

    if (ch === '"') {
      const startLine = line, startColumn = column;
      const quoteCount = countRun('"');
      const rawString = quoteCount >= 3;
      const prefix = source.slice(Math.max(0, i - 2), i);
      const verbatim = !rawString && prefix.includes('@');
      if (rawString) {
        for (let n = 0; n < quoteCount; n++) advance();
        let closed = false;
        while (i < source.length) {
          if (source[i] === '"' && countRun('"') >= quoteCount) {
            for (let n = 0; n < quoteCount; n++) advance();
            closed = true;
            break;
          }
          advance();
        }
        if (!closed) add('RWPF0004', 'error', 'Unterminated raw string literal.', startLine, startColumn);
      } else {
        advance();
        let closed = false;
        while (i < source.length) {
          if (source[i] === '\n' && !verbatim) break;
          if (source[i] === '"') {
            if (verbatim && source[i + 1] === '"') { advance(); advance(); continue; }
            advance(); closed = true; break;
          }
          if (!verbatim && source[i] === '\\' && i + 1 < source.length) { advance(); advance(); continue; }
          advance();
        }
        if (!closed) add('RWPF0004', 'error', 'Unterminated string literal.', startLine, startColumn);
      }
      continue;
    }

    if (ch === "'") {
      const startLine = line, startColumn = column;
      advance();
      let closed = false;
      while (i < source.length && source[i] !== '\n') {
        if (source[i] === "'") { advance(); closed = true; break; }
        if (source[i] === '\\' && i + 1 < source.length) { advance(); advance(); continue; }
        advance();
      }
      if (!closed) add('RWPF0005', 'error', 'Unterminated character literal.', startLine, startColumn);
      continue;
    }

    if (ch === '{' || ch === '(' || ch === '[') {
      stack.push({ ch, line, column });
      advance();
      continue;
    }
    if (ch === '}' || ch === ')' || ch === ']') {
      const expected = ch === '}' ? '{' : ch === ')' ? '(' : '[';
      const top = stack[stack.length - 1];
      if (!top || top.ch !== expected) {
        add('RWPF0001', 'error', `Unmatched closing '${ch}'.`, line, column);
      } else stack.pop();
      advance();
      continue;
    }
    advance();
  }

  for (const item of stack) {
    const closing = item.ch === '{' ? '}' : item.ch === '(' ? ')' : ']';
    add('RWPF0002', 'error', `Opening '${item.ch}' is not closed; expected '${closing}'.`, item.line, item.column);
  }
}

export function analyzeCSharp(source, filePath = '(active file)') {
  const text = String(source ?? '');
  const diagnostics = [];
  scanDelimiters(text, filePath, diagnostics);

  const patterns = [
    { code: 'RWPF0101', severity: 'warning', regex: /\bthrow\s+new\s+NotImplementedException\s*\(/g, message: 'NotImplementedException will fail when this code path runs.' },
    { code: 'RWPF0102', severity: 'info', regex: /\b(TODO|FIXME|HACK|PLACEHOLDER)\b/gi, message: 'Development placeholder found; confirm it is intentional before integration.' },
    { code: 'RWPF0103', severity: 'warning', regex: /\basync\s+void\s+[A-Za-z_][A-Za-z0-9_]*/g, message: 'async void is difficult to observe and handle; use async Task unless this is an event handler.' },
    { code: 'RWPF0104', severity: 'warning', regex: /\.(?:Result\b|Wait\s*\()/g, message: 'Synchronous wait on an async operation can block execution; review for deadlock or reducer-thread blocking.' },
    { code: 'RWPF0105', severity: 'warning', regex: /\bcatch\s*(?:\([^)]*\))?\s*\{\s*\}/g, message: 'Empty catch block silently hides exceptions.' },
  ];

  for (const pattern of patterns) {
    pattern.regex.lastIndex = 0;
    let match;
    while ((match = pattern.regex.exec(text)) !== null) {
      const loc = locationAt(text, match.index);
      diagnostics.push({ code: pattern.code, severity: pattern.severity, message: pattern.message, path: filePath, ...loc });
      if (diagnostics.length >= 500) break;
      if (match[0].length === 0) pattern.regex.lastIndex++;
    }
  }

  diagnostics.sort((a, b) => a.line - b.line || a.column - b.column || a.code.localeCompare(b.code));
  return diagnostics;
}
