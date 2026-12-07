# PC Builder PH

A .NET 10 Blazor app for assembling a desktop PC from a Philippine parts catalog. It checks component compatibility, estimates power and performance, lists manually maintained prices, and supports budget suggestions, build comparison, text export, and share links. Supabase can serve as the deployed catalog provider; CSV remains the local default.

## Run locally

Prerequisites: .NET 10 SDK.

```sh
dotnet restore PcBuilder.sln
dotnet run --project src/PcBuilder.Web/PcBuilder.Web.csproj
```

Open the URL printed by `dotnet run` (the included `http` launch profile uses `http://localhost:5000`). The local CSV provider loads catalog data at startup. Catalog validation findings are available at `/data-check` only in Development mode.

## Main routes

- `/` — select parts and review compatibility, price, power, and performance estimates.
- `/parts/gpu` — browse and filter catalog parts; change `gpu` to another category slug.
- `/parts/{category}/{id}` — part details and retailer offers.
- `/budget` — request a priced build suggestion for a budget and use case.
- `/compare` — compare up to three builds saved in the current browser tab.
- `/account` — create an account or sign in through Supabase Auth.
- `/saved-builds` — read, rename, load, and delete builds saved in Supabase.
- `/b/{code}` — read-only shared build preview; copying it to the builder is an explicit action.
- `/credits` — catalog and image attributions.
- `/data-check` — development-only CSV validation details for maintainers.

## Catalog maintenance

Edit the CSV files in `src/PcBuilder.Web/Data`. Category files contain the product records; `prices.csv` contains store offers; `stores.csv` contains store metadata. Keep part IDs stable, use the documented headers, and retain manufacturer specification and image-source references. Product image assets are local under `src/PcBuilder.Web/wwwroot/images/parts`.

Prices and stock are manually maintained, not fetched live. Record the date checked and use a retailer-owned URL when an exact listing is available. A generic store link should be identified as such and its availability should not be treated as independently verified. Review startup validation at `/data-check` while running in Development, and review the source credits at `/credits`.

## How estimates work

Compatibility is evaluated by the Core R1–R11 rules. Power and performance figures are simplified estimates based on catalog specifications and the benchmark snapshot recorded in `DECISIONS.md`; they are not guarantees of real-world results. Listed prices may be stale, and out-of-stock offers can appear as fallback prices. Confirm stock and price with the retailer before purchase.

The active builder and comparison snapshots use browser `sessionStorage`, so they are local to the current tab. Signed-in users can also save builds to Supabase; those records persist across browser sessions and are scoped by RLS to their owner. Share links encode selected part IDs; the recipient sees current catalog data, not the sender's saved price snapshot. There are no checkout or live retailer integrations.

## Supabase schema and catalog import

The versioned SQL migration [`supabase/migrations/20261207140000_catalog_and_builds.sql`](supabase/migrations/20261207140000_catalog_and_builds.sql) creates category, part, store, price offer, role, saved build, and build-item tables. It enables RLS, permits anonymous catalog reads, denies anonymous catalog writes, and restricts saved builds to their owner. The schema retains an admin-only policy for catalog writes, but this classroom scope does not include an admin catalog editing interface or require provisioning an admin account. Run the migration in the Supabase SQL Editor as the project owner before importing.

The importer reads the maintained CSV files and transactionally upserts them. Re-running it updates matching rows without duplicates; it does not delete database rows missing from the CSV. Set a direct PostgreSQL session-pooler URI only in a local environment variable named `SUPABASE_IMPORT_CONNECTION_STRING`, then run:

```sh
dotnet run --project src/PcBuilder.Web -- --import-catalog
```

Do not commit the URI, use it in browser code, or use it for end-user CRUD. Runtime catalog API access uses the Supabase URL and public publishable/anon key with RLS.

### Enable Supabase catalog reads on Render

After the migration and catalog import are complete, add these environment variables to the Render web service and deploy:

- `Catalog__Provider` = `Supabase`
- `Supabase__Url` = the project URL, such as `https://<project-ref>.supabase.co`
- `Supabase__PublishableKey` = the project's public publishable key. For a project still using the legacy key, `Supabase__AnonKey` is also accepted.

The runtime reader sends the public key in Supabase's `apikey` header and does not use the direct database URI. It validates that all eight categories and at least one part are returned before the app starts. The default local provider remains `Csv` until explicitly changed.

For email sign-up, configure Supabase **Authentication → URL Configuration** with the deployed app as the Site URL (for example `https://pc-builder-ph.onrender.com`). The app uses a protected, HttpOnly authentication cookie containing the current Supabase access token; the cookie expires with that token, so users sign in again after it expires. Saved build data stays in Supabase.

Supabase Auth accounts are stored in its protected `auth` schema, not among the application tables in the `public` schema. Hosted projects require email confirmation by default. Supabase's built-in email service is for testing: it only sends to addresses belonging to the Supabase organization and currently allows two emails per hour across the project. For a classroom demo, either use an organization member's address, disable **Confirm email** under the Email provider settings (which treats submitted addresses as confirmed), or configure custom SMTP for other recipients. The account page distinguishes these email limits from general request throttling.

## Render Data Protection key storage

The app can persist ASP.NET Core Data Protection keys in a private Supabase Postgres schema so antiforgery tokens survive Render container restarts. This connection is separate from the public catalog API. Apply `supabase/migrations/20261207120000_data_protection_keys.sql`, then set these Render environment variables:

- `ConnectionStrings__DataProtection` — the Supabase **Session pooler URI** (port `5432`). The app converts this URI to Npgsql settings and requires TLS. If you replace the dashboard's password placeholder yourself, percent-encode reserved URI characters.
- `DataProtection__CertificatePfxBase64` — optional base64-encoded PFX certificate with its private key.
- `DataProtection__CertificatePassword` — optional PFX password.

Do not commit or share these values in chat. Without the connection string, keys remain in the container's default ephemeral store; with the connection string but without the optional certificate, keys persist but are not encrypted by the app before database storage.
