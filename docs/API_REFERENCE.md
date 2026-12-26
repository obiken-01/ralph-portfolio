# Ralphy — API Reference

Base URL (production): `https://ralph-portfolio-production.up.railway.app/api`
(Note: `ralph-portfolio-production.up.railway.app` is the **API**; `ralphy-production.up.railway.app` serves the **web app**.)
Base URL (local): `http://localhost:5000/api`

All responses use the envelope:

```json
{ "statusCode": 200, "message": "OK", "data": { ... } }
```

Validation failures return `400` in the same envelope, with one entry per broken
rule. `field` is the property name as the validator spells it (`LoggedAt`, not
`loggedAt`), and is omitted for a rule that belongs to no single property:

```json
{
  "success": false,
  "statusCode": 400,
  "message": "Validation failed",
  "errors": [
    { "field": "LoggedAt", "message": "loggedAt must be within the last 90 days and no more than 24 hours ahead. Check the device clock." }
  ]
}
```

Unknown JSON members are ignored, not rejected — a client may send a property
this API does not know about without being refused.

**Auth legend**: 🌐 public · 🔒 JWT bearer (admin) · 🔑 `X-Api-Key` header · ⏱ rate-limited

## Auth — `/api/auth`

| Method | Route | Auth | Description |
|---|---|---|---|
| POST | `/auth/register` | 🌐 | Create the first admin user; refused (401) once any account exists |
| POST | `/auth/login` | 🌐 | Login → access + refresh tokens |
| POST | `/auth/refresh` | 🌐 | Exchange refresh token |
| POST | `/auth/revoke` | 🔒 | Revoke refresh token |
| GET | `/auth/me` | 🔒 | Current user |

> **v2.0 — `Trip` is gone.** Ownership and location moved onto `Post`, and the
> `MediaSource` (Drone/Phone) enum was removed. `/api/trips/*`,
> `/api/posts/trip/{tripId}`, `/api/locations/trip/{tripId}` and the four
> `/phone` · `/drone` media routes no longer exist. Old page URLs
> (`/trips`, `/trips/{id}`, `/trips/{tripId}/posts/{postId}`) are 301'd to
> their `/posts` equivalents by the web container's nginx.

## Posts — `/api/posts`

| Method | Route | Auth | Description |
|---|---|---|---|
| GET | `/posts` | 🌐 | Published feed (photos, tags, location) |
| GET | `/posts?tag={name}` | 🌐 | Same feed, filtered by tag (case-insensitive) |
| GET | `/posts/{id}` | 🌐 | Post detail (increments view count) |
| GET | `/posts/location/{locationId}` | 🌐 | Published posts at a place |
| GET | `/posts/all` | 🔒 | All posts incl. drafts |
| POST/PUT/DELETE | `/posts`, `/posts/{id}` | 🔒 | CRUD |
| PUT | `/posts/{id}/publish` · `/unpublish` | 🔒 | Status toggle |

`locationId` is **required** on create and update. `content` is **optional** —
a photo-first post needs no prose. Ownership is taken from the JWT; a `userId`
in the request body is ignored.

Post payload adds: `userId`, `takenAt` (earliest EXIF timestamp across its
photos), `locationId`, `locationName`, `locationIsPlaceholder`, `tags[]`,
`thumbnailWidth`, `thumbnailHeight`.

## Photos — `/api/photos` · Videos — `/api/videos`

Same shape for both (videos are `Photo` rows with `MediaType.Video`):

| Method | Route | Auth | Description |
|---|---|---|---|
| GET | `/photos/post/{postId}` | 🌐 | Media for a post, in `sortOrder` |
| POST | `/photos/upload/{postId}` | 🔒 | Multipart upload → Cloudinary |
| PATCH | `/photos/{id}` | 🔒 | Edit caption (≤ 300 chars) |
| PUT | `/photos/post/{postId}/order` | 🔒 | Reorder — body `{ "photoIds": [12, 9, 31] }` |
| DELETE | `/photos/{id}` | 🔒 | Delete (also removes from Cloudinary) |

**Upload form fields.** `file` is required; `caption`, `sortOrder`, `takenAt`
(ISO-8601), `latitude` and `longitude` are optional. The browser reads EXIF off
the original *before* compressing — canvas re-encoding strips it — and posts the
values alongside the file. Out-of-range coordinates and future timestamps are
rejected rather than clamped. An absent `sortOrder` means "next", not "first".

