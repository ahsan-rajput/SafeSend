# SafeSend

**Private sharing. Without the permanent footprint.**

SafeSend is a self-destructing secure-sharing web app. A sender shares sensitive text or a small file through a link that works only once or until it expires. The content is encrypted **in the browser** (Web Crypto API, AES-GCM 256). The server stores only the encrypted data, and it never sees the content or the key, because the key travels in the part of the link after `#`, which browsers never send to the server.

## Technology stack

| Part | Technology |
|---|---|
| Framework | ASP.NET Core MVC (.NET 9), C# |
| Frontend | Razor Views, HTML, CSS, JavaScript, jQuery AJAX |
| Encryption | Web Crypto API, AES-GCM 256 (in the browser) |
| Database | SQLite with Entity Framework Core (+ Dapper for the summary query) |
| Auth | ASP.NET Core Identity (custom `ApplicationUser`) |
| Real time | ASP.NET Core SignalR (client bundled in `wwwroot/lib/signalr`) |
| Extras | Generic repository, View Components, Session, In-memory cache, Rate limiting, Background cleanup service |

## How to run locally

Prerequisites: **.NET 9 SDK** (Visual Studio 2022 17.12+ with the ASP.NET workload works too).

```bash
cd SafeSend
dotnet restore
dotnet build
dotnet run
```

Open the `https://localhost:7048` URL printed in the terminal. **Use HTTPS or localhost**: browsers only allow the Web Crypto API in secure contexts.

- The SQLite database (`safesend.db`) is created automatically on first run.
- **Your existing Deliverable 3 database is upgraded in place.** New columns and the `Notifications` table are added at startup, and nothing is deleted.
- In Visual Studio: open `SafeSend.csproj` and press F5.

### Quick tour

1. **Create a link** → add a title, a message and/or a file (≤ ~5.9 MB), pick an expiry, keep *One-time access* on → **Create secure link** → copy the link.
2. Open the link in another browser (or a private window) → **Reveal content**. The message or file is decrypted in the browser.
3. Open the same link again → *"This link has expired."*
4. Register or log in before creating links to get **My links** (dashboard), **Revoke**, and **Notifications**. A live toast appears the moment someone opens your link.

## What was added in Deliverable 4

Each milestone from the Deliverable 4 list, and how it is implemented:

| # | Milestone | Implementation |
|---|---|---|
| 1 | **50% complete** | The core SafeSend flow from the project description now works end to end: browser-side AES-GCM encryption, a real share URL with the key after `#`, receiver-side decryption, real one-time view, expiry, revoke (deletes the content), "link expired" page, a background cleanup service, and rate limiting. |
| 2 | **Generic Repo: `IRepository<T>` / `Repository<T>`** | `Repositories/IRepository.cs` and `Repositories/Repository.cs` (EF Core) provide `GetByIdAsync, GetAllAsync, FindAsync, FirstOrDefaultAsync, CountAsync, AddAsync, Update, Remove, RemoveRange, SaveChangesAsync`. Registered as an open generic: `AddScoped(typeof(IRepository<>), typeof(Repository<>))`. `ShareLinkRepository : Repository<ShareLink>, IShareLinkRepository` inherits it and adds link-specific queries. `NotificationService` uses `IRepository<Notification>` directly. |
| 3 | **View Components** | `DashboardStatsViewComponent` renders the three dashboard stat cards. `NotificationBellViewComponent` renders the nav "Notifications" link with its unread count. Their views are in `Views/Shared/Components/...`. |
| 4 | **Sessions** | `AddSession` + `UseSession`. The session remembers the sender's last expiry preset and one-time choice (pre-selected on the next visit to *Create a link*), counts the links created in the current browser session (shown in the success message), and keeps the IDs of the links created in this session. |
| 5 | **SignalR (notifications)** | `Hubs/NotificationHub.cs` at `/hubs/notifications`. When a link is opened or expires, the owner gets a live toast, the nav badge updates, the dashboard refreshes, and a row appears on the Notifications page. Notifications are also saved in the database. Anonymous senders who keep the Create page open get a live "your link was opened" message: they prove ownership with a secret manage token returned only to them. |
| 6 | **All previous tasks** | All Deliverable 2/3 features are kept: Identity registration/login/logout, AJAX email check, client validation, the expiry dropdown, `$.ajax`/`$.get`/`$.post`, repository interfaces + DI, the Dapper summary repository, layout sections, the IIS `web.config` and the publish profile. |
| 7 | **Azure deployment (Student account)** | Config made Azure-ready: the DB path is configurable through the connection string (its folder is created automatically), and Data Protection keys can be persisted (`DataProtection:KeysPath`) so logins survive restarts. Step-by-step guide: **`AZURE_DEPLOYMENT.txt`** (delivered alongside this ZIP). |
| 8 | **Cache (in-memory cache)** | `AddMemoryCache()` + `IMemoryCache`. `CachedShareLinkSummaryRepository` decorates the Dapper summary repository (60 s TTL). The unread notification count is cached (5 min TTL). Both are removed immediately (`CacheKeys.InvalidateUser`) when links are created, opened, revoked or expired, or when notifications are read. |

Also from the project description's "Extras":
- **Rate limiting**: create = 10/min per IP, open = 30/min per IP (HTTP 429 with a JSON message).
- **Background cleanup service**: `ExpiredLinkCleanupService` runs at startup and every 60 s (`Cleanup:IntervalSeconds`).

### Security design (short)

- The key is a random 256-bit AES key generated in the browser. It is placed after `#` and removed from the address bar after reveal.
- The server stores a **key check** (SHA-256 of the key). This lets it refuse an incomplete or wrong link **without burning** a one-time view. It cannot be used to recover the key.
- One-time links are consumed with a single conditional `UPDATE … WHERE IsConsumed = 0`, so two simultaneous opens cannot both get the content.
- Link IDs are 128-bit random, URL-safe tokens. Pages are sent with `Cache-Control: no-store` and `Referrer-Policy: no-referrer`.
- Opening `/s/{id}` does **not** consume the link. The receiver must click **Reveal**, so chat-app link previews and bots can't burn a one-time link.

## Adaptations (where a milestone was adapted to fit SafeSend)

- **"50% complete"** isn't a feature by itself. I read it as "the core project must be working", so the full create → share → reveal → self-destruct flow was implemented. Remaining ideas for later: link passwords, a QR code, and a configurable view count greater than 1.
- **"Server deletes the record after first view"**: for **anonymous** links the whole record is deleted after viewing or expiry. For **registered users** only the encrypted content is deleted, and the metadata row (title, dates, status) is kept so it can appear in *My links* as Viewed, Expired or Revoked. That dashboard is a project requirement, which is why the row stays.
- **Sessions**: SafeSend senders don't need an account, so the session is used for sender preferences and per-session activity rather than for login state (Identity cookies already handle login).
- **SignalR**: notifications are sent to **registered owners** (persistent and live). Anonymous senders get live updates **while the Create page stays open**, since they have no account to store notifications against.
- **Azure deployment**: the deployment itself must be done from your own Azure Student account, so I made the app Azure-ready and wrote the full step-by-step guide.
- **Expiry time zone fix**: the browser now also sends the expiry in UTC, so links expire at the right time even when the server runs in UTC (as on Azure).
- **Dates**: the share-link repository moved from Dapper to EF Core (through the generic repository). Dates are stored in exactly the same ISO-8601 UTC text format as Deliverable 3, so old rows stay compatible. The dashboard summary query still uses Dapper.
- **Legacy Deliverable 3 rows**: records created in Deliverable 3 were metadata only (no content), so they still appear in the dashboard but have no openable link.

## UI additions (all built from the existing styles, colors and components)

The layout, color scheme and existing pages are unchanged. New or changed elements:

1. **Nav: "Notifications" link + unread count pill** (logged-in users only). The pill uses the existing ink color `#17181b`.
2. **Toast notifications** (bottom-right). They use the existing dark CTA color `#202521` and Arial.
3. **Create page: "Your secure link" field + "Copy link" button**, shown after creation. It uses the existing `.field`, `.form-control` and `.button-quiet` styles.
4. **Create page text updates**: the button now reads "Create secure link ↗"; the file hint, the one-time description and the scope note now describe the real behavior; and the reminder panel has a third tip.
5. **Receiver page (`/s/{id}`)**: same `simple-state` layout as before, plus a **Reveal content** button and a revealed panel (read-only message box + download button) using the existing form styles. There is also a matching "This link has expired." state.
6. **New page: Notifications** (`/Notifications`). It is built entirely from the dashboard components (`dashboard-section`, `table-card`, `status-badge`) and has a "Mark all as read" button.
7. **Dashboard**: a new status value **Viewed**, which uses the existing `status-muted` badge. The disclaimer text was updated.

New CSS is a small block at the end of `wwwroot/css/site.css`, marked "Deliverable 4 additions".

## Project structure (new files in **bold**)

```
Controllers/   Account, Dashboard, Home, Share, **Notifications**
Data/          ApplicationDbContext (now maps ShareLinks + Notifications), ShareLinkDbInitializer (adds upgrade logic), **UtcDateConverter**
Hubs/          **NotificationHub**
Models/        ShareLink (extended), CreateShareLinkViewModel (extended), **Notification**, **OpenShareRequest**, ...
Repositories/  **IRepository<T>**, **Repository<T>**, IShareLinkRepository (extends IRepository<ShareLink>), ShareLinkRepository,
               ShareLinkSummaryRepository (Dapper), **CachedShareLinkSummaryRepository**, UserRepository
Services/      **NotificationService**, **ExpiredLinkCleanupService**, **CacheKeys**, **SecureTokens**
ViewComponents/ **DashboardStatsViewComponent**, **NotificationBellViewComponent**
Views/         Shared/Components/**DashboardStats**, **NotificationBell**; **Notifications/Index**; Share/Create + ViewLink (updated)
wwwroot/js/    site.js (adds a real-time module), **safesend-crypto.js**
wwwroot/lib/   **signalr/signalr.min.js** (official @microsoft/signalr 8.0.7 browser client, MIT)
```

