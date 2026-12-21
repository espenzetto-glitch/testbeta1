// RIFTWORLD_RUNTIME_DIAGNOSTICS_V1
// Additive diagnostics only: does not change connection/authentication behaviour.
import './riftworld-runtime-diagnostics.css';

type DiagnosticReport = { title: string; detail: string; time: string };

let lastReport = '';

function valueToText(value: unknown): string {
  if (value instanceof Error) {
    return `${value.name}: ${value.message}${value.stack ? `\n\n${value.stack}` : ''}`;
  }
  if (typeof value === 'string') return value;
  try {
    return JSON.stringify(value, null, 2) ?? String(value);
  } catch {
    return String(value);
  }
}

function renderReport(report: DiagnosticReport): void {
  lastReport = `${report.title}\nTime: ${report.time}\n\n${report.detail}`;
  let panel = document.getElementById('riftworld-runtime-diagnostics-panel');
  if (!panel) {
    panel = document.createElement('section');
    panel.id = 'riftworld-runtime-diagnostics-panel';
    panel.className = 'riftworld-runtime-diagnostics';

    const heading = document.createElement('div');
    heading.className = 'riftworld-runtime-diagnostics__heading';
    heading.textContent = 'RiftWorld Admin Studio â€” runtime error';

    const actions = document.createElement('div');
    actions.className = 'riftworld-runtime-diagnostics__actions';

    const copyButton = document.createElement('button');
    copyButton.type = 'button';
    copyButton.textContent = 'Copy error report';
    copyButton.addEventListener('click', () => {
      const text = lastReport;
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).then(
          () => { copyButton.textContent = 'Copied'; },
          () => { copyButton.textContent = 'Copy failed â€” select the report below'; }
        );
      } else {
        copyButton.textContent = 'Clipboard unavailable â€” select the report below';
      }
    });

    const closeButton = document.createElement('button');
    closeButton.type = 'button';
    closeButton.className = 'riftworld-runtime-diagnostics__close';
    closeButton.textContent = 'Dismiss';
    closeButton.addEventListener('click', () => panel?.remove());

    actions.append(copyButton, closeButton);
    const explanation = document.createElement('p');
    explanation.className = 'riftworld-runtime-diagnostics__explanation';
    explanation.textContent = 'The page reported an error after an action. Copy this report and send it back so the failing integration can be fixed.';

    const details = document.createElement('pre');
    details.id = 'riftworld-runtime-diagnostics-report';
    details.className = 'riftworld-runtime-diagnostics__report';

    panel.append(heading, actions, explanation, details);
    (document.body || document.documentElement).appendChild(panel);
  }

  const reportElement = document.getElementById('riftworld-runtime-diagnostics-report');
  if (reportElement) reportElement.textContent = lastReport;
}

function report(title: string, detail: string): void {
  const normalized = `${title}\n${detail}`;
  if (normalized === lastReport) return;
  renderReport({ title, detail, time: new Date().toLocaleString() });
}

window.addEventListener('error', (event: ErrorEvent) => {
  if (event.error || event.message) {
    report('Uncaught browser error', event.error ? valueToText(event.error) : event.message);
  }
});

window.addEventListener('unhandledrejection', (event: PromiseRejectionEvent) => {
  report('Unhandled asynchronous error', valueToText(event.reason));
});

// React and SDKs sometimes report a caught runtime exception through console.error.
const originalConsoleError = console.error.bind(console);
console.error = (...args: unknown[]): void => {
  originalConsoleError(...args);
  const hasErrorObject = args.some((item) => item instanceof Error);
  const message = args.map(valueToText).join('\n');
  if (hasErrorObject || /uncaught|exception|failed to|cannot read|is not defined|not a function/i.test(message)) {
    report('Runtime error reported by the application', message);
  }
};