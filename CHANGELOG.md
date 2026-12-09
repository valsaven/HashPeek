# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0/).

## [Unreleased]

## [1.1.1] - 2026-12-09

### Added

- `CHANGELOG.md` following the Keep a Changelog format.

### Changed

- The installer is named `HashPeek-Setup-x64-<version>.exe`; the version is generated from `AssemblyInfo.cs` during the build.

### Fixed

- The `Calculate all` button is no longer clipped at the bottom, and the header row keeps a small gap above the first hash row.

## [1.1.0] - 2026-12-09

### Added

- On-demand hashing for large files: files of 700 MB and larger are no longer hashed automatically. Each row has a button that computes just that hash, and a `Calculate all` button computes everything in a single pass.
- `HashCalculator.Compute` accepts a selection of algorithms and returns only the requested results.

### Changed

- Row buttons start as a compute button and turn into the copy button once the hash is ready; buttons are disabled while a computation runs.
- README documents the 700 MB threshold and the new buttons.

## [1.0.1] - 2026-12-09

### Fixed

- UI updates no longer throw when the property page is disposed mid-calculation.
- Clipboard failures are reported in the status line instead of throwing inside the click handler.
- The property page disposes its copy icon and tooltip on close.

### Changed

- UI rows and computed results share one algorithm-name list (`HashCalculator.AlgorithmNames`).
- `build.ps1` fails fast when the assembly version and the installer version fields drift apart.

## [1.0.0] - 2026-11-23

### Added

- Initial release: an Explorer property sheet tab that computes SHA-1, SHA-256, SHA-512, MD5, CRC32, xxHash64, XXH3_64 and BLAKE3 in a single pass on a background thread with live progress.
- One-click copy button next to each hash.
- Signed NSIS installer with automatic Explorer restart and clean uninstallation via Settings -> Apps -> Installed apps.

[Unreleased]: https://github.com/valsaven/HashPeek/compare/v1.1.1...HEAD
[1.1.1]: https://github.com/valsaven/HashPeek/compare/v1.1.0...v1.1.1
[1.1.0]: https://github.com/valsaven/HashPeek/compare/v1.0.1...v1.1.0
[1.0.1]: https://github.com/valsaven/HashPeek/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/valsaven/HashPeek/releases/tag/v1.0.0