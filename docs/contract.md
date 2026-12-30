# Team contract

Single source of truth for routes, handlers and conventions. Change it in a PR before changing code, so both people stay aligned.

## Pages

| Route | File | Access | Purpose |
|---|---|---|---|
| `/` | `Pages/Index.cshtml` | public | create a list |
| `/l/{token}` | `Pages/L/Index.cshtml` | `public_token` | shared list, claim items |
| `/m/{token}` | `Pages/Manage/Index.cshtml` | `manage_token` | owner: edit list and items, reset claims, close, delete |

Razor Pages routing: `@page "/m/{token}"` and `@page "/l/{token}"` in the page files, because the folder names differ from the short URLs.

## POST handlers

Razor Pages handler URLs, no custom routes:

| URL | Handler | Effect |
|---|---|---|
| `/?handler=Create` | `OnPostCreateAsync` | create list, redirect to `/m/{manage_token}?created=true` (shows the "save your link" warning) |
| `/l/{token}?handler=Claim&itemId=` | `OnPostClaimAsync` | claim item, return card partial |
| `/l/{token}?handler=Unclaim&itemId=` | `OnPostUnclaimAsync` | undo own claim, return card partial |
| `/m/{token}?handler=AddItem` | `OnPostAddItemAsync` | add item |
| `/m/{token}?handler=UpdateItem&itemId=` | `OnPostUpdateItemAsync` | edit item |
| `/m/{token}?handler=DeleteItem&itemId=` | `OnPostDeleteItemAsync` | delete item |
| `/m/{token}?handler=ResetClaim&itemId=` | `OnPostResetClaimAsync` | owner resets claim |
| `/m/{token}?handler=Close` | `OnPostCloseAsync` | close list read-only (idempotent) |
| `/m/{token}?handler=DeleteList` | `OnPostDeleteListAsync` | delete list and children; requires `confirmDelete=true`, redirects to `/` |
| `/m/{token}?handler=MoveItem&itemId=&direction=` | `OnPostMoveItemAsync` | reorder item |

## Responses

- Fragment endpoints return the `_ItemCard` partial plus an out-of-band `#availability` span, so the "still available" counter updates with the card.
- A stale or missing antiforgery token never shows a bare 400: the request is redirected back to the same page with `?notice=expired` (or `HX-Redirect` for htmx) and the action is not performed. The warning `Antiforgery validation failed` is logged.
- A claim conflict returns HTTP 200 with the already-claimed card, because htmx does not swap 4xx by default.
- Unknown token or item: 404, no details about other lists.
- Public responses never include `claimer_name` unless `name_visibility` is `public`.
- Manage responses include names for `owner` and `public`, never for `hidden`.
- Closed list: public `Claim` and `Unclaim` return the card with "This list is closed." Manage mutations (add, update, delete item, move, reset claim) return 409. Closing and deleting remain possible.
- Deleting without `confirmDelete=true` returns 400. Successful delete cascades to items and claims; old links return 404.

## Schema

| Table | Columns |
|---|---|
| `gift_lists` | id, public_token, manage_token, title, occasion, occasion_date, note, owner_name, created_at, closed_at |
| `gift_items` | id, gift_list_id, title, kind, price_cents, quantity, priority, url, note, position, created_at |
| `claims` | id, gift_item_id (unique), claimer_name, name_visibility, claimer_token, claimed_at |

Unique indexes: `gift_lists.public_token`, `gift_lists.manage_token`, `claims.gift_item_id`. The last one is the double-claim guard.

## Conventions

- Tokens: 40 hex characters from `RandomNumberGenerator`, one public, one manage, never equal.
- Money: integer cents, EUR, two decimals on display, totals multiply by quantity. Form input accepts dot or comma decimals with at most two fractional digits; more is rejected, never rounded.
- Priority: `0` low, `1` normal, `2` most wanted; secondary sort, after `position`.
- Item kind: `Concrete` (a specific gift) or `Direction` (an idea, the giver chooses); stored as string, default `Concrete`. For a direction, `price_cents` is a budget.
- Moving an item renumbers all positions of the list to 0..n-1.
- Visibility: `hidden` default, `owner`, `public`; stored as string. Values outside these three are rejected and never persisted.
- Visitor cookie: `takegift_visitor`, httpOnly, same-site lax, used only to undo own claim.
- Headers: `Referrer-Policy: no-referrer` and `Cache-Control: no-store` on `/m/*`; `Cache-Control: no-store` on `/l/*` because output depends on the visitor cookie and live claims.
- Claims: a claim without a name is stored as `hidden`. Manage-page actions are plain form posts that redirect back (PRG); only claim and unclaim use htmx.
- Item limits: 100 items per list, quantity 1-99. The 100-item cap is also enforced in SQLite by trigger `trg_gift_items_max_100`, so concurrent inserts cannot exceed it.
- CSRF: Razor antiforgery on every form; htmx posts submit the form, so the hidden token goes with them.
- htmx 2 is vendored to `wwwroot/lib/htmx/` (`npm run vendor:htmx`), no CDN.

## Definition of done, per card

- Code merged to `main` through a PR, CI green.
- Manual check of the acceptance criteria.
- Tests updated when logic changed.
- Document note or screenshot saved if the card affects §3 or §4.
- Trello card moved to Done with the PR link in the description.
