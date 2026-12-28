# Ralphy — Architecture

Ralphy is a two-part application in one repository:

1. **Ralphy API** — .NET 10 Web API, one project, moving to vertical slices, PostgreSQL, Cloudinary media storage.
2. **Ralphy Web** — React 19 SPA (Vite + Tailwind CSS 4) with a public travel-blog site and a JWT-protected admin area.

The backend also serves **external consumers** — currently the [php-currency-converter-app](https://github.com/obiken-01/php-currency-converter-app) (Netlify) uses the API-key-protected shopping-list endpoint.

---

## Backend (`Ralphy/`)

### One project

The API is one program, one deploy and one database: a monolith. All of it is in one
project, `Ralphy.Api`:

```
Ralphy.Api/
├── Features/     # the vertical slices: Work and Tournaments
├── Portfolio/    # the blog and portfolio, not in slices yet
├── Entities/     # what is stored, and its enums
├── Data/         # AppDbContext and migrations
├── Services/     # sign-in tokens, passwords, Cloudinary, Anthropic
├── Common/       # the ApiResponse<T> envelope, claim names, shared exceptions
├── Filters/, Helpers/, Middleware/
└── Program.cs
Ralphy.Tests/     # separate, so test code never ships with the live app
```

Until 2026-12 these were four projects, from when the API followed clean architecture.
Projects kept the layers apart: `Domain` could not see the database, and the compiler
made sure of it. Folders don't, so these are now agreements:

- `Entities` uses nothing from the other folders.
- `Features` does not use `Portfolio`, and `Portfolio` does not use `Features`.
- New code goes in `Features`. When a part of the portfolio moves there, its controller,
  service, repository and DTOs leave `Portfolio`, until that folder is gone.

`Ralphy.Tests/FolderRulesTests` checks the first two.

A new migration, from `Ralphy/`: `dotnet ef migrations add <Name> -p Ralphy.Api -o Data/Migrations`.

### Layers and slices

Both styles answer the same question, "where does this code go?", differently.

**Clean architecture sorts by kind of code.** Rules in the middle, the database and
the web at the edge, and dependencies only point inwards. The rules never know which
database is used. The price is that one feature is spread out. To follow "rename a
project" you opened the controller, `IProjectService`, `ProjectService`,
`IProjectRepository`, `ProjectRepository`, a DTO and a validator, in four projects.
The blog still works this way: see `Portfolio/`.

**Vertical slices sort by what the code is for.** Everything "rename a project" needs
is in `Features/Work/Projects`, mostly in `UpdateProject.cs`. Code that changes
together sits together. The price is that the compiler no longer keeps the database
out of the rules, so we follow the rules below ourselves.

Some of clean architecture stays, because it still pays:

- Entities know nothing about HTTP or the database.
- Paid outside services stay behind an interface (`ICloudinaryService`,
  `IAnthropicService`), so tests can replace them.
- Rules with real logic are plain code without a database, like
  `Features/Tournaments/Rules`.

What goes away is an interface with a single implementation, and a repository that
only forwards to EF Core, which is already a repository.

### Feature slices

`Features/Work/Labels` is the smallest example, `Features/Work/Projects` a fuller one:

```
Features/
├── FeatureExtensions.cs         # calls each area's list and registers validators
└── Work/
    ├── WorkFeatures.cs          # registers every Work handler
    ├── Accomplishments/
    ├── Accounts/
    ├── Auth/
    ├── Labels/
    ├── Tasks/
    ├── TimeLogs/
    ├── Tokens/
    └── Projects/
        ├── ProjectsController.cs    # routes, access rules, response messages
        ├── ListProjects.cs          # one handler class per action
        ├── GetProject.cs
        ├── GetTimeline.cs           # with the response only it returns
        ├── CreateProject.cs
        ├── UpdateProject.cs
        ├── DeleteProject.cs
        ├── ListMembers.cs
        ├── AddMember.cs             # with the request only it takes
        ├── ChangeMemberRole.cs
        ├── RemoveMember.cs
        ├── ProjectRequests.cs       # requests with validators
        ├── ProjectAccess.cs         # shared: may this person do this?
        └── ProjectViews.cs          # shared: what the client is shown
```

One request, start to finish: the controller works out who is calling and hands over
to one handler. The handler asks `ProjectAccess` for a project that person may change,
changes it, saves, and returns a view. `ExceptionMiddleware` turns a
`KeyNotFoundException` into a 404 and an `UnauthorizedAccessException` into a 401.

The rules:

- A handler is a plain class with a `HandleAsync` method that uses `AppDbContext`
  directly. No service interface, no repository, no mediator library.
- Handlers do not call each other. Shared code goes in a plain class beside them.
- A request or response used by one handler sits in that handler's file.
- Every query for a project or a task starts with `VisibleTo(userId)`, and every query
  for time logs with `OwnedBy(userId)` (`WorkVisibility`). Without it, a guessed id reaches someone else's work.
- Controllers carry `[ValidateDto]`; without it a validator never runs.
- Moving a feature never needs a migration.
- A unique value lost to a race surfaces as `DuplicateKeyException` (HTTP 409);
  `AppDbContext.SaveChangesAsync` does the translation.
- `Ralphy.Tests/Contract` records every route, access rule and response shape, but not
  the values. Before a feature moves, add tests for its values and for what a second
  person may see, through the real API (`WorkApi`, `ProjectTests`, `TaskTests`). A move
  must leave the contract files unchanged. A new endpoint is added to `ApiWalkthrough`;
  `UPDATE_SNAPSHOTS=1 dotnet test` re-records an intended change.

`Features/Work/Tasks` is the largest slice so far. It shows where shared code goes
when a feature has real rules: `TaskAccess` (may this person do this?), `TaskChanges`
(what a new status or new labels mean), `TaskFilter` (which tasks match) and
`TaskViews` (what the client is shown). One slice may use another's plain shared
code, as tasks use `VisibleProjectAsync` from projects, but never its handlers.

What several slices of one area need sits in the area's folder, not in a slice:
`WorkVisibility` (who sees what), `WorkTimeZone` (which day is it for this person?) and
`WorkConflicts` (was this offline edit based on an old copy?).

### Tournaments

`Features/Tournaments` holds the tournament site's API. `Rules/` is plain code
without a database, and is where a rule of play belongs:

- `ScoringRules`: what counts as a final score in each sport.
- `DrawMaker`: seeds, byes, clubmates apart, groups, round robins.
- `Standings`: wins, then the match between two level entries, game difference,
  point difference, lots.
- `Battles`: who won a group battle.
- `Progress.Refresh`: fills each knockout match from the results before it. It runs
  after every change and reports which later results the change made invalid, so the
  handler can ask before removing them.

Every change to a draw also touches its `Division` row, whose `xmin` is the
concurrency token. Two results saved at the same moment can't overwrite each other:
the second gets a 409.

Online sign-up (`SignUps/`) is the exception: the public form only adds a `SignUp`
row and leaves the division alone, so many people can send it at once. Nobody becomes
a `Player` before the organizer approves. "Waitlisted" is not stored: `SignUpRules`
works it out from the limit, the places taken and the order of the pending sign-ups,
so people move up on their own when a place frees.

Keeping score (`Scoring/`): the scorer's phone works out who serves and what the score
is, because it has to answer at once and without signal. The API keeps its list of
rallies as it is (`Scoresheet.Log`), the live score for the public page
(`Match.LiveScore`), and checks the final score with `ScoringRules`. Taps go past the
division's concurrency token on purpose; `Scoresheet.Version` guards them instead.

### Domain entities

| Entity | Notes |
|---|---|
| `Post` | Title, **optional** rich-text HTML `Content` (TipTap output), optional `VideoUrl`, `Status`, `ViewCount`, `PublishedAt`, `TakenAt`. Belongs to `User` and to `Location`. Has many `Photo`s, `Comment`s, `PostTag`s. |
| `Photo` | Cloudinary `Url` + `PublicId`, caption, `MediaType` (Image/Video — **videos are stored as `Photo` rows with `Type = Video`**), `SortOrder`, `Width`/`Height`, and EXIF `TakenAt` / `Latitude` / `Longitude`. |
| `Location` | Place name, description, latitude/longitude, `IsPlaceholder`. A **reusable place record** — many posts point at one. Drives the Leaflet map. |
| `Comment` | Public visitor comments on posts (name, email, content). |
| `Tag` / `PostTag` | Many-to-many post tagging. Tags are the grouping mechanism for the photo feed. |
| `AboutProfile`, `WorkExperience`, `Skill` | Portfolio/About-page content (bio, headline, socials, CV url, profile/cover images, skill bars by `SkillCategory`). |
| `ContactMessage` | Messages from the About-page contact form (read/unread). |
| `User`, `RefreshToken` | Admin auth (JWT access + refresh tokens). |
| `WorkUser`, `TimeLog` | The Work module (formerly Timekeeping): a separate lightweight system with its own auth (`/api/work/*`), user management and CSV export. Its CLR types live under `Entities/Work/`; the physical tables are still named `TimekeepingUsers`/`TimeLogs`, pinned via `ToTable`. |
| `TournamentOrganizer`, `Tournament`, `TournamentLogo`, `Division`, `Entry`, `Player`, `SignUp`, `Scoresheet`, `Match`, `BattleLine` | The tournament site: its own accounts, draws and results. Types live under `Entities/Tournaments/`, tables are prefixed `Tournament`. |

### Entity relationships

```
User ──1:N──▶ Post ──1:N──▶ Photo
                │
                ├──N:1──▶ Location
                ├──1:N──▶ Comment
                └──N:M──▶ Tag  (via PostTag)
```

Delete behaviour is deliberate:

| Relationship | On delete | Why |
|---|---|---|
| `User → Post` | `Restrict` | Deleting a user must not silently take their posts. |
| `Location → Post` | `Restrict` | Many posts share one place; deleting a place must never cascade-delete everything pinned to it. `LocationService.DeleteAsync` checks first and throws a readable message rather than letting the constraint surface as `DbUpdateException`. |
| `Post → Photo` | `Cascade` | Photos have no meaning without their post; Cloudinary assets are deleted explicitly first. |
| `Post → Comment` | `Cascade` | Same. |

### Authorization

Every write on the blog side resolves the caller through **`post.UserId`**:

```csharp
if (post.UserId != userId)
    throw new UnauthorizedAccessException("...");
```

`PostService.CreateAsync` is the exception: there is nothing to authorize
against on create, so being authenticated *is* the authorization, and ownership
is taken from the JWT — never from the request body.

`Location` has no per-row owner. It is shared reference data, so the
controller's `[Authorize]` is the whole story there.

> **Before v2.0** this walked `post → trip → trip.UserId` in 14 places, because
> `Post` had no owner of its own. That is why removing `Trip` was a domain
> refactor rather than a frontend one.

### Migration history worth knowing

| Migration | What it did |
|---|---|
| `PhotoFirstSchema` | Added `Post.UserId` / `Post.LocationId` (both required) and `Post.TakenAt`; added the six `Photo` gallery columns; dropped `Location.TripId`; made `Post.TripId` nullable and `Post.Content` optional. Columns were added nullable, backfilled, then tightened — you cannot add a `NOT NULL` FK to a populated table. Every pre-existing post was backfilled onto one seeded placeholder `Location` ("West Philippine Sea", 13.2°N 120.3°E), which the admin "needs location" list exists to clean up. |
| `RemoveMediaSource` | Dropped `Photo.Source` and the Drone/Phone enum. |
| `DropTrip` | Dropped `Post.TripId` and the `Trips` table — the FK first, so the table drop could not cascade through `Post` into `Photo`. Irreversible: trip descriptions were discarded, not merged. |

### Cross-cutting behavior (`Program.cs`)

- **Response envelope**: all endpoints return `ApiResponse<T>` → `{ statusCode, message, data }` (frontend reads `res.data.data`).
- **CORS**: allowlist from `Cors:AllowedOrigins` config; explicit OPTIONS-preflight middleware (adds `X-Api-Key` to allowed headers for external consumers).
- **Rate limiting**: fixed-window `shopping-list` policy — 10 requests/hour → 429.
- **Auto-migration**: `db.Database.Migrate()` on startup with 5 retries (5 s apart) — no manual migration step on deploy.
- **Uploads**: request body limit raised to 100 MB for video uploads.
- **Logging**: Serilog to console and file, plus Seq in Docker Compose only (`http://seq:5341`).
- **Swagger**: Development only, at `/swagger`.
- **Errors**: `ExceptionMiddleware` converts unhandled exceptions into the `ApiResponse` envelope.

### External integrations

- **Cloudinary** (`CloudinaryService`) — all photo/video uploads; entities store the delivery URL + public id (used for deletion).
- **Anthropic Claude** (`AnthropicService`) — vision prompt that OCRs handwritten Filipino shopping lists into structured JSON (`name`, `quantity`, `unit`, `notes`). Exposed via `POST /api/shopping-list/parse`, protected by `X-Api-Key` header (`ShoppingListSettings.ApiKey`) + rate limit.

---

## Frontend (`Ralphy/Ralphy.Web/`)

- **Stack**: React 19, Vite, Tailwind CSS 4 (`@tailwindcss/vite` plugin, `@tailwindcss/typography`), React Router 7, Axios, react-hot-toast, Leaflet/react-leaflet (map), TipTap (admin rich-text editor). `@tanstack/react-query` is installed but data fetching is currently plain `useEffect` + Axios.
- **Serving**: built to `dist/`, served by nginx (SPA fallback `try_files ... /index.html`, 1-year immutable cache for static assets, no-cache for `index.html`).
- **Chunking**: manual vendor chunks for leaflet, tiptap, react-dom/router.

### Routes

| Route | Page | Notes |
|---|---|---|
| `/` | `HomePage` | Hero + stats, recent photos with a tag bar, map banner, timeline preview |
| `/posts` | `PostsFeedPage` | Masonry photo feed, grouped by the month the shutter fired |
| `/posts/:id` | `PostDetailPage` | Gallery-first; prose renders only when present; location, tags, comments |
| `/tags/:name` | `PostsFeedPage` | Same feed, filtered by tag |
| `/map` | `MapPage` | Leaflet map of public `Location`s; a pin opens the posts shot there |
| `/timeline` | `TimelinePage` | Posts in chronological order, grouped by year |
| `/about` | `AboutPage` | Profile, work experience, skill bars, contact form |
| `/login` | `LoginPage` | Admin login |
| `/admin/**` | Admin pages | Protected by `ProtectedRoute` (dashboard, posts + photo uploader, about profile, work users) |

**Legacy URLs.** `/trips`, `/trips/:id` and `/trips/:tripId/posts/:postId` are
301'd to their `/posts` equivalents by nginx (`nginx.conf`). The sitemap
published the nested post URL from v1, so a client-side `<Navigate>` would read
as a soft redirect and lose the link equity — `App.jsx` keeps matching
`<Navigate>` routes anyway, for in-app links that never reach nginx.

### Photo upload pipeline

1. **EXIF first.** `utils/exif.js` reads `DateTimeOriginal` and GPS off the
   original before anything touches it. Canvas re-encoding strips metadata, and
   `browser-image-compression`'s `preserveExif` is not worth betting a geotag on.
2. **Compress only if needed.** `utils/imagePipeline.js` returns files already
   under ~9.5 MB untouched — recompressing a 3 MB photo only degrades it. Over
   the limit it compresses gently (q0.92, longest edge 5000px). Its single job
   is clearing the API's 10 MB guard; Cloudinary already handles delivery
   optimisation with `q_auto`/`f_auto` on both upload and delivery.
3. **HEIC is rejected up front**, detected by extension, mime type *and* an
   `ftyp` byte sniff — desktop Chrome and Firefox cannot decode it at all, and a
   `.heic` renamed to `.jpg` fails the same way.
4. **Queue.** `hooks/useUploadQueue.js` runs N single-file uploads at up to 3
   concurrent, with per-file progress, per-file failure and per-file retry.

### Auth flow (admin)

`AuthProvider` + `useAuth` hook; access/refresh tokens in `localStorage`; Axios response interceptor performs queued token refresh on 401 (`/auth/refresh`) and redirects to `/login` on failure.

> ⚠️ Known trade-off: refresh token in `localStorage` is XSS-readable. An httpOnly-cookie refresh flow is a candidate hardening item.

### v2.0 public-site redesign (this branch)

v2.0 rebuilds the public pages with an SEO layer and a new visual design. Key additions:

- `src/components/common/Seo.jsx` — per-page `<title>`, meta description, canonical, Open Graph/Twitter tags (React 19 hoists these to `<head>` natively) + JSON-LD structured data (`WebSite`, `BlogPosting`, `Person`, `BreadcrumbList`).
- `index.html` — real default metadata, preconnects to the API and Cloudinary origins.
- `public/robots.txt` — crawler rules + sitemap pointer; `/sitemap.xml` is generated by the API (`SitemapController`) and proxied same-origin by nginx.
- Cloudinary delivery optimization — `optimizeImage()`/`videoPoster()` helpers inject `f_auto,q_auto,w_*` transformations so images ship as WebP/AVIF at the right size.
- Semantic HTML (`article`, `section`, `figure`, real heading hierarchy), `loading="lazy"` images, improved galleries (justified photo grid, lightbox with keyboard navigation, poster-image video cards).

> ⚠️ Remaining SEO limitation: the site is a client-rendered SPA. Google renders it fine, but social-media scrapers (Facebook/Twitter link previews) do not execute JS, so per-page OG tags are invisible to them — they fall back to the defaults in `index.html`. Full fix = prerendering or SSR (e.g. migrating to Next/Astro or adding vite-plugin prerender) — out of scope for v2.0.
