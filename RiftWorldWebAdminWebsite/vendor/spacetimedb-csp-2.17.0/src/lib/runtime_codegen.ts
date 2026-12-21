// RIFTWORLD_STDB_CSP_CLOSURE_FALLBACK_V1
let allowed: boolean | undefined;

export function canCompileFunctions(): boolean {
  if (allowed === undefined) {
    // The browser build must not invoke Function() under strict CSP.
    if (typeof window !== 'undefined') {
      allowed = false;
    } else {
      try {
        Function('');
        allowed = true;
      } catch {
        allowed = false;
      }
    }
  }

  return allowed;
}