# PC Builder PH Implementation Roadmap

This is the current source of prioritized work. It supersedes the original implementation ordering where that ordering conflicts with the revised project criteria. The original project brief and architecture documents describe the earlier CSV-only scope and need revision as the Supabase design is finalized.

## Decisions confirmed

- Public visitors can read the PC catalog.
- Catalog changes require an authenticated administrator.
- Authenticated users can create, read, update, and delete their own saved builds.
- Supabase is the persistent database for the deployed application.
- No private key, database password, or Supabase service-role key may be committed to source or exposed in browser code.
- The existing Render deployment should remain free unless the project maintainer explicitly approves a paid resource.

## Completed UI follow-up

- Render the shared parts search only on `/parts`; other routes retain the brand and build total without an empty search column.
- Center the selected-parts count and `/8` label together inside the circular progress indicator.
- Show one account form at a time, default to sign-in, and link to account creation with a return link to sign-in.

## Priority 0 — Restore the deployed app

### 0.1 Resolve the `blazor.web.js` 404 — Complete

- **Scope:** Render deployment, Docker restore/publish, and framework asset delivery.
- **Evidence:** The deployed page returned 404 for `/_framework/blazor.web.js`, while CSS and app JavaScript loaded. The Dockerfile restored the Web project before copying its `.razor` source files. In .NET 10, that restore order can omit the implicit framework-assets package without failing the build.
- **Change made:** Set `RequiresAspNetWebAssets` to `true` in `src/PcBuilder.Web/PcBuilder.Web.csproj`. The app also keeps `UseStaticFiles()` as a physical-file fallback. An actual Docker build using the repository's restore-before-source order produced the script in the final runtime image, and an HTTP request returned 200 JavaScript.
- **Deployment verification:** The user reports that the deployed application now works. Fix commit: `756886e`.

### 0.2 Make antiforgery Data Protection keys survive restarts — Code ready; live verification pending

- **Scope:** ASP.NET Core Data Protection configuration and its key store.
- **Evidence:** Render logs say the antiforgery token references a key missing from the running container. The default key directory is under `/root/.aspnet/DataProtection-Keys`, which Render Free does not preserve across container destruction.
- **Decision:** Store the key ring in the Supabase Postgres database using ASP.NET Core's EF Core Data Protection provider. Keep it in the unexposed `app_private` schema and revoke access from `anon`, `authenticated`, and `PUBLIC`. Use a server-only Render connection string, and support a server-only X.509 PFX secret to encrypt keys before storage.
- **Code staged:** Added the EF/Npgsql context and conditional Data Protection registration. If configuration is absent, the app remains available and logs that key storage is ephemeral. Added `supabase/migrations/20261207120000_data_protection_keys.sql` for the private key table.
- **Needed from maintainer:** A Supabase project with the migration applied, plus Render environment secrets `ConnectionStrings__DataProtection`, `DataProtection__CertificatePfxBase64`, and `DataProtection__CertificatePassword`. Do not send these values in chat or commit them.
- **Acceptance:** Tokens issued before a Render restart remain decryptable afterward; the URI and keys remain server-side; the free deployment target is retained. Certificate encryption is optional for this classroom project and can be added later.

## Priority 1 — Reconcile architecture and schema

### 1.1 Record the revised architecture — Complete

- **Scope:** `ARCHITECTURE.md`, `DECISIONS.md`, `README.md`.
- **Completion:** Architecture and README now record Supabase as the deployed source of truth, CSVs as the reviewed import source, anonymous catalog reads, authenticated admin catalog writes, owner-only builds, and separation of the private database URI from RLS-protected app API access.

### 1.2 Define and migrate the Supabase schema — Implemented; project migration pending

