# Security notes

- HTTP listener binds only to `127.0.0.1`.
- Host and Origin are checked; mutating API calls require a random per-process token.
- Static pages use a restrictive CSP: no `unsafe-eval`, no remote scripts, no remote styles, and no external connections.
- Source paths are resolved under the configured backend root or package draft root and cannot escape those roots.
- Only `.cs` files can be edited through the source API.
- Existing backend files are backed up before they are overwritten.
- Build and publish commands are fixed argument arrays passed to child processes without a shell.
- Maincloud publish is restricted to the configured database and always includes `--delete-data=never`.
- Keep this package on a trusted Windows account. The service is not intended to be exposed through LAN, a reverse proxy, a public IP, or a tunnel.
