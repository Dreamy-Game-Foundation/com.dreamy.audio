# Changelog

## [1.0.4] - 2026-11-05

- Prevent timeline waveform fallback from reading compressed, streaming, or unloaded clips and spamming GetData errors; keep trim/loop markers editable when waveform data is unavailable.
- Stop sample probing after a failed read and invalidate fallback samples when a clip is unloaded.
- Add EditMode regressions for CompressedInMemory, Streaming, and DecompressOnLoad, including unload/reload cache handling.

## [1.0.3] - 2026-10-15

- Resume increasing release versions above the highest existing v1.x tag after the 0.1.0 version regression.
- Synchronize package metadata and installation documentation with v1.0.3; preserve all existing tags and historical changelog entries.

## 0.1.0

- Initial package scaffold.
- Added runtime audio libraries, profile, service, pooling, facade, and bootstrap.
- Added basic trigger components.
- Added editor validation and typed key generation.
- Added EditMode tests and fixture manifest.
- Added JSAM-inspired audio file assets, audio library, direct file playback, library enum generation, audio file wizard, and playback preview tool.
