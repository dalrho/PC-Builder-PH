# Prioritized Task Queue

> **Current task source:** [IMPLEMENTATION-ROADMAP.md](IMPLEMENTATION-ROADMAP.md). This file preserves the original project-brief milestones and their historical completion notes. Use the roadmap for priorities under the revised Supabase and deployment criteria.

This is the canonical project queue. Priorities reflect the supplied project requirements and dependency order. `Pending` means approved by the project brief but not started. User suggestions outside the brief should be added under a separate Suggestions section until approved.

## P0 — Setup

1. **Create the solution and project skeleton** — Complete
   - Affected paths: `PcBuilder.sln`, `src/PcBuilder.Core`, `src/PcBuilder.Data`, `src/PcBuilder.Web`, `tests/PcBuilder.Tests`.
   - Dependencies: architecture baseline (complete).
   - Acceptance: projects target .NET 10, dependencies follow the documented direction, Web uses Interactive Server, and the solution builds.
2. **Implement Core models and catalog CSV contract** — Complete
   - Affected paths: `src/PcBuilder.Core`, `src/PcBuilder.Web/Data`.
   - Dependencies: solution skeleton.
   - Acceptance: models cover all eight part categories, price offers, stores, builds, slots, and rule results; initial CSVs use the documented headers and stable IDs.
3. **Implement CSV loading and validation with empty schema files** — Complete
   - Affected paths: `src/PcBuilder.Data`, `src/PcBuilder.Web/Data`, `tests/PcBuilder.Tests`.
   - Dependencies: Core models and CSV contract.
   - Acceptance: startup loads all CSVs once; validation catches fatal errors and reports warnings; all ten CSV schema files match the documented columns.

## P1 — Catalog

4. **Add three verified starter products per category** — Complete
   - Affected paths: `src/PcBuilder.Web/Data`, `src/PcBuilder.Web/wwwroot/images/parts`.
   - Dependencies: loader and validation.
   - Acceptance: each category has three real products with manufacturer specification and image sources and at least one Philippine store listing; any price and image gaps appear as validation warnings.
   - Completion: the initial 24 products have manufacturer specification references and DynaQuest offers. Offers were checked 2026-12-02 and are marked out of stock where DynaQuest showed unavailable/backorder status. Local assets and benchmark provenance are maintained in the catalog and this decision log.
5. **Expand product catalog to 10–15 verified products per category** — Complete
   - Affected paths: `src/PcBuilder.Web/Data`, `src/PcBuilder.Web/wwwroot/images/parts`.
   - Dependencies: loader and validation.
   - Acceptance: target catalog contains roughly 80–120 sourced products, valid prices/store links, local images, and required attribution metadata.
   - Completion: each category contains 10 entries (80 total), each with a manufacturer specification reference. All 56 additions have locally stored, product-specific image files with direct image-source attribution, and all 14 added CPU/GPU rows have PassMark-based normalized scores. The price book has 80 offers total and covers all 56 additions. 52 addition offers were checked against exact retailer listings on 2026-12-02. The project maintainer supplied prices for the remaining four on 2026-12-04; generic retailer links were used as requested, and their availability was assumed from the user's present-tense price report.
## P2 — Build page

6. **Implement BuildState, session storage, the case template, and part picker** — Complete
   - Affected paths: `src/PcBuilder.Web/Services`, `src/PcBuilder.Web/Components`.
   - Dependencies: loaded catalog and price book; compatibility integration follows in the next milestone.
   - Acceptance: eight slots can be selected/replaced/removed; state survives refresh in the current tab and does not access storage during prerendering; the case layout and empty slots communicate the required part.
   - Completion: the root route uses the mockup's case-frame layout and live catalog selectors. Slot-to-part IDs restore from and save to the current tab's sessionStorage after interactive rendering; removed catalog IDs remain visible and removable. Listed prices and CPU/GPU power estimates update with selections.

## P3 — Rules

