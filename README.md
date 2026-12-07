# BulkUp

BulkUp is a dark-mode fitness and muscle-building tracker built with Blazor Web App (Interactive Server), ASP.NET Core Identity, EF Core, SQLite, and Tailwind CSS.

## Run locally

Requirements: .NET 10 SDK and Node.js 20+.

```powershell
dotnet tool restore
npm ci
npm run build:css
dotnet run
```

The app applies EF Core migrations on startup. Users can create an account at `/signup` or sign in at `/login`; each account receives its own profile, starter routines, and sample training, meal, and weigh-in data. Passwords are managed by ASP.NET Core Identity and are never stored in plain text.

For iterative UI work, run `npm run watch:css` in a separate terminal while `dotnet watch` is running.

## Database configuration

Set `ConnectionStrings__BulkUp` to override the default SQLite connection string. The provider is registered in one place in `Program.cs`. Production deployments must use HTTPS and a persistent database volume; the authentication cookie is marked secure outside Development. This version uses SQLite and ASP.NET Core Identity. It is not connected to Supabase yet; when Supabase credentials and the deployment target are available, configure the PostgreSQL provider and deploy the required provider-specific migrations.

Account passwords require at least 10 characters with uppercase, lowercase, a number, and a symbol. Sign-in attempts are locked after repeated failures. The first account adopts existing unassigned fitness records; all later accounts receive and can access only their own data.

## Features

- Dashboard with daily macro totals, weight trend, scheduled split, and recent PRs.
- Workout routines with custom create/edit/delete, live set logging, session history, and PR detection.
- Daily meal logging with presets, edit/delete, and remaining macro targets.
- Bodyweight and estimated 1RM charts with editable weigh-ins.
- Editable profile and goals with a TDEE and lean-bulk target calculator.
