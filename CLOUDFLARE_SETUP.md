# CampusPulse Cloudflare deployment

The repository now contains a Cloudflare Worker API in `CampusPulse.Worker`.
It uses D1 and does not require the ASP.NET API in production.

## What is already implemented

- D1 schema and indexes for users, posts, comments, reactions, categories,
  interests, events, registrations, and reports.
- All REST paths currently used by the MAUI client.
- JWT login and server-side role/ownership authorization.
- PBKDF2 password hashing using Cloudflare Workers' supported iteration limit.
- Automatic upgrading of the original seeded accounts' legacy SHA-256 hashes.
- A release-build API URL slot in `CampusPulse/Configuration/ApiConfiguration.cs`.
- Local D1 development commands and a GitHub Actions deployment workflow.

## 1. Prepare your machine

Install Node.js and then run:

```powershell
cd CampusPulse.Worker
npm install
npx wrangler login
```

`wrangler login` opens Cloudflare in a browser. Sign in to the Cloudflare
account that should own the API and approve Wrangler.

For production, enable the Workers Paid plan. D1 can fit within the free
allowance, but authentication and API traffic should not rely on the Workers
Free CPU allowance in production.

## 2. Create the D1 database

From `CampusPulse.Worker`, run:

```powershell
npx wrangler d1 create campuspulse --location oc --binding DB --update-config
```

The `oc` location hint places the primary near Oceania. Wrangler should replace
`REPLACE_WITH_D1_DATABASE_ID` in `wrangler.jsonc`. If it only prints a
configuration block, copy the returned `database_id` into that file manually.

Confirm that `wrangler.jsonc` now contains a real UUID before continuing.

## 3. Create the production schema

For a new production deployment, apply the migrations:

```powershell
npm run db:migrate:remote
```

The first migration creates the complete schema and four default categories.
It intentionally does not create a user or a known default password.

### Optional: import the existing SQLite data

A fresh database is safer for the current demo project. If the existing data
must be retained, install the `sqlite3` command-line program and create a dump
before applying the D1 migration:

```powershell
sqlite3 ..\CampusPulse.API\campuspulse.db ".dump" |
    Set-Content -Encoding utf8 .\campuspulse-d1.sql
```

Remove `BEGIN TRANSACTION;`, `COMMIT;`, and any `_cf_KV` table definition from
the dump, then import it:

```powershell
npx wrangler d1 execute campuspulse --remote --file=campuspulse-d1.sql
npm run db:migrate:remote
```

The tracked SQLite database contains publicly known demo account passwords.
Disable those accounts immediately after an import:

```powershell
npx wrangler d1 execute campuspulse --remote --command "UPDATE Users SET IsActive = 0 WHERE Email IN ('admin@campus.ac.nz','student@campus.ac.nz','student2@campus.ac.nz');"
```

Do not commit `campuspulse-d1.sql`; it is ignored by Git.

## 4. Add the JWT signing secret

Generate a random secret locally:

```powershell
$secretBytes = New-Object byte[] 48
$random = [Security.Cryptography.RandomNumberGenerator]::Create()
$random.GetBytes($secretBytes)
[Convert]::ToBase64String($secretBytes)
$random.Dispose()
```

Copy the output, then run:

```powershell
npx wrangler secret put JWT_SECRET
```

Paste the generated value when prompted. Do not put it in `wrangler.jsonc`, a
GitHub secret named anything else, or a committed `.dev.vars` file.

For local development only, copy `.dev.vars.example` to `.dev.vars` and replace
its placeholder. `.dev.vars` is excluded from Git.

## 5. Deploy the Worker

Run:

```powershell
npm run typecheck
npm run deploy
```

Wrangler prints a URL similar to:

```text
https://campuspulse-api.<your-workers-subdomain>.workers.dev
```

Verify it:

```powershell
Invoke-RestMethod https://campuspulse-api.<your-workers-subdomain>.workers.dev/healthz
```

The result should contain `status: healthy`.

## 6. Create the first administrator

Use the deployed MAUI app or an HTTP client to register your real account.
Registration always creates a Student. Promote that exact email through D1:

```powershell
npx wrangler d1 execute campuspulse --remote --command "UPDATE Users SET Role = 'Admin' WHERE Email = 'YOUR_EMAIL_HERE';"
```

Log out and log in again. Never implement public admin registration and never
ship a fixed administrator password.

You can verify the account without reading its password hash:

```powershell
npx wrangler d1 execute campuspulse --remote --command "SELECT UserId, DisplayName, Email, Role, IsActive FROM Users ORDER BY UserId;"
```

## 7. Point the MAUI release build at Cloudflare

Open `CampusPulse/Configuration/ApiConfiguration.cs` and replace:

```text
https://campuspulse-api.REPLACE_WITH_SUBDOMAIN.workers.dev/
```

with the URL printed by Wrangler. Keep the trailing slash. Debug builds still
use the existing localhost/laptop addresses; release builds use Cloudflare.

Build and test a Release configuration after changing the URL.

## 8. Optional custom domain

The `workers.dev` URL is sufficient. To use `api.yourdomain.nz`:

1. Add the domain to Cloudflare and complete its nameserver setup.
2. In Cloudflare, open **Workers & Pages**.
3. Open **campuspulse-api**.
4. Open **Settings -> Domains & Routes**.
5. Select **Add -> Custom Domain**.
6. Enter `api.yourdomain.nz`.
7. Wait for Cloudflare to issue the certificate.
8. Put `https://api.yourdomain.nz/` in `ApiConfiguration.cs`.

Cloudflare creates the required DNS record. Remove a pre-existing record for
the same hostname if the dashboard reports a conflict.

## 9. Add abuse protection

In the Cloudflare zone dashboard, create a rate-limiting rule for:

```text
/api/users/login
/api/users/register
```

A reasonable starting policy for this app is ten requests per ten minutes per
source IP, initially in Log mode and then Block mode after checking legitimate
traffic. Keep application JWT authorization enabled; WAF rules do not replace
authorization.

Also enable Worker observability and review logs under **Workers & Pages ->
campuspulse-api -> Observability** after deployment.

## 10. Configure GitHub Actions (optional)

The included workflow deploys changes to `main`. In the GitHub repository,
open **Settings -> Secrets and variables -> Actions** and add:

- `CLOUDFLARE_API_TOKEN`: a scoped token with Workers Scripts Edit and D1 Edit
  for this account.
- `CLOUDFLARE_ACCOUNT_ID`: the account ID shown in the Cloudflare dashboard.

Do not add `JWT_SECRET` to GitHub. It remains attached to the deployed Worker
inside Cloudflare.

## Routine operations

View live logs:

```powershell
npx wrangler tail campuspulse-api
```

List unapplied migrations:

```powershell
npx wrangler d1 migrations list campuspulse --remote
```

Apply future migrations before deploying the Worker code that depends on them:

```powershell
npm run db:migrate:remote
npm run deploy
```
