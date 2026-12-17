# IT-Kamianets 3D Engine: Unity Input

`3d-unity-input` provides one set of input actions for the **IT-Kamianets 3D Engine** in Unity.

Mouse, keyboard, touch (on-screen controls), gamepad, and VR controllers all map to the same actions, so other packages never read devices directly.

## Install

In Unity open Window > Package Manager > + > Add package from git URL and enter the URL with the version tag:

```text
https://github.com/IT-Kamianets/3d-unity-input.git#v<version>
```

or add it to `Packages/manifest.json` of the game (pin a tag, never a branch):

```json
{
  "dependencies": {
    "com.itkamianets.3d-unity-input": "https://github.com/IT-Kamianets/3d-unity-input.git#v0.2.0"
  }
}
```

The versions are the tags `v0.2.0`, `v0.3.0` and so on, listed on the [releases page](https://github.com/IT-Kamianets/3d-unity-input/releases) with their changelog. Unity needs 6000.6 or newer.

### Logic

Packages such as `3d-unity-interaction` and the constructors depend on actions (select, move, look, jump) rather than on specific devices.

Supporting a new device means adding a binding here, not changing every package that reacts to input.

### Status

Version 0.1: `EngineInput` with the shared action maps, device detection, look normalization, game-specific maps, and rebinding. Bindings exist for keyboard and mouse, gamepad, XR controllers and touch.

**Touch.** `EngineTouchControls` is a virtual device holding a game's on-screen controls: a move stick, a look drag and every Player button (plus Pause). The "Touch" bindings read it, so a phone drives the same actions as a keyboard. A game draws its own layout with the Input System's `OnScreenStick` / `OnScreenButton` and this package's `TouchLookArea` (drag to look), using paths from `EngineTouchControls.Path(...)`. Touch look is scaled to a 1080 pixel tall screen, so a swipe turns the view the same on every phone (`TouchLookScale`, on top of `PointerDegreesPerPixel`). The scheme starts as Touch on phones and tablets and switches when the player uses another device; every finger is its own UI pointer, so a stick and a button work together. Needs uGUI (`com.unity.ugui`).

```csharp
var cast = button.AddComponent<OnScreenButton>();
cast.controlPath = EngineTouchControls.Path(EngineTouchControls.Primary);   // the Primary action
lookArea.AddComponent<TouchLookArea>();                                        // drag to look
```

**XR.** The "XR" bindings follow the OpenXR controller layouts (Meta Quest Touch and others): left stick moves, right stick x turns (`Turn`), the dominant hand's trigger is `Primary` and the other trigger `Secondary`, A jumps, B crouches, left stick click sprints, right stick click picks the next slot (`NextSlot`), grip interacts, the left menu button pauses. `DominantHand` (saved to `EngineStorage`, `input.dominantHand`) swaps the triggers for left-handed players. Poses come from the **XR map**, read with `TryReadHead` / `TryReadHandAim` in tracking space (the controller's aim pose: where it points); they read the bound controls directly, so they survive a device reset (e.g. the headset's system menu). `Haptic(hand, amplitude, seconds)` buzzes a controller (nothing happens without one). Every controller is also a UI pointer (`TrackedDevicePosition` / `TrackedDeviceOrientation`) for world-space canvases. The XR Interaction Toolkit's simulated controllers only have a grip pose; a layout override makes them answer to the aim pose paths, so the Editor simulator and a headset use the same bindings.

```csharp
if (input.TryReadHandAim(input.DominantHand, out var aim)) { /* aim.position, aim.forward, tracking space */ }
input.Haptic(HandSide.Right, 0.4f, 0.1f);
input.DominantHand = HandSide.Left;              // Primary = left trigger from now on, saved
```

**Player map** (moving, looking and acting in the world): `Move`, `Look`, `Turn` (XR), `Jump`, `Sprint`, `Crouch`, `Primary`, `Secondary`, `Interact`, `ToggleView`, `NextSlot`, `Slot1`–`Slot4`.

**UI map** (menus; names match Unity's `InputSystemUIInputModule`): `Navigate`, `Submit`, `Cancel`, `Point`, `Click`, `ScrollWheel`, `Pause`, `TrackedDevicePosition`, `TrackedDeviceOrientation`.

**XR map** (always on, also in menus): `HeadPosition`, `HeadRotation`, `HeadTrackingState`, and per hand `LeftAimPosition`, `LeftAimRotation`, `LeftTrackingState` (and `Right…`).

Actions are named by intent, never by device or game: `Primary` casts a spell in one game and places an object in another.

```csharp
var input = EngineInput.Default;

Vector2 move = input.Player.Move.ReadValue<Vector2>();
Vector2 look = input.ReadLookDegrees();          // same rotation from mouse, stick or XR
if (input.Player.Jump.WasPressedThisFrame()) { /* ... */ }
int slot = input.Player.SlotPressedThisFrame();  // 1..4, or 0

input.PlayerEnabled = false;                     // a menu is open; the UI map stays on
input.SchemeChanged += scheme => { /* show gamepad or keyboard hints */ };

// A game adds its own actions to the same asset, so they rebind and save like the rest:
input.AddMap("TemnoridArena", map =>
    map.AddAction("Scoreboard", InputActionType.Button, "<Keyboard>/tab", groups: EngineInputActions.Groups.KeyboardMouse));

// Rebound keys are saved to EngineStorage ("input.bindings") automatically and loaded on start.
string json = input.SaveBindingOverrides();      // e.g. to sync them to a cloud profile
```

### Roadmap

* Shared action map
* Mouse and keyboard
* Touch
* Gamepad
* VR controllers
* Pointer and ray abstraction
* Rebinding
* Device switching
* Input events
* Stable v1 input API
