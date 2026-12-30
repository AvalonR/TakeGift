# TakeGift

A gift list you share as one link. Visitors claim items without creating an account; claimed items grey out for everyone else and the claimer stays private unless they choose otherwise.

Built with ASP.NET Core Razor Pages, EF Core, SQLite and htmx. No SPA, no accounts, no email.

## Requirements

- .NET SDK 10 (pinned by `global.json`)
- No Node required for day one; Tailwind/daisyUI styling comes later

## Run

```
dotnet run --project src/TakeGift
```

Open http://localhost:5186. The app applies pending migrations on start, so `takegift.db` is created automatically and never committed.

## Test

```
dotnet test
```

## Database

```
dotnet ef migrations add <Name> --project src/TakeGift
dotnet ef database update --project src/TakeGift
```

Reset local data: stop the app, delete `src/TakeGift/takegift.db`, run `dotnet ef database update`.

## Dependencies are pinned

Three layers keep builds identical on both machines:

- `global.json` pins the SDK (10.0.x, latestFeature).
- Exact package versions live in each `.csproj` (`10.0.8` band).
- `packages.lock.json` in each project records the full resolved graph.

CI restores with `dotnet restore --locked-mode`, so a stale lock fails the build.

What to do when the lock is missing or out of date:

```
dotnet restore
git add src/TakeGift/packages.lock.json tests/TakeGift.Tests/packages.lock.json
git commit -m "Update package lock files"
```

Rules:

- Never delete a lock file, and commit any change restore makes to it.
- Add a package with an explicit version, then refresh the lock:

```
dotnet add src/TakeGift package <Name> --version 10.0.8
dotnet restore
```

- `dotnet add package` picks the newest package on NuGet, which is currently 11.x and fails on `net10.0` with NU1202. Always pass `--version`.
- Keep EF Core, ASP.NET and `Mvc.Testing` on the same band. Upgrading to .NET 11 means changing `TargetFramework` and every package together, in one pull request.

## Styling

Tailwind CSS v4 with daisyUI v5. Styles are compiled into `src/TakeGift/wwwroot/css/site.css`, which is committed.

- Source: `src/TakeGift/Styles/app.css` (Tailwind import, daisyUI plugin, theme `winter`).
- Output: `src/TakeGift/wwwroot/css/site.css`. Never edit by hand, it is regenerated.
- Node is needed only when classes or theme change. The app and CI run without it.

From the repo root:

```
npm ci
npm run watch:css     # rebuilds output on every save, keep running while developing
npm run build:css     # one-off minified build before committing style changes
```

Commit the regenerated `wwwroot/css/site.css` with any change to `Styles/app.css` or to class names. `node_modules/` is ignored, `package-lock.json` is committed.

Razor views are compiled at build, so `.cshtml` edits need watch mode to appear without a manual restart:

```
dotnet watch --project src/TakeGift
```

## Layout

```
src/TakeGift            Razor Pages application
  Data/                 AppDbContext
  Models/               GiftList, GiftItem, Claim
  Pages/                UI pages and handlers
  Styles/               Tailwind input (app.css), not served directly
  wwwroot/css/site.css  generated CSS, committed
tests/TakeGift.Tests    xUnit tests
docs/contract.md        routes, schema and conventions agreed by the team
```

## Conventions

- Prices are integer cents, EUR.
- Priority: 0 low, 1 normal, 2 most wanted.
- Exposure: `hidden`, `owner`, `public`.
- Never commit `*.db` files or secrets.
- Branches: `feat/...`, `fix/...`, `docs/...`; PR into `main`, squash merge.