7. **Implement compatibility rules R1–R11 and tests** — Complete
   - Affected paths: `src/PcBuilder.Core`, `tests/PcBuilder.Tests`.
   - Dependencies: Core models and representative catalog data.
   - Acceptance: each rule returns pass/note/error/waiting as specified, has passing and failing coverage, and the picker can hide or explain incompatible parts.
   - Completion: all eleven Core rules are connected to the builder status panel. Focused tests cover pass/error outcomes, note/waiting states, connector variants, and clearance behavior.
8. **Implement power estimation and recommended PSU size** — Complete
   - Affected paths: `src/PcBuilder.Core`, tests, Web status components.
   - Dependencies: Core models and compatibility engine.
   - Acceptance: estimates use the specified formula and PSU sizes; rounding and rule thresholds have targeted coverage; the UI presents a visual gauge.
   - Completion: Core calculates estimated load and the next standard PSU size with 30% headroom; the builder gauge and R9 use the same estimate. Tests cover max-power fallback, headroom rounding, unsupported load range, and incomplete inputs.

## P4 — Prices and pages

9. **Implement price selection and build totals** — Complete
   - Affected paths: `src/PcBuilder.Core`, `src/PcBuilder.Data`, Web status components, tests.
   - Dependencies: offers and loaded catalog.
   - Acceptance: totals use cheapest in-stock prices, fall back to cheapest out-of-stock, mark missing prices incomplete, and show store, update date, and store-owned URL.
   - Completion: Core `PriceSelector` applies the same stock-first/lowest-price fallback to browse cards, builder slots/totals, and the shared header. Missing offers are excluded from the subtotal and clearly mark the total incomplete. Details list each offer with store, availability, check date, price, and retailer-owned URL. Focused selector tests cover in-stock preference, out-of-stock fallback, and missing offers.
10. **Implement Browse, Part Details, Credits, and Data Check pages** — Complete
   - Affected paths: `src/PcBuilder.Web/Components`, shared components and services.
   - Dependencies: complete catalog, offers, validator results.
   - Acceptance: category tabs/search/filters/sort work; details show specs and offers; credits list sources; validation results are understandable.
   - Completion: responsive category browse filters/cards and sourced part detail/offer layouts are implemented. Credits lists retailer and per-product specification/image references. Data Check summarizes startup validation counts and findings; its navigation link and route are available only in Development mode.

## P5 — Scoring

11. **Implement performance scoring and bottleneck estimates** — Complete
   - Affected paths: Core, catalog score fields, Web gauges, tests, `DECISIONS.md`.
   - Dependencies: benchmark source decision and CPU/GPU scores.
   - Acceptance: use-case weights and penalties match the brief; thresholds are tested; results are labeled as estimates.
   - Completion: PassMark CPU Mark and G3D Mark sources are documented; all CPU/GPU catalog entries are normalized to the strongest benchmarked catalog model of each type. Core applies the required use-case weights, memory/storage penalties, clamp, and bottleneck thresholds. The builder has a use-case selector, score gauge, and estimate message.
## P6 — Extras

12. **Implement Budget mode** — Complete
    - Affected paths: Core planner/configuration, Web Budget page, tests.
    - Dependencies: compatibility, prices, performance scores.
    - Acceptance: budget allocations and selection order match the brief; final builds pass compatibility or show the cheapest compatible over-budget result.
    - Completion: added a Core planner and `/budget` page with the specified gaming split, configurable editing/office splits, compatibility-aware slot ordering, score/price selection, remaining-budget carry, GPU upgrade pass, cheapest compatible fallback, and a button to copy a complete suggestion into the active tab's builder. The fallback considers parts with listed prices and reports when the cheapest compatible option exceeds the entered budget.
    - Verification: 2 BudgetPlanner tests cover an in-budget compatible build and a too-low budget; the full test suite passes.
