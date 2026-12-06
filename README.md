# PC Builder PH

A .NET 10 Blazor app for assembling a desktop PC from a locally maintained Philippine parts catalog. It checks component compatibility, estimates power and performance, lists manually maintained prices, and supports budget suggestions, build comparison, text export, and share links.

## Run locally

Prerequisites: .NET 10 SDK.

```sh
dotnet restore PcBuilder.sln
dotnet run --project src/PcBuilder.Web/PcBuilder.Web.csproj
```

Open the URL printed by `dotnet run` (the included `http` launch profile uses `http://localhost:5000`). The catalog loads from CSV at startup. Catalog validation findings are available at `/data-check` only in Development mode.

## Free demo deployment

The repository includes a Dockerfile and Render Blueprint for a free Render web service. To publish it, first commit and push the application files and local image assets to the connected GitHub repository. Then in Render choose **New → Blueprint**, connect this repository, and apply the `render.yaml` Blueprint. Render will build the container and provide an `onrender.com` URL. The Blueprint selects the Free plan and Production environment; `/data-check` is therefore hidden from the public site.

Render's free service sleeps after 15 minutes without traffic and may take about a minute to wake. The service has no persistent disk; this app only reads its shipped catalog files and keeps build state in the visitor's browser tab. Free usage is subject to workspace limits. Render documents that excess outbound bandwidth can incur charges, so check current workspace usage and billing settings before sharing the site widely. This is suitable for a school/demo deployment rather than an always-on production service. See [Render's free service limits](https://render.com/docs/free) and [web service setup](https://render.com/docs/web-services).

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

Build and comparison snapshots use browser `sessionStorage`, so they are local to the current tab. Share links encode selected part IDs; the recipient sees current catalog data, not the sender's saved price snapshot. There are no accounts, database, checkout, or live retailer integrations.

## Project notes

- [Project architecture](ARCHITECTURE.md)
- [Architecture decisions and source notes](DECISIONS.md)
- [Prioritized work queue](docs/TASKS.md)
- [Demo script](docs/DEMO-SCRIPT.md)
