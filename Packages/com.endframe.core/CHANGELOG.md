# Changelog

All notable changes to EndFrame Core are documented in this file.

## [0.1.0] - 2026-07-16

### Added

- Archetype-based unmanaged component storage using pooled 16 KB native chunks.
- Versioned entity handles and cached archetype transitions.
- Reusable `With<T>()` and `Without<T>()` queries with delegate and struct callback iteration.
- Deferred structural changes through `CommandBuffer`.
- System lifecycle management through `World` and `SystemBase`.
- Batch entity creation and low-level Burst chunk descriptor APIs.
- Source-generated `BurstForEach` and `BurstForEachParallel` iteration.
- Runtime correctness tests.

## [0.2.0] = Unreleased

### Added

- Source-generated `[Query(typeof(...))]` system fields with optional `Without` filters, removing query-only `OnCreate` boilerplate without runtime reflection.