13. **Implement Compare, text export, and share links** — Complete
    - Affected paths: Core ShareCodec, Web state/services/pages, tests.
    - Dependencies: BuildState and catalog.
   - Acceptance: up to three tab-scoped builds compare; list and share actions work; shared view is read-only; removed IDs are handled.
   - Completion: the builder saves up to three named snapshots in the current tab's sessionStorage. `/compare` lists and compares all eight slots, price totals, offer states, and compatibility results; builds can be removed, exported as `.txt`, or shared with a copied link. `/b/{code}` decodes a fixed-order eight-slot share code into a read-only view, identifies removed catalog IDs, and offers an explicit copy-to-builder action. Text export includes component IDs/names, listed prices and sources, completeness, compatibility results, and the share link. Solution build succeeds; automated tests were not run in this implementation pass.

## P7 — Finish

14. **Complete targeted tests and responsive/accessibility review** — Deferred
    - Affected paths: test project and Web UI.
    - Dependencies: feature implementation.
   - Acceptance: specified unit tests pass; keyboard labels, contrast, and non-color status cues meet requirements. The user deprioritized manual viewport checks at 390, 768, and 1440 px in favor of deployment.
   - Completion so far: added visible keyboard focus, larger touch targets and compact status text, explicit active-page navigation semantics, reduced-motion handling, and a narrow-screen case-canvas scroll hint. Static source review and solution build are complete. Automated tests remain unrun and are deferred.
15. **Prepare project documentation and demo script** — Complete
    - Affected paths: `README.md`, architecture/decision docs, demo materials.
    - Dependencies: working application and verified catalog.
   - Acceptance: setup, data maintenance, known limitations, source credits, and demo steps reflect the implementation.
   - Completion: added a root README with setup, routes, catalog maintenance, estimate limitations, and links to project docs; added a 5–7 minute walkthrough at `docs/DEMO-SCRIPT.md`.

## P8 — Deployment (current user priority)

16. **Make the deployed Blazor app interactive** — Complete
    - Affected paths: `src/PcBuilder.Web/PcBuilder.Web.csproj`, `src/PcBuilder.Web/Program.cs`, `Dockerfile`, `render.yaml`.
    - Acceptance: Render serves the .NET 10 app and `/_framework/blazor.web.js` successfully on the free plan.
    - Completion: the Docker restore-before-source order omitted .NET 10's implicit framework assets package. Set `RequiresAspNetWebAssets` to `true`; verified the actual Docker image contains the script and returns HTTP 200. The user confirms the deployed app works. Commit `756886e`.
17. **Reconcile project architecture with the revised criteria** — Complete
    - Affected paths: `ARCHITECTURE.md`, `DECISIONS.md`, `docs/TASKS.md`, `README.md`.
    - Completion: Supabase is the deployed persistent store; CSVs are the reviewed/import source; anonymous catalog reads, administrator-only catalog writes, and owner-only build CRUD are documented. The direct PostgreSQL URI is limited to trusted import and Data Protection use.
18. **Create Supabase schema, RLS, and repeatable catalog import** — Complete
    - Affected paths: `supabase/migrations/20261207140000_catalog_and_builds.sql`, `src/PcBuilder.Web/Infrastructure/CatalogImportCommand.cs`.
    - Acceptance: migration creates related catalog/build tables and policies; anonymous catalog reads work, anonymous catalog writes fail, and saved-build CRUD is owner-scoped; importer can be rerun without duplicates.
    - Completion: project maintainer applied the migration and imported the catalog; after correcting the importer path, the database counts and live app load were confirmed.
19. **Use Supabase for runtime catalog reads** — Complete
    - Affected paths: `src/PcBuilder.Data`, `src/PcBuilder.Web/Services`, catalog pages, Render configuration.
    - Dependencies: migration applied and catalog imported; Supabase URL and public anon key configured.
    - Completion: startup now loads categories, parts, specifications, stores, and offers asynchronously from Supabase REST when `Catalog:Provider=Supabase`; CSV remains the default local provider. The reader uses the public publishable/legacy anon key in `apikey`, checks all categories and nonempty products, and validates local image/data references.
    - Completion: Render is configured and project maintainer confirms the deployed app loads catalog data from Supabase.
