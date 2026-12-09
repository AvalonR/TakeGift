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

The SQLite file `takegift.db` is created by migrations, not committed.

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

## Layout

```
src/TakeGift            Razor Pages application
  Data/                 AppDbContext
  Models/               GiftList, GiftItem, Claim
  Pages/                UI pages and handlers
tests/TakeGift.Tests    xUnit tests
docs/contract.md        routes, schema and conventions agreed by the team
```

## Conventions

- Prices are integer cents, EUR.
- Priority: 0 low, 1 normal, 2 most wanted.
- Exposure: `hidden`, `owner`, `public`.
- Never commit `*.db` files or secrets.
- Branches: `feat/...`, `fix/...`, `docs/...`; PR into `main`, squash merge.
