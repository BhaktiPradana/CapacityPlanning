# Security Policy

## Supported Versions

Only the latest commit on the `main` branch is actively maintained.

## Security Practices

- **No Hardcoded Credentials**: Connection strings in `appsettings.json` target local Windows Authentication only. Production credentials must be injected via environment variables (`ConnectionStrings__DefaultConnection`) or a secret manager.
- **Parameterized Queries**: All SQL queries executed via Dapper use parameterized bindings.
- **Zero External Runtime CDNs**: All JavaScript, CSS, and icon assets are bundled locally in `wwwroot/` to prevent third-party supply-chain tampering.
- **HTTP Security Headers**: `X-Content-Type-Options: nosniff`, `X-Frame-Options: SAMEORIGIN`, and `Referrer-Policy: strict-origin-when-cross-origin` are enforced in `Program.cs`.

## Reporting a Vulnerability

If you discover a security vulnerability, please report it privately to the repository maintainer rather than opening a public issue.