20. **Implement Supabase Auth and saved-build CRUD** — Implemented; deploy and live verification pending
    - Affected paths: `src/PcBuilder.Data/Auth`, `src/PcBuilder.Data/Builds`, account/saved-build pages, builder, cookie auth configuration.
    - Completion: email sign-up/sign-in/sign-out use Supabase Auth; access tokens stay in a protected HttpOnly cookie; authenticated build list/create/rename/delete calls send the user's JWT; database policies enforce ownership; builder offers an account save action.
    - Follow-up: sign-up errors now map common Supabase responses to actionable guidance (disabled sign-ups, existing email, rejected password/email, and rate limits) instead of hiding all causes behind one generic message.
    - Follow-up: centered the account form and distinguished email-send limits and unauthorized recipients from general request throttling.
    - Current maintainer action: configure Supabase Auth Site URL, push/deploy these changes, create/sign into an account, and exercise create/read/update/delete against the live project. Session cookie lasts for the Supabase access-token lifetime; saved records remain persistent.
21. **Verify focused RLS behavior for catalog reads and saved-build ownership** — Script ready; live verification pending
    - Affected paths: `scripts/verify-supabase-rls.sh`, `docs/SUPABASE-RLS-CHECK.md`.
    - Dependencies: deployed Supabase schema, public key, and two ordinary test accounts.
    - Acceptance: anonymous users can read catalog data but cannot update it; one signed-in user can create, read, update, and delete their own build while a second user cannot read or mutate that build or its items.
    - Scope: admin catalog editing and admin-role verification are excluded from the classroom requirements.
22. **Complete async feedback and responsive/accessibility review** — Deferred
    - Affected paths: Web pages/components.
    - Dependencies: feature implementation.
    - Acceptance: review loading/validation/empty/success/failure feedback and inspect at agreed viewports with keyboard and screen-reader access. Defer until required by the classroom rubric.
23. **Persist Data Protection keys across Render restarts** — Implementation complete; live verification pending
    - Affected paths: `src/PcBuilder.Web/Program.cs`, `src/PcBuilder.Web/Infrastructure/DataProtectionKeyContext.cs`, `supabase/migrations/20261207120000_data_protection_keys.sql`.
    - Acceptance: keys survive Render restarts and remain server-side. Application-level PFX encryption is optional for this classroom project; the direct database URI stays private in Render.

## Suggestions

None recorded. New suggestions should be assessed for priority and dependency, and remain unapproved until the user asks to implement them.

## Completed

- Separate the account sign-in and account-creation views; sign-in is shown first and links to “Create new account” — Complete.
- Center the sign-in/create-account form and clarify Supabase Auth email-rate-limit errors — Complete.
- UI follow-up: global search is shown only on `/parts`; the builder's selected-parts count and `/8` label are centered together in the progress circle.

- Create the initial architecture, decision, and task documentation before generating source code — Complete.
- Create the .NET 10 solution and project skeleton, Core models, CSV schemas, loader, startup validation, and package references — Complete.
- Build the solution and pass the four targeted loader/validator tests — Complete.
- Source and enter three starter products in each category (24 total), with dated DynaQuest offers marked out of stock — Complete.
- Implement Budget mode and add its configuration, UI, and Core planner — Complete.
- Implement Compare, text export, and share links — Complete; build snapshots are tab-scoped, share previews are read-only, and missing catalog IDs remain visible.
- Expand the catalog to 10 entries per category — Complete; all 56 additions have local images, CPU/GPU scores, and a price entry. Four prices were supplied by the project maintainer with generic retailer links on 2026-12-04; their availability status is assumed and needs product-page confirmation.
- Implement the case-layout builder, catalog-backed part selection, and tab-scoped session persistence — Complete.
- Improve keyboard focus, touch targets, narrow-screen guidance, and reduced-motion support; document setup and a project demo — Complete.
- Prepare the free Render deployment configuration and document the handoff steps — Complete; public deploy remains pending.