## Configuration (`appsettings.json`)

| Key | Default | Meaning |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | `Data Source=safesend.db` | SQLite file. On Azure: `Data Source=/home/data/safesend.db` |
| `SafeSend:MaxPayloadBytes` | `6291456` (6 MB) | Max encrypted size per link |
| `SafeSend:MaxExpiryDays` | `30` | Longest allowed expiry |
| `Cleanup:IntervalSeconds` | `60` | Background cleanup interval |
| `DataProtection:KeysPath` | *(empty)* | Folder for persisted auth keys. On Azure: `/home/data/keys` |

## Test report

**Honest note on the environment.** My build environment had the .NET SDK and the full ASP.NET Core framework, but the NuGet package server was **blocked**. That means I could not download Entity Framework Core, Identity.EntityFrameworkCore, Dapper or Microsoft.Data.Sqlite. Because of that, **I could not run the full application with a real database here**. What I did instead, and the results:

| Area | What was tested | Result |
|---|---|---|
| Full compile (C# + every Razor view) | Whole project compiled against the real ASP.NET Core framework (SignalR, rate limiting, sessions, view components, Identity, MVC, Razor). The four blocked libraries were replaced by compile-only stubs that copy their public signatures; the stubs are **not** in this ZIP. | ✅ Build succeeded, 0 warnings in project code |
| Browser encryption (`safesend-crypto.js`) | Text round-trip (Unicode), 3 MB binary file round-trip, key/IV/key-check formats, wrong key fails, truncated key rejected, tampered ciphertext rejected, unique keys/IVs | ✅ 8/8 |
| Server helpers (C#, real runtime) | Token generation and uniqueness, constant-time compare, base64/IV/size validation, UTC date storage format (compatible with D3 rows), sort order, link status logic (Active/Expired/Viewed/Revoked) | ✅ 20/20 |
| SQL (SQLite) | Upgrading a Deliverable 3 database (columns added, idempotent, old row kept), Notifications table, unique PublicId, dashboard summary counts with viewed/revoked/expired links, date comparisons | ✅ 7/7 |
| Client flows (simulated browser, jsdom) | Session preset applied, form validation, link generated with key after `#`, plaintext cleared, **server never receives plaintext or key**, missing key blocked, wrong key does not burn the view, receiver decrypts, key removed from URL, second open shows expired, file share (200 KB) with download, multi-view link opens twice | ✅ 15/15 |
| Real-time client | Bundled SignalR client loads, real-time module starts and handles connection failure, toast renders, unread badge updates/hides | ✅ 5/5 |
| JavaScript syntax | All page scripts + `site.js` + `safesend-crypto.js` | ✅ 6/6 |
| **Not run here** | Live app with real EF Core/SQLite: registration/login, creating links through the server, the dashboard, revoke, SignalR server push, the cleanup service, rate limiting, IIS/Azure publish | ⚠️ Needs a run on your machine (checklist below) |

### Please run this checklist on your PC (≈10 minutes)

- [ ] `dotnet build` succeeds, and `dotnet run` starts without errors.
- [ ] Register a new account (custom display name accepted); the duplicate-email AJAX message appears.
- [ ] Create a one-time text link, open it in a private window, click Reveal, and the text appears. Reload it: "This link has expired."
- [ ] Create a non-one-time link with a file; open it twice and download the file both times.
- [ ] While logged in, keep **My links** open in one tab and open your link in another browser: a toast appears, the bell count increases, and the dashboard shows "Viewed".
- [ ] Notifications page: the new item appears live; "Mark all as read" sets the count to 0.
- [ ] Revoke an active link: the status becomes Revoked and opening it shows "expired".
- [ ] Create a link with a 1-hour preset, then reopen *Create a link*: "1 hour" is pre-selected (session).
- [ ] Create a link that expires in 1–2 minutes. Within about a minute of expiry, you get an "expired" notification (cleanup service).
- [ ] Click Create very fast more than 10 times in a minute: you get a "Too many requests" message (rate limiting).
- [ ] `dotnet publish -c Release` succeeds; deploy to Azure using `AZURE_DEPLOYMENT.txt`.

## Previous deliverables (kept)

- **Deliverable 2**: MVC structure, Identity registration/login, layout, SQLite, Dapper repositories, DI.
- **Deliverable 3**: AJAX (`$.ajax`, `$.get`, `$.post`), expiry dropdown, repository interfaces, Identity customization, layout sections, IIS deployment.

### Local IIS deployment (from Deliverable 3, still valid)

1. Install the .NET 9 Hosting Bundle and enable IIS with the ASP.NET Core Module.
2. `dotnet publish -c Release -o .\publish`
3. In IIS Manager, create a site pointing to the `publish` folder. Turn on **WebSocket Protocol** (Windows Features → IIS → Application Development) so SignalR can use WebSockets.
4. Give the App Pool identity write permission on the folder that contains `safesend.db`.
