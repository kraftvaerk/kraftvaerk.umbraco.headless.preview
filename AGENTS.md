# AGENTS.md - Kraftvaerk.Umbraco.Headless.Preview

Notes for agents and contributors. Kraftvaerk.Umbraco.Headless.Preview replaces Umbraco's built-in preview (`/umbraco/preview`) with an iframe that points at the headless frontend, plus a short-lived handshake and preview token the frontend uses against the Delivery API. One package supports Umbraco 17 + 18 (`net10.0`) and Umbraco 19 (`net11.0`).

## Layout

- `src/Kraftvaerk.Umbraco.Headless.Preview/` - the NuGet package (no backoffice client code). AssemblyName and
  namespaces stay `kraftvaerk.umbraco.headless.preview.Backend` (public API, don't rename).
  - `Controllers/` - the preview page and the handshake API; `Services/` - token store, access checker, URL builder.
  - `Compat/PublishedContentCompat.cs` - version-agnostic `IPublishedContent.Id`.
- `tests/Kraftvaerk.Umbraco.Headless.Preview.Tests/` - xUnit + NSubstitute, no database.
- `tests/e2e/` - Playwright: *Save and preview* opens the iframe and the frontend fetches the draft through the
  Delivery API.
- `sites/v17|v18|v19` - dev sites, shared uSync seed in `sites/uSync`; `HeadlessPreview:Url` points at the example
  frontend, the Delivery API key is `local-preview-api-key`.
- `example-frontend/` - minimal Vite frontend (`VITE_UMBRACO_BASE_URL`, `VITE_PORT`).

<!-- >>> kraftvaerk-shared:agents-commands (edit in kraftvaerk-umbraco/shared/blocks, then run sync-shared.ps1) -->
## Commands

`./build.ps1` is the only entry point (Windows PowerShell 5.1 or PowerShell 7; .NET SDK from `global.json`; Node.js
20+ with npm on `PATH`). Run it from the repo root.

| Command | What it does |
|---------|--------------|
| `./build.ps1 build` | `npm ci` + build the backoffice extension (if any), `dotnet build -c Release` of the package (net10.0 + net11.0) and the tests |
| `./build.ps1 test` | unit tests: net10.0 @ Umbraco 17.5.3 (floor), 17.8.3, 18.3.3 and net11.0 @ 19.0.0-rc4 |
| `./build.ps1 pack` | pack to `artifacts/nupkg` and validate the nupkg (lib/net10.0 + lib/net11.0, dependency ranges, static web assets, README, icon) |
| `./build.ps1 run -Umbraco 17\|18\|19 [-Package]` | run one site (+ example frontend) in the foreground; project reference by default, `-Package` = packed nupkg |
| `./build.ps1 e2e [-Umbraco 17,18,19] [-ProjectReference]` | per version: build + start the site (+ frontend), run Playwright, stop. Default: all three against the packed nupkg |
| `./build.ps1 verify [-ProjectReference]` | clean-sites, build, test, pack, e2e on 17/18/19; summary in `artifacts/verify-summary.md`; exit code 0 only if all pass |
| `./build.ps1 clean-sites` | delete the site databases; the next start reinstalls and re-imports uSync |

Package mode is the default for `e2e`/`verify` (that is what proves the package works); `-ProjectReference` opts out.
`run` is the dev loop and uses the project reference unless you pass `-Package`. Logs of background sites and
frontends go to `artifacts/logs/`. `verify` must stay green on all three Umbraco versions before you commit.
<!-- <<< kraftvaerk-shared:agents-commands -->

## Sites

| Site | Umbraco | TFM | HTTPS | HTTP | Example frontend |
|------|---------|-----|-------|------|------------------|
| `sites/v17` | 17.8.3 | net10.0 | https://localhost:44317 | http://localhost:54317 | http://localhost:3317 |
| `sites/v18` | 18.3.3 | net10.0 | https://localhost:44318 | http://localhost:54318 | http://localhost:3318 |
| `sites/v19` | 19.0.0-rc4 | net11.0 | https://localhost:44319 | http://localhost:54319 | http://localhost:3319 |

Login **admin@example.com / 1234567890** on every site. Port block 3 (`443vv` https, `543vv` http, `33vv` example frontend).
Site data lives in `sites/vNN/umbraco/Data` (deleted by `./build.ps1 clean-sites`).

## Package notes

- Umbraco-compat spot: `Compat/PublishedContentCompat.cs` (18 moved `IPublishedContent.Id` to `IPublishedElement`; the
  net10.0 asset resolves it at runtime, net11.0 uses `content.Id`).
- Preview keys are single-use per Delivery API request; the token store is in memory (load-balanced setups need sticky
  sessions or their own `IPreviewTokenStore`).
- Readiness of a started site: the seeded Home node answers on the Delivery API (with the API key).

<!-- >>> kraftvaerk-shared:agents-conventions (edit in kraftvaerk-umbraco/shared/blocks, then run sync-shared.ps1) -->
## Shared files

These files are identical in all four Kraftvaerk Umbraco package repos and are owned by the umbrella repo
(`kraftvaerk-umbraco/shared`, copied in by `sync-shared.ps1`; `sync-shared.ps1 -Check` reports drift). Change them
there, not here: `build.ps1`, `global.json`, `nuget.config`, `.editorconfig`, `Directory.Build.props`,
`Directory.Build.targets`, `sites/Directory.Build.props|targets`, `.github/workflows/ci.yml`, `tests/Shared/*`,
`tests/e2e/{playwright.config.ts,package.json,package-lock.json,tsconfig.json,support/umbraco.ts,tests/auth.setup.ts}`
and the marked `kraftvaerk-shared` sections of `.gitignore`, `AGENTS.md` and `README.md`.
Repo-specific values live in `repo.props` (package id, version, project, assembly name) and `build.config.psd1`
(test project, extension, example frontend, sites and ports, readiness check, expected nupkg contents).

## Compatibility conventions

- One package, two assets: `net10.0` serves Umbraco 17 and 18 (`[17.5.3, 19.0.0)`), `net11.0` serves Umbraco 19
  (`[19.0.0-rc4, 20.0.0)`). The ranges and every pinned Umbraco/uSync version live in `Directory.Build.props`.
- Prefer runtime-agnostic code. For 19-only differences use `#if NET11_0_OR_GREATER`. A 17-vs-18 difference cannot be
  split by TFM (both net10.0): use feature detection / reflection, or code that compiles against the floor and also
  runs on 18. Mark every such spot with a `// Umbraco-compat:` comment that says what differs and why.
- The net10.0 asset compiles against the floor (17.5.3). Members that moved in later versions only fail at runtime
  (`MissingMethodException`); `tests/Shared/UmbracoCompatibilityTests.cs` resolves every type and member the package
  references against each Umbraco version under test, so keep it green instead of suppressing it.
- Never change the PackageId. Keep the existing AssemblyName/RootNamespace (public API for consumers).
- The version lives in `repo.props` (`VersionPrefix` + `VersionSuffix`). The suffix (`rc.N`) stays while the net11.0
  asset depends on an Umbraco 19 release candidate.

## Testing rules

- Unit tests (xUnit): one project, `net10.0;net11.0`, Umbraco version `$(UmbracoTestVersion)`
  (`-p:UmbracoCmsVersion=18.3.3` picks another one for the matching TFM). Test the package's logic with fakes; no
  database. Existing tests must keep passing; add tests for behaviour you change.
- E2E (Playwright, Chromium) in `tests/e2e`: specs in `tests/e2e/tests/*.spec.ts`, repo helpers in
  `tests/e2e/tests/helpers.ts`, the shared login in `tests/e2e/support/umbraco.ts`. Tests run against a real site
  (the packed nupkg by default) on 17, 18 and 19 and must pass on all three; assert the package's headline feature,
  not Umbraco itself.
- Dev sites: SQLite, unattended install, seeded by uSync on first boot, login **admin@example.com / 1234567890**,
  fixed ports `44<r><v>` (https) / `54<r><v>` (http) / `3<r><v>` (example frontend) with r = 1 blockfilter,
  2 blockpreview, 3 preview, 4 cachekeys. Only stop processes you started (or that listen on this repo's ports);
  never kill all dotnet/node processes.

## Git

- Work on a branch; commit in small, meaningful steps. Never push or publish from an agent session.
- Never commit `bin/ obj/ node_modules/ artifacts/ sites/*/umbraco/Data/ sites/*/umbraco/Logs/`, test results or
  `.claude/settings.local.json`.
<!-- <<< kraftvaerk-shared:agents-conventions -->
