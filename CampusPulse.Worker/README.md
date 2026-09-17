# CampusPulse Cloudflare API

This project is the Cloudflare-native replacement for `CampusPulse.API`.
It preserves the MAUI application's REST paths while running on Cloudflare
Workers and storing relational data in D1.

## Local development

```powershell
npm install
Copy-Item .dev.vars.example .dev.vars
# Replace JWT_SECRET in .dev.vars with a random value of at least 32 bytes.
npm run db:migrate:local
npm run dev
```

The local API is available at `http://127.0.0.1:8787` by default.

Useful commands:

```powershell
npm run typecheck
npm run db:migrate:local
npm run db:migrate:remote
npm run deploy
```

`wrangler.jsonc` contains a placeholder D1 database ID. Follow
[`../CLOUDFLARE_SETUP.md`](../CLOUDFLARE_SETUP.md) before deploying.

## Security model

- Registration and login are public.
- All other `/api/*` endpoints require a signed bearer token.
- The Worker reloads the account's active status and role from D1 on every
  authenticated request.
- Ownership comes from the signed JWT subject, never from a query-string user
  ID.
- Administrator routes require the current D1 role to be `Admin`.
- Passwords use PBKDF2-SHA256 with a random 16-byte salt and the Cloudflare
  Workers maximum of 100,000 iterations. Imported legacy SHA-256 hashes are
  upgraded after a successful login.
- The JWT signing key exists only as a Cloudflare Worker secret.

## API compatibility

The Worker implements the routes currently consumed by the MAUI services,
including the category/event administration and owned-comment routes that the
old ASP.NET controllers did not provide.