- **Scope:** `supabase/migrations/`, seed/import tooling, schema documentation.
- **Candidate entities:** categories, parts, stores, price offers, builds, and build items. Store common part identity and category-specific specifications in a maintainable schema with foreign keys and validation constraints.
- **Completion:** `20261207140000_catalog_and_builds.sql` creates related tables, indexes, constraints, and RLS policies. `--import-catalog` transactionally upserts the 80 maintained products and 80 offers and is safe to rerun. The project owner still needs to run the migration and importer against the live Supabase project.
- **Security:** Anonymous access is read-only for catalog data. Catalog writes require an authenticated admin role. Build policies enforce `owner_id = auth.uid()` for each operation. Never grant public write access or use a service-role key in the client.

## Priority 2 — Implement persistent data access and CRUD

### 2.1 Add Supabase configuration and services

- **Scope:** `src/PcBuilder.Data`, `src/PcBuilder.Web/Services`, dependency injection and configuration.
- **Completion:** the typed catalog reader loads tables through Supabase REST using the URL and publishable/legacy anon key from environment configuration. It sends the key only in `apikey`, verifies required categories and nonempty product data, and pages continue consuming the catalog store rather than issuing HTTP requests from Razor components. Render configuration remains pending.

### 2.2 Import catalog data and replace runtime CSV reads

- **Scope:** import utility/migration, catalog services, catalog pages.
- **Completion:** the startup provider can load categories, parts/specifications, stores, and offers asynchronously from Supabase while retaining CSV as the local default. To enable production, set `Catalog__Provider=Supabase`, `Supabase__Url`, and `Supabase__PublishableKey` in Render and deploy. End-to-end live verification is pending maintainer deployment.

### 2.3 Implement authenticated saved-build CRUD

- **Scope:** Supabase Auth integration and saved-build UI/services.
- **Status:** Saved-build CRUD and Supabase email auth are implemented. Admin catalog editing is out of scope for the classroom requirements.
- **Implemented:** `/account` signs up/signs in through Supabase Auth; Supabase access JWT is held in a protected HttpOnly cookie; `/saved-builds` lists, renames, loads, and deletes the current user's builds; the builder can create a persistent build. All build API calls include the user's JWT so the existing RLS policies enforce ownership.
- **Acceptance still pending:** Deploy and exercise saved-build CRUD with two ordinary accounts, verify anonymous catalog read/write behavior, and confirm persisted records remain available across sessions.

## Priority 3 — Meet frontend and code-quality criteria

### 3.1 Add async feedback and validation — Deferred

- **Scope:** Budget Mode, catalog maintenance forms, authentication, and saved-build actions.
- **Acceptance:** Long-running actions show pending state; invalid input has field-level feedback; empty, success, and failure states are clear and actionable; repeated submissions are prevented while an operation is pending.

### 3.2 Complete responsive/accessibility review — Deferred

- **Scope:** main builder, catalog, Budget Mode, admin forms, compare screens.
- **Acceptance:** Verify at 390 px, 768 px, and desktop width; fix overflow, unusable controls, and layout breakage; retain keyboard and screen-reader access.

## Priority 4 — Security and end-to-end verification

- Test database migrations from an empty project and repeat the catalog import.
- Run `scripts/verify-supabase-rls.sh` to verify anonymous catalog reads and denied catalog writes, plus owner-only saved-build and build-item CRUD using two ordinary test accounts. Admin role verification is out of scope because admin catalog editing is not required.
- Verify create/read/update/delete operations against the live Supabase project and confirm persistence across browser sessions and Render restarts.
- Verify the published Blazor script, interactive part selection, Budget Mode suggestion, and deployment logs.
- Review configuration to ensure no service-role key, private database password, or Data Protection key is committed or returned to the browser.

## Current maintainer action

The project owner has applied the catalog migration and imported the CSV records; the Render app now reports that it reads from Supabase. Set Supabase Authentication's Site URL to the Render app URL, deploy the Auth/saved-build changes, and run the focused RLS check with two ordinary test accounts. Admin catalog editing and the broader responsive/accessibility review are deferred unless the classroom rubric requires them. No database URI or service-role key should be sent in chat or added to browser-visible configuration. Data Protection's direct connection string remains server-only; certificate encryption is optional for this classroom project.
