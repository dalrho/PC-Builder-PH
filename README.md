# PC Builder PH

A .NET 10 Blazor app for assembling a desktop PC from a locally maintained Philippine parts catalog. It checks component compatibility, estimates power and performance, lists manually maintained prices, and supports budget suggestions, build comparison, text export, and share links.

## Run locally

Prerequisites: .NET 10 SDK.

```sh
dotnet restore PcBuilder.sln
dotnet run --project src/PcBuilder.Web/PcBuilder.Web.csproj
```

Open the URL printed by `dotnet run` (the included `http` launch profile uses `http://localhost:5000`). The catalog loads from CSV at startup. Catalog validation findings are available at `/data-check` only in Development mode.

## Main routes

- `/` — select parts and review compatibility, price, power, and performance estimates.
- `/parts/gpu` — browse and filter catalog parts; change `gpu` to another category slug.
- `/parts/{category}/{id}` — part details and retailer offers.
- `/budget` — request a priced build suggestion for a budget and use case.
- `/compare` — compare up to three builds saved in the current browser tab.
- `/b/{code}` — read-only shared build preview; copying it to the builder is an explicit action.
- `/credits` — catalog and image attributions.
- `/data-check` — development-only CSV validation details for maintainers.

## Catalog maintenance

Edit the CSV files in `src/PcBuilder.Web/Data`. Category files contain the product records; `prices.csv` contains store offers; `stores.csv` contains store metadata. Keep part IDs stable, use the documented headers, and retain manufacturer specification and image-source references. Product image assets are local under `src/PcBuilder.Web/wwwroot/images/parts`.

Prices and stock are manually maintained, not fetched live. Record the date checked and use a retailer-owned URL when an exact listing is available. A generic store link should be identified as such and its availability should not be treated as independently verified. Review startup validation at `/data-check` while running in Development, and review the source credits at `/credits`.

## How estimates work

Compatibility is evaluated by the Core R1–R11 rules. Power and performance figures are simplified estimates based on catalog specifications and the benchmark snapshot recorded in `DECISIONS.md`; they are not guarantees of real-world results. Listed prices may be stale, and out-of-stock offers can appear as fallback prices. Confirm stock and price with the retailer before purchase.

Build and comparison snapshots use browser `sessionStorage`, so they are local to the current tab. Share links encode selected part IDs; the recipient sees current catalog data, not the sender's saved price snapshot. There are no accounts, catalog database, checkout, or live retailer integrations.

## Render Data Protection key storage

The app can persist ASP.NET Core Data Protection keys in a private Supabase Postgres schema so antiforgery tokens survive Render container restarts. This database connection is server-only and is separate from catalog and build storage. Before enabling it, apply `supabase/migrations/20261207120000_data_protection_keys.sql`, then set these Render environment secrets:

- `ConnectionStrings__DataProtection` — the Supabase **Session pooler URI** (port `5432`). The app converts this URI to Npgsql settings and requires TLS. If you replace the dashboard's password placeholder yourself, percent-encode reserved URI characters.
- `DataProtection__CertificatePfxBase64` — base64-encoded PFX certificate with its private key.
- `DataProtection__CertificatePassword` — the PFX password.

Do not commit or share these values in chat. Without the connection string, keys remain in the container's default ephemeral store; with the connection string but without the certificate, keys persist but are not encrypted by the app before database storage.
