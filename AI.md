# AI.md: 3d-unity-input (for coding agents)

`com.itkamianets.3d-unity-input` is the one input layer of the IT-Kamianets 3D Engine: mouse and keyboard,
touch, gamepad and XR controllers all map to the same intent-named actions, so other packages and games never
read devices directly. Namespace `ITKamianets.Engine.Input`, assemblies `ITKamianets.Engine.Input` (Runtime;
references `ITKamianets.Engine.Core`, `Unity.InputSystem`, `UnityEngine.UI`) and
`ITKamianets.Engine.Input.Editor` (Editor, no code yet). Depends on `com.itkamianets.3d-unity-core`,
`com.unity.inputsystem`, `com.unity.ugui` and `com.unity.modules.xr` (versions in `package.json`).
Unity 6000.6. Version in `package.json`.

## Public API by file

| File | Public API |
| --- | --- |
| `Runtime/EngineInput.cs` | `sealed class EngineInput : IDisposable`: static `Default` (created and enabled on first use), `InitialScheme(mobile, xrDeviceActive, deviceModel)`; `Asset`, `Player`, `UI`, `XR` (action wrappers); `Scheme`, event `SchemeChanged`, event `BindingsChanged`; tuning `PointerDegreesPerPixel`, `TouchLookScale`, `StickDegreesPerSecond`, `InvertY`; `PlayerEnabled`; `ReadLookDegrees()`; XR: `DominantHand`, `TryReadHead`, `TryReadHandAim`, `Haptic(hand, amplitude, seconds)`; `AddMap(name, define)`; rebinding: `GetBindingDisplay`, `StartRebind`, `SaveBindingOverrides`, `LoadBindingOverrides`, `ResetBindingOverrides`, `SaveBindings`; consts `BindingsKey` (`input.bindings`) and `DominantHandKey` (`input.dominantHand`). Nested `PlayerActions` (`Move`, `Look`, `Turn`, `Jump`, `Sprint`, `Crouch`, `Primary`, `Secondary`, `Interact`, `ToggleView`, `NextSlot`, `Slot(n)`, `SlotPressedThisFrame()`), `UIActions` (`Navigate`, `Submit`, `Cancel`, `Point`, `Click`, `ScrollWheel`, `Pause`, `TrackedDevicePosition`, `TrackedDeviceOrientation`), `XRActions` (head and per-hand aim position, rotation and tracking state). |
| `Runtime/EngineInputActions.cs` | static `EngineInputActions`: map names `PlayerMap`, `UIMap`, `XRMap`; `Groups` (`KeyboardMouse`, `Gamepad`, `Touch`, `XR`, `For(scheme)`); `SlotCount` (4); `Create()` (builds the asset in code); `AssignStableIds(map)`. |
| `Runtime/EngineTouchControls.cs` | `EngineTouchControls : InputDevice`, the virtual device behind on-screen controls: control names (`Move`, `Look`, `Jump`, ...), `Path(control)`, `Slot(n)`, `Layout`; `EngineTouchControlsState`. |
| `Runtime/TouchLookArea.cs` | `TouchLookArea : OnScreenControl`: a UI area where dragging looks around. |
| `Runtime/InputScheme.cs`, `Runtime/HandSide.cs` | `enum InputScheme { KeyboardMouse, Gamepad, Touch, XR }` (each is also a binding group), `enum HandSide { Left, Right }`. |
| `Tests/Editor/EngineInputTests.cs` | NUnit EditMode tests (`ITKamianets.Engine.Input.Editor.Tests`). |

## Usage rules

- Read actions through `EngineInput.Default`, never a device: `input.Player.Move.ReadValue<Vector2>()`,
  `input.ReadLookDegrees()` (the same degrees for mouse, stick, touch; apply your own sensitivity on top).
- Name an action by intent, never by device or game (`Primary`, not `LeftClick`). A game adds its own actions
  with `AddMap`, so they rebind and save like the rest; do not create a second `InputActionAsset`.
- Turn gameplay off for a menu with `PlayerEnabled = false`; the UI and XR maps stay on.
- Rebound keys save to `EngineStorage` (`input.bindings`) through `3d-unity-core`; use `StartRebind` and
  `SaveBindingOverrides` instead of writing the key yourself. A new binding gets a stable id
  (`AssignStableIds`) so saved overrides survive a restart.
- Touch layouts use the Input System `OnScreenStick` / `OnScreenButton` with paths from
  `EngineTouchControls.Path(...)`, plus `TouchLookArea`. This package must depend only on `3d-unity-core`.

## Traps

- `EngineInput.Default` is disposed and reset at `SubsystemRegistration`; do not cache it across Play sessions
  in a static field.
- The scheme starts as XR on a headset (a Quest also reports as an Android phone), Touch on mobile, otherwise
  KeyboardMouse. Headset and controller poses do not switch the scheme.
- Look reads `<Mouse>/delta` and `<Pen>/delta` (not `<Pointer>/delta`), so a finger on a stick does not turn
  the view. In XR there is no `Look`: the head looks and `Turn` (right stick x) turns the body.
- `DominantHand` swaps the XR triggers of `Primary` and `Secondary`, and is saved (`input.dominantHand`).
- `TryReadHead` and `TryReadHandAim` return poses in tracking space (not world space) and read the bound
  controls directly, so they survive a device reset.
- The `com.unity.ugui` dependency is for `TouchLookArea`; `com.unity.modules.xr` is for haptics.
- Every visible file or folder in this package needs its `.meta` with a unique guid, committed. Create C# files
  in Unity (it writes the `.meta`), or copy the guid format by hand and check with
  `node .release/check-package.mjs`. Never rename a file without its `.meta`: references use the guid.

## Verification honesty

CI does not run Unity (no license): C# is not compiled and `Tests/` do not run there. CI checks the changeset,
`package.json`, the `.meta` pairs and the release step. Compile and run the Test Runner (EditMode) in Unity
6000.6 before opening a pull request and say so in it.

## Releasing

Not by hand. Add `.changeset/<topic>.md`; the owner merges; the "chore(release): publish" pull request bumps
`package.json` and writes `CHANGELOG.md`; merging it creates the tag `v<version>` and a GitHub release.
See `AGENTS.md` and `CONTRIBUTING.md`.
