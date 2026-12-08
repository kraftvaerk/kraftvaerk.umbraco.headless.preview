# Changelog

All notable changes to this project are documented here. The format is based on
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project follows
[Semantic Versioning](https://semver.org/).

## [1.3.0-rc.1] - 2026-12-08

### Added

- Umbraco 19 (RC) support: the package now multi-targets `net10.0` (Umbraco `[17.5.3, 19.0.0)`) and
  `net11.0` (Umbraco `[19.0.0-rc4, 20.0.0)`).
- `HeadlessPreviewOptions` (typed `HeadlessPreview` section) with validation: a missing or non-absolute
  `HeadlessPreview:Url` shows a clear message on the preview page.
- `IPreviewTokenStore` abstraction (default `MemoryCachePreviewTokenStore`) so the token storage can be replaced,
  e.g. for load-balanced setups.
- xUnit test suite run against Umbraco 17.8.3, 18.3.3 and 19.0.0-rc4, and Playwright end-to-end tests that click
  *Save and preview* on all three versions against the packed nupkg.
- Dev sites for Umbraco 17/18/19 (`sites/`), `build.ps1` (build/test/pack/run/e2e/verify), CI workflow.

### Fixed

- Umbraco 18: Delivery API requests failed with `MissingMethodException: IPublishedContent.get_Id()` because
  Umbraco 18 moved `Id` to `IPublishedElement`; the access checker now resolves it in a version-agnostic way.
- The `culture` query value was reflected unencoded into the preview page; all query values are now URL-encoded
  and the iframe URL is HTML-encoded.
- A `HeadlessPreview:Url` that already contains a query string produced an invalid URL.
- Handshake and preview key bookkeeping is now thread-safe.
- A preview key now stays valid for the whole Delivery API request that consumed it. Umbraco 17.5.3+/18.0.2+
  re-check member access for every expanded picker item, which previously denied those items in preview.
- The handshake endpoint accepts any backoffice user id string (was `int` only).
- Example frontend: uses Delivery API v2 (v1 returns 400 on Umbraco 17+), port and Umbraco target configurable.

### Changed

- Minimum Umbraco 17 version raised to 17.5.3 (`net10.0` asset: `[17.5.3, 19.0.0)`). Earlier 17.x releases are affected by [GHSA-wr57-hqmp-fgvh](https://github.com/advisories/GHSA-wr57-hqmp-fgvh); sites that cannot upgrade Umbraco yet stay on 1.2.0.
- Build, tests and docs follow the shared Kraftvaerk Umbraco package standard: one `build.ps1` for all packages, unit tests also run against the 17.5.3 floor, and a binary-compatibility test resolves every Umbraco type and member the package uses on each tested Umbraco version.
- Repository restructured (`src/`, `tests/`, `sites/`), shared `Directory.Build.props`, SourceLink.
- `BlockCatalogueModel` and `PreviewModel` (unused) are marked `[Obsolete]` and will be removed in 2.0.

## [1.2.0] - 2026-06-23

### Added

- Umbraco 17.5 and 18 support; example frontend.

## [1.1.2] - 2025-11-27

### Added

- Umbraco 17 release.
- Culture is passed to the frontend as a query parameter.
- Unauthorized preview shows a "log in to the backoffice" page instead of an error.

## [1.0.0] - 2025-09-15

- First release.

[1.3.0-rc.1]: https://www.nuget.org/packages/Kraftvaerk.Umbraco.Headless.Preview/1.3.0-rc.1
[1.2.0]: https://www.nuget.org/packages/Kraftvaerk.Umbraco.Headless.Preview/1.2.0
[1.1.2]: https://www.nuget.org/packages/Kraftvaerk.Umbraco.Headless.Preview/1.1.2
[1.0.0]: https://www.nuget.org/packages/Kraftvaerk.Umbraco.Headless.Preview/1.0.0
