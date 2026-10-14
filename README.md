# IT-Kamianets 3D Engine: Unity Input

`3d-unity-input` provides one set of input actions for the **IT-Kamianets 3D Engine** in Unity.

Mouse, keyboard, touch, gamepad, and VR controllers all map to the same actions, so other packages never read devices directly.

### Logic

Packages such as `3d-unity-interaction` and the constructors depend on actions (select, move, look, jump) rather than on specific devices.

Supporting a new device means adding a binding here, not changing every package that reacts to input.

### Status

Version 0.1: `EngineInput` with the shared action maps, device detection, look normalization, game-specific maps, and rebinding. Bindings exist for keyboard and mouse, gamepad, and XR controllers; touch covers menus only (on-screen gameplay controls are on the roadmap).

**Player map** (moving, looking and acting in the world): `Move`, `Look`, `Jump`, `Sprint`, `Crouch`, `Primary`, `Secondary`, `Interact`, `ToggleView`, `Slot1`–`Slot4`.

**UI map** (menus; names match Unity's `InputSystemUIInputModule`): `Navigate`, `Submit`, `Cancel`, `Point`, `Click`, `ScrollWheel`, `Pause`.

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