**The 10 MB image limit is ours, not Cloudinary's.** `CloudinaryService.
ValidateImageFile()` throws before Cloudinary is ever called, so the request
400s server-side. Kestrel accepts 100 MB bodies (`Program.cs`); the guard is the
only thing in the way, and it is shared with CV and profile-image upload, so do
not raise it for the gallery's sake. Allowed extensions: `.jpg .jpeg .png
.webp`. Videos: `.mp4 .mov .avi .mkv`, 100 MB.

Reorder returns **400** unless `photoIds` is exactly the post's photos, each
listed once — a partial list would leave the sequence half-rewritten.

Photo payload adds: `sortOrder`, `width`, `height`, `takenAt`, `latitude`,
`longitude`. Width and height come free off the Cloudinary upload result and
are what let the grid reserve the right box before an image decodes.

## Locations — `/api/locations`

A `Location` is a reusable place record: many posts point at one, and it no
longer belongs to a trip or to a single user. Any authenticated admin may
manage them.

| Method | Route | Auth | Description |
|---|---|---|---|
| GET | `/locations` | 🌐 | Places with ≥1 published post, placeholder excluded |
| GET | `/locations/all` | 🔒 | Every place, for the admin picker |
| GET | `/locations/{id}` | 🌐 | One place |
| POST / PUT `/{id}` / DELETE `/{id}` | 🔒 | CRUD |

`DELETE` returns **400** while any post still references the place —
`Post.LocationId` is a `Restrict` FK, and this turns an opaque
`DbUpdateException` into a sentence.

`isPlaceholder` flags the "West Philippine Sea" row seeded by the v2.0
migration, which every pre-existing post was backfilled onto. It is excluded
from the public map and drives the admin "needs location" cleanup list.

## Comments — `/api/comments`

| Method | Route | Auth |
|---|---|---|
| GET | `/comments/post/{postId}` | 🌐 |
| POST | `/comments/post/{postId}` (`authorName`, `authorEmail`, `content` ≤ 1000 chars) | 🌐 |
| DELETE | `/comments/{id}` | 🔒 |

## Tags — `/api/tags`

Tags replace `Trip` as the grouping mechanism.

| Method | Route | Auth | Description |
|---|---|---|---|
| GET | `/tags` | 🌐 | Tags with ≥1 published post, most-used first, with `postCount` |
| GET | `/tags/all` | 🔒 | Every tag incl. unused, for the admin picker |
| GET | `/tags/{name}/posts` | 🌐 | Published posts carrying a tag — **404** on an unknown tag |
| POST | `/tags`, `/tags/assign/{postId}` | 🔒 | Assign **replaces** the post's whole tag set |
| DELETE | `/tags/remove/{postId}`, `/tags/{id}` | 🔒 | |

Names are stored lowercase and trimmed, and matched case-insensitively — so
`/tags/Paluan/posts` and `/tags/paluan/posts` reach the same rows.

## About / Portfolio — `/api/about`

| Method | Route | Auth |
|---|---|---|
| GET | `/about` (profile + experiences + skills) | 🌐 |
| PUT | `/about` | 🔒 |
| POST/PUT/DELETE | `/about/experience[/{id}]`, `/about/skills[/{id}]` | 🔒 |
| POST/DELETE | `/about/cv` · POST `/about/profile-image`, `/about/cover-image` | 🔒 |

## Contact — `/api/contact`

| Method | Route | Auth |
|---|---|---|
| POST | `/contact` (send message) | 🌐 |
| GET | `/contact/messages`, `/contact/messages/unread-count` | 🔒 |
| PATCH | `/contact/messages/{id}/read` · DELETE `/contact/messages/{id}` | 🔒 |

## Shopping List — `/api/shopping-list` (external consumer endpoint)

| Method | Route | Auth | Description |
|---|---|---|---|
| POST | `/shopping-list/parse` | 🔑 ⏱ 10/hour | Multipart `image` (≤ 10 MB) → Claude vision OCR → JSON array of `{ name, quantity, unit, notes }`. Consumed by the [php-currency-converter-app](https://github.com/obiken-01/php-currency-converter-app) on Netlify. |

## Work — `/api/work` (separate mini-app)

Formerly Timekeeping. Every route below is also served under the old
`/api/timekeeping/*` prefix as a **deprecated alias**, so the Netlify tools site keeps
working across the deploy window. The aliases come out once that frontend has cut over.

Access tokens carry a `user_type` claim (`Ralphy` | `Work`). The two identity spaces
share an integer key sequence, so a token minted for one is rejected by the other —
a bare `[Authorize]` is not sufficient here.

| Method | Route | Auth | Description |
|---|---|---|---|
| POST | `/work/auth/login` · `/refresh` · `/revoke`; GET `/me` | 🌐/🔒 `WorkUser` | Work-user auth (separate from admin) |
| GET/POST/PUT/DELETE | `/work/logs[/{id}]` | 🔒 `WorkUser` | Time-log CRUD, `DateOnly` filters |
| GET | `/work/logs/export` | 🔒 `WorkUser` | CSV export |
| CRUD | `/work/admin/users...` (+ reset-password, activate/deactivate) | 🔒 `RalphyAdmin` | Manage work users |

### Projects, tasks and reporting

Every route below is `🔒 WorkUser` and rate-limited by the `work-api` policy
(200/min — a Kanban drag is one request per drop). Entities are addressed by
`publicId` GUID; internal integer keys are never exposed. Enum values cross the
wire as names (`InProgress`, `Urgent`), not ints.

| Method | Route | Description |
|---|---|---|
| GET | `/work/projects` `?status=&search=` | Projects you are a member of |
| POST | `/work/projects` | Creator becomes Owner + Admin member. Name required (max 150); `colorHex` is six-digit hex or empty; the target end date cannot be before the start |
| GET | `/work/projects/{publicId}` | Detail incl. members and milestones |
| PUT | `/work/projects/{publicId}` | Requires `Admin` |
| DELETE | `/work/projects/{publicId}` | Requires **Owner**, not merely Admin |
| GET | `/work/projects/{publicId}/timeline` | Gantt data; undated items returned separately |
| GET/POST | `/work/projects/{publicId}/members` | POST requires `Admin` |
| PATCH/DELETE | `/work/projects/{publicId}/members/{userPublicId}` | Requires `Admin`; the owner cannot be demoted or removed |
| GET | `/work/tasks` | Filter by project, status, priority, label, assignee, dates, search |
| GET | `/work/tasks/board` `?projectId=&assignee=` | All columns, empty ones included |
| GET/POST | `/work/tasks[/{publicId}]` | Create in a project needs `Member` |
| PUT | `/work/tasks/{publicId}` | Omitting `projectPublicId` keeps the task's current project |
| PATCH | `/work/tasks/{publicId}/move` | Cross-project moves check the **destination** role |
| PATCH | `/work/tasks/{publicId}/status` · `/assignee` | Assignee must be a project member |
| DELETE | `/work/tasks/{publicId}` | |
| GET | `/work/tasks/export` | CSV of the filtered set |
| CRUD | `/work/labels[/{id}]` | Workspace-wide, lowercase, unique. Name required (max 50); `colorHex` must be six-digit hex like `#9E9E9E` |
| GET | `/work/users/directory` | Names and ids only — for assignee pickers |
| GET | `/work/accomplishments` `?from=&to=` | **Always self-scoped.** Per-day, for the DTR report |

| GET/POST | `/work/tokens` | Personal access tokens — **login session only** |
| DELETE | `/work/tokens/{id}` | Revoke |

`?assignee=` accepts `me`, `unassigned`, or a user `publicId`.

**Two credentials, one identity.** Work endpoints accept either a login JWT or a
personal access token (`Authorization: Bearer rpat_…`). A PAT resolves to a
WorkUser and inherits exactly that user's project visibility — there is no second
authorisation path. Tokens carry scopes: `tasks:read` is required for every Work
endpoint, `tasks:write` additionally for every mutation. A login JWT carries no
scopes and is unrestricted. `/work/tokens` itself is JWT-only, so a read-only
token cannot mint itself a write-scoped one.

**Visibility.** A task is visible if it has no project and you created it, or it
belongs to a project you are a member of. One predicate enforces this and every
read composes onto it. Seeing a task never exposes other people's hours on it.

**The project field on a write.** `PUT /work/tasks/{publicId}` and `PATCH
/work/tasks/{publicId}/move` read the project the same way: a `projectPublicId`
moves the task there (membership of the *destination* is checked), `"clearProject":
true` unlinks it into a standalone task, and sending neither leaves the task in
the project it is already in. An absent `projectPublicId` used to mean "make it
standalone", so any client that saved an edit or dragged a card without echoing
the field back silently stripped the task out of its project. Only the task's
creator may unlink it — detaching hides it from every other member of the
project.

**409 Conflict** from a board move means someone else moved the card first —
refetch the board rather than showing an error.

## Tournaments — `/api/tournaments` (tournament site)

Organizers are a third identity space (`user_type` = `Organizer`): they can open
neither the blog admin nor the Work module. Only the site owner adds them, on the
portfolio's `/admin/organizers` page. Someone else's tournament answers 404.

| Method | Route | Auth | Description |
|---|---|---|---|
| POST | `/tournaments/auth/login` · `/refresh` · `/revoke` | 🌐 | Organizer session |
| GET/PUT | `/tournaments/auth/me` · `/password` | 🔒 `Organizer` | Changing the password ends every session |
| GET/POST/PUT | `/tournaments/admin/organizers[/{id}]` | 🔒 `RalphyAdmin` | Add, rename, turn off, set a password |
| GET | `/tournaments/public/{slug}` | 🌐 | Everything the shared page shows; nothing in draft |
| GET | `/tournaments/public/{slug}/sign-up` | 🌐 | What the sign-up form needs, for the divisions with sign-up on |
| POST | `/tournaments/public/{slug}/divisions/{id}/sign-ups` | 🌐 | Sends the form. Answers with the `code` of the private status link. 30 per visitor per 10 minutes, then 429 |
| GET/PUT | `/tournaments/public/scoresheets/{code}` | 🌐 | A scorer's phone: reads the match, saves the rallies after each tap. 409 when another phone saved since: load it again |
| POST | `/tournaments/public/scoresheets/{code}/finish` | 🌐 | Enters the result, by the same rules as the organizer. Never replaces one |
| GET | `/tournaments/public/sign-ups/{code}` | 🌐 | `Pending`, `Waitlisted` (with its place), `Approved` or `Declined` |

Every route below is `🔒 Organizer`. Those that change a division answer with the
whole division, because one change can move several matches.

| Method | Route | Description |
|---|---|---|
| CRUD | `/tournaments[/{id}]` | The organizer's own tournaments |
| GET | `/tournaments/scoring-rules` | Choices per sport; the first is the default |
| POST/DELETE | `/tournaments/{id}/finish` | Finishing locks scores, draws and entries and closes sign-up; deleting it reopens the tournament. Asks first while matches have no result |
| PUT | `/tournaments/{id}/logo` | A ready-made logo by its `preset` key, for the club or team in `name`, or for the tournament without one. No preset removes it |
| POST | `/tournaments/{id}/logo/upload` | The same with a picture (form: `file`, `name`; JPG, PNG or WebP, 2 MB) |
| POST | `/tournaments/{id}/divisions` | |
| GET/PUT/DELETE | `/tournaments/divisions/{id}` | Settings lock once a draw or results depend on them |
| POST | `/tournaments/divisions/{id}/entries` | One or many: a player, a pair, or a team |
| PUT/DELETE | `/tournaments/entries/{id}` | Seed, team name. Deleting a made pair only splits it |
| POST | `/tournaments/entries/{id}/players` | Adds a team member |
| PUT/DELETE | `/tournaments/players/{id}` | |
| PUT | `/tournaments/divisions/{id}/sign-up` | Open or close online sign-up, closing date, limit |
| POST | `/tournaments/sign-ups/{id}/approve` · `/decline` | Approving adds the players. Beyond the limit it asks first |
| POST | `/tournaments/divisions/{id}/teams` | Makes a team from players who entered alone |
| POST | `/tournaments/entries/{id}/players/{playerId}` | Puts a waiting player in a team |
| POST | `/tournaments/divisions/{id}/pairs` · `/pairs/random` · `/pairs/swap` | Doubles without own partners |
| POST/DELETE | `/tournaments/divisions/{id}/draw` | Make (or remake) and remove |
| POST | `/tournaments/divisions/{id}/draw/swap` · `/draw/publish` | Results need a published draw |
| PUT | `/tournaments/divisions/{id}/lots` | Orders entries still level after every tiebreak |
| PUT/DELETE | `/tournaments/matches/{id}/result` | `outcome`: `Played`, `Walkover` or `Retired` |
| POST/DELETE | `/tournaments/matches/{id}/scorer[?line=n]` | The code of the scorer's link; deleting it stops the link. `line` is the match inside a battle |
| PUT | `/tournaments/matches/{id}/lineups` | Group battles; `publish: true` shows both teams' at once |
| PUT/DELETE | `/tournaments/matches/{id}/lines/{number}/result` | One match inside a battle |

**409 with `data.needsConfirmation`** means the change would throw results or
players away. Ask, then send it again with `?force=true`. **409 without it** means
someone else changed the division first: reload it.

## Sitemap (v2.0)

| Method | Route | Auth | Description |
|---|---|---|---|
| GET | `/sitemap.xml` | 🌐 | XML sitemap of public pages + published posts + tag pages. Proxied same-origin by the web container's nginx at `https://<web-domain>/sitemap.xml`. |
