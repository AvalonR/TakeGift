# Team contract

Single source of truth for routes, handlers and conventions. Change it in a PR before changing code, so both people stay aligned.

## Pages

| Route | File | Access | Purpose |
|---|---|---|---|
| `/` | `Pages/Index.cshtml` | public | create a list |
| `/l/{token}` | `Pages/L/Index.cshtml` | `public_token` | shared list, claim items |
| `/m/{token}` | `Pages/Manage/Index.cshtml` | `manage_token` | owner: edit list and items, reset claims, close, delete |

Razor Pages routing: `@page "{token}"` in the page file.

## POST handlers

Razor Pages handler URLs, no custom routes:

| URL | Handler | Effect |
|---|---|---|
| `/?handler=Create` | `OnPostCreateAsync` | create list, redirect to `/m/{manage_token}` |
| `/l/{token}?handler=Claim&itemId=` | `OnPostClaimAsync` | claim item, return card partial |
| `/l/{token}?handler=Unclaim&itemId=` | `OnPostUnclaimAsync` | undo own claim, return card partial |
| `/m/{token}?handler=AddItem` | `OnPostAddItemAsync` | add item |
| `/m/{token}?handler=UpdateItem&itemId=` | `OnPostUpdateItemAsync` | edit item |
| `/m/{token}?handler=DeleteItem&itemId=` | `OnPostDeleteItemAsync` | delete item |
| `/m/{token}?handler=ResetClaim&itemId=` | `OnPostResetClaimAsync` | owner resets claim |
| `/m/{token}?handler=Close` | `OnPostCloseAsync` | close list read-only |
| `/m/{token}?handler=DeleteList` | `OnPostDeleteListAsync` | delete list and children |
| `/m/{token}?handler=MoveItem&itemId=&direction=` | `OnPostMoveItemAsync` | reorder item |

## Responses

- Fragment endpoints return the `_ItemCard` partial.
- A claim conflict returns HTTP 200 with the already-claimed card, because htmx does not swap 4xx by default.
- Unknown token or item: 404, no details about other lists.
- Public responses never include `claimer_name` unless `name_visibility` is `public`.
- Manage responses include names for `owner` and `public`, never for `hidden`.

## Schema

| Table | Columns |
|---|---|
| `gift_lists` | id, public_token, manage_token, title, occasion, occasion_date, note, owner_name, created_at, closed_at |
| `gift_items` | id, gift_list_id, title, price_cents, quantity, priority, url, note, position, created_at |
| `claims` | id, gift_item_id (unique), claimer_name, name_visibility, claimer_token, claimed_at |

Unique indexes: `gift_lists.public_token`, `gift_lists.manage_token`, `claims.gift_item_id`. The last one is the double-claim guard.

## Conventions

- Tokens: 40 hex characters from `RandomNumberGenerator`, one public, one manage, never equal.
- Money: integer cents, EUR, two decimals on display, totals multiply by quantity.
- Priority: `0` low, `1` normal, `2` most wanted; secondary sort, after `position`.
- Visibility: `hidden` default, `owner`, `public`; stored as string.
- Visitor cookie: `takegift_visitor`, httpOnly, same-site lax, used only to undo own claim.
- Headers: `Referrer-Policy: no-referrer` on `/m/*`.
- Item limits: 100 items per list, quantity 1-99.
- CSRF: Razor antiforgery on forms; htmx posts send the token in `hx-headers`.

## Definition of done, per card

- Code merged to `main` through a PR, CI green.
- Manual check of the acceptance criteria.
- Tests updated when logic changed.
- Document note or screenshot saved if the card affects §3 or §4.
- Trello card moved to Done with the PR link in the description.
