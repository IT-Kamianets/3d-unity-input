# Changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Initial Unity package structure (`Runtime`, `Editor`, `Tests` assemblies).
- `EngineInput`: shared Player and UI action maps built in code (`EngineInputActions`), keyboard/mouse, gamepad, touch (UI) and XR bindings.
- Current device kind (`InputScheme`) with a `SchemeChanged` event.
- `ReadLookDegrees()`: look rotation in degrees, the same for pointer and stick.
- `AddMap()` for game-specific actions; binding display strings per scheme.
- Interactive rebinding and saving/loading binding overrides as JSON.
- Rebound keys are saved to `EngineStorage` (`input.bindings`) after every rebind or reset and loaded on start.
- Bindings get stable ids (`EngineInputActions.AssignStableIds`), so saved overrides still match after a restart.
