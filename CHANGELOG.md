# Changelog

All notable changes to this package are documented in this file. Since 0.2.0 the entries are written by
[Changesets](https://github.com/changesets/changesets) when the release pull request is merged; do not edit
the new sections by hand. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.0.0/) and
the package adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## 0.2.0

Fixes from the November 2026 code review:

- Maps added with `AddMap` get the player's saved keys. Resetting keys keeps the dominant hand.
- Headset and controller poses no longer switch the scheme; a Quest starts in the XR scheme.
- Rebinding turns the UI map off while it listens and keeps a binding to its own devices.
- Engine dependencies are declared in `package.json`, so a registry resolves the whole tree.

## 0.1.0

### Added

- XR: the "XR" map (headset and controller aim poses, tracking states), `TryReadHead`, `TryReadHandAim`, `HandSide`, `DominantHand` (saved; swaps the XR triggers of `Primary` / `Secondary`), `Haptic`.
- `Turn` (XR right stick x) and `NextSlot` (XR right stick click) in the Player map; `TrackedDevicePosition` / `TrackedDeviceOrientation` in the UI map, and both triggers click.
- A layout override so the XR Interaction Toolkit's simulated controllers answer to the aim pose paths.
- Depends on `com.unity.modules.xr` (haptics through the XR input subsystem).

### Changed

- XR `Look` binding removed: in VR the head looks and `Turn` turns the body.

### Added

- Touch gameplay: `EngineTouchControls` virtual device, "Touch" bindings for every Player action and Pause, `TouchLookArea`, `TouchLookScale`; the scheme starts as Touch on mobile.
- Depends on `com.unity.ugui` (for `TouchLookArea`).

### Changed

- Look reads `<Mouse>/delta` and `<Pen>/delta` instead of `<Pointer>/delta`, so a finger on a stick or button no longer turns the view.
- UI `Point` / `Click` read every touch (`touch*`), not only the first finger.

### Added

- Initial Unity package structure (`Runtime`, `Editor`, `Tests` assemblies).
- `EngineInput`: shared Player and UI action maps built in code (`EngineInputActions`), keyboard/mouse, gamepad, touch (UI) and XR bindings.
- Current device kind (`InputScheme`) with a `SchemeChanged` event.
- `ReadLookDegrees()`: look rotation in degrees, the same for pointer and stick.
- `AddMap()` for game-specific actions; binding display strings per scheme.
- Interactive rebinding and saving/loading binding overrides as JSON.
- Rebound keys are saved to `EngineStorage` (`input.bindings`) after every rebind or reset and loaded on start.
- Bindings get stable ids (`EngineInputActions.AssignStableIds`), so saved overrides still match after a restart.
