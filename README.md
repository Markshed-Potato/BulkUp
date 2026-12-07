# BulkUp

BulkUp is a dark-mode fitness tracker built with Blazor Web App (Interactive Server), Supabase Auth, EF Core, PostgreSQL, and Tailwind CSS.

## Run locally

Requirements: .NET 10 SDK and Node.js 22+.

```powershell
dotnet tool restore
npm ci
npm run build:css
dotnet run
```

Local development defaults to SQLite. Set `Supabase__Url` and `Supabase__AnonKey` as environment variables to enable account registration and sign-in locally. Supabase issues and validates credentials; BulkUp stores only a protected application session cookie and uses the Supabase user ID to scope fitness data.

For iterative UI work, run `npm run watch:css` in a separate terminal while `dotnet watch` is running.

## Deploy to Cloudflare Containers with Supabase

Cloudflare Containers require a Workers Paid plan and a running Docker-compatible engine for image builds. `wrangler.jsonc` routes every request through a Durable Object to the .NET container, including Blazor Server WebSocket upgrades.

1. Create a Supabase project and enable email/password sign-up. Because email verification and recovery are not enabled in this version, turn **Confirm email** off in Supabase Auth settings.
2. Install dependencies and authenticate Wrangler:
   ```powershell
   npm ci
   npx wrangler login
   ```
3. Deploy the Worker and container once to create the Cloudflare Worker:
   ```powershell
   npm run deploy:cloudflare
   ```
   The first deployment can take several minutes while Cloudflare builds and provisions the container. Wrangler prints the Worker URL; you can add a custom domain from the Cloudflare dashboard.
4. Add the deployment secrets to the Worker. Use the Supabase Postgres **session pooler** connection string (ADO.NET/Npgsql format or Supabase URI; SSL is required). If using a URI, remove whitespace and URL-encode special characters in the username or password. Add the project URL and publishable/anon key as well; never use a service-role key.
   ```powershell
   npx wrangler secret put BULKUP_DATABASE_URL
   npx wrangler secret put SUPABASE_URL
   npx wrangler secret put SUPABASE_ANON_KEY
   ```
   Wrangler prompts for each value; secrets are not stored in this repository. Open the Worker URL after all three secrets are set.
5. The app creates its private `bulkup` schema and tables on startup. Data Protection keys are stored in Postgres so authentication cookies survive container restarts. Container internet egress is enabled for Supabase; make sure any Supabase network restrictions allow the connection.

Do not expose the `bulkup` schema through Supabase's Data API. The web server connects directly to Postgres and enforces per-user ownership in its data services. Supabase's browser-facing project URL and anon key are used only by the server-side auth client.

Production requires Postgres and Supabase settings; startup fails clearly if they are missing. SQLite is retained for local development. Existing SQLite records are not automatically copied to Supabase; the first Supabase account can adopt unassigned legacy records only in the database it connects to.

`render.yaml` remains available as an alternative if you choose to deploy the same Docker image on Render instead.

## Accounts and security

- Passwords must contain at least 10 characters with uppercase, lowercase, a number, and a symbol; Supabase handles password storage.
- Sign-up and sign-in are rate limited. Authentication uses secure, HTTP-only cookies, Supabase refresh tokens, and shared Data Protection keys.
- Email verification and password recovery are intentionally off for this deployment. Enable them only after configuring Supabase email delivery and the corresponding account flows.
- User profile, workout, meal, and weight records are scoped to the authenticated Supabase user.

## CI and container

GitHub Actions runs the .NET Release build, Tailwind CSS build, Wrangler configuration check, and a Cloudflare dry-run container build on pushes and pull requests. The included `Dockerfile` builds CSS and publishes the .NET app as a non-root-ready container.

## Features

- Dashboard with daily macro totals, weight trend, scheduled split, and recent PRs.
- Workout routines with custom create/edit/delete, live set logging, session history, and PR detection.
- Daily meal logging with presets, edit/delete, and remaining macro targets.
- Bodyweight and estimated 1RM charts with editable weigh-ins.
- Editable profile and goals with a TDEE and lean-bulk target calculator.
