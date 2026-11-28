using System;
using System.Collections.Generic;
using ITKamianets.Engine.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR.Haptics;
using UnityEngine.InputSystem.XR;

namespace ITKamianets.Engine.Input
{
    /// <summary>
    /// The one place input comes from. Packages read actions here ("Move", "Primary", ...)
    /// and never read a device directly, so keyboard and mouse, gamepad, touch and XR
    /// controllers all drive the same code.
    ///
    /// Use <see cref="Default"/>. Both maps are enabled on creation; turn gameplay input off
    /// while a menu is open with <see cref="PlayerEnabled"/>.
    ///
    /// The player's rebound keys are kept in <see cref="EngineStorage"/> under
    /// <see cref="BindingsKey"/>: loaded on creation, saved after every rebind or reset.
    /// </summary>
    public sealed class EngineInput : IDisposable
    {
        public const string BindingsKey = "input.bindings";
        public const string DominantHandKey = "input.dominantHand";

        private static EngineInput _default;

        /// <summary>The shared instance, created and enabled on first use.</summary>
        public static EngineInput Default => _default ??= new EngineInput();

        public InputActionAsset Asset { get; }
        public PlayerActions Player { get; }
        public UIActions UI { get; }
        public XRActions XR { get; }

        /// <summary>
        /// Device kind the player used last. Starts as XR on a headset (a Quest is an Android device
        /// too), touch on phones and tablets, otherwise keyboard and mouse.
        /// </summary>
        public InputScheme Scheme { get; private set; } = InitialScheme(
            UnityEngine.Device.Application.isMobilePlatform,
            UnityEngine.XR.XRSettings.isDeviceActive,
            SystemInfo.deviceModel);

        /// <summary>The scheme to start in: XR when a headset is active or the device is a headset, touch on mobile, else keyboard and mouse.</summary>
        public static InputScheme InitialScheme(bool mobile, bool xrDeviceActive, string deviceModel)
        {
            if (xrDeviceActive || IsHeadsetModel(deviceModel))
            {
                return InputScheme.XR;
            }

            return mobile ? InputScheme.Touch : InputScheme.KeyboardMouse;
        }

        private static bool IsHeadsetModel(string deviceModel)
        {
            if (string.IsNullOrEmpty(deviceModel))
            {
                return false;
            }

            // Quest headsets report "Oculus Quest" (all of them, Quest 2, 3 and Pro included).
            return deviceModel.IndexOf("Quest", StringComparison.OrdinalIgnoreCase) >= 0
                || deviceModel.IndexOf("Oculus", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Raised when the player switches device kind, e.g. picks up a gamepad.</summary>
        public event Action<InputScheme> SchemeChanged;

        /// <summary>Raised after bindings change: a rebind, a load or a reset.</summary>
        public event Action BindingsChanged;

        /// <summary>Look rotation per pixel of mouse or touch movement, in degrees.</summary>
        public float PointerDegreesPerPixel { get; set; } = 0.1f;

        /// <summary>
        /// Touch look speed relative to the mouse. A touch drag is first scaled to a 1080 pixel
        /// tall screen, so the same swipe turns the view the same amount on any phone, then turned
        /// like a mouse (<see cref="PointerDegreesPerPixel"/>) times this.
        /// </summary>
        public float TouchLookScale { get; set; } = 1.5f;

        /// <summary>Look rotation with a stick held fully over, in degrees per second.</summary>
        public float StickDegreesPerSecond { get; set; } = 180f;

        public bool InvertY { get; set; }

        /// <summary>
        /// The hand that casts, shoots or points first in XR (the other one holds the wrist menu).
        /// Saved to <see cref="EngineStorage"/> under <see cref="DominantHandKey"/>.
        /// </summary>
        public HandSide DominantHand
        {
            get => EngineStorage.Current.GetInt(DominantHandKey, (int)HandSide.Right) == (int)HandSide.Left ? HandSide.Left : HandSide.Right;
            set
            {
                var storage = EngineStorage.Current;
                storage.SetInt(DominantHandKey, (int)value);
                storage.Save();
                ApplyDominantHand();
                BindingsChanged?.Invoke();
            }
        }

        /// <summary>
        /// The aim pose of a controller in tracking space (relative to the XR origin): the ray it
        /// points along is <c>pose.forward</c> from <c>pose.position</c>. False when the controller
        /// is not tracked.
        /// </summary>
        public bool TryReadHandAim(HandSide hand, out Pose pose)
        {
            var position = hand == HandSide.Left ? XR.LeftAimPosition : XR.RightAimPosition;
            var rotation = hand == HandSide.Left ? XR.LeftAimRotation : XR.RightAimRotation;
            var tracking = hand == HandSide.Left ? XR.LeftTrackingState : XR.RightTrackingState;
            return TryReadPose(position, rotation, tracking, out pose);
        }

        /// <summary>The headset's centre-eye pose in tracking space. False without a tracked headset.</summary>
        public bool TryReadHead(out Pose pose)
        {
            return TryReadPose(XR.HeadPosition, XR.HeadRotation, XR.HeadTrackingState, out pose);
        }

        /// <summary>
        /// Vibrates a controller: <paramref name="amplitude"/> 0..1 for <paramref name="seconds"/>.
        /// Does nothing without a controller that can vibrate.
        /// </summary>
        public void Haptic(HandSide hand, float amplitude, float seconds)
        {
            var device = InputSystem.GetDevice<XRController>(hand == HandSide.Left ? CommonUsages.LeftHand : CommonUsages.RightHand);
            if (device == null || seconds <= 0f)
            {
                return;
            }

            var command = SendHapticImpulseCommand.Create(0, Mathf.Clamp01(amplitude), seconds);
            if (device.ExecuteCommand(ref command) >= 0)
            {
                return;
            }

            // OpenXR runtimes take haptics through the XR input subsystem.
            var node = hand == HandSide.Left ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand;
            var xrDevice = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
            if (xrDevice.isValid)
            {
                xrDevice.SendHapticImpulse(0, Mathf.Clamp01(amplitude), seconds);
            }
        }

        // XR: Primary is the dominant hand's trigger, Secondary the other hand's.
        private void ApplyDominantHand()
        {
            var dominant = DominantHand == HandSide.Left ? "LeftHand" : "RightHand";
            var other = DominantHand == HandSide.Left ? "RightHand" : "LeftHand";
            SetXRTrigger(Player.Primary, dominant);
            SetXRTrigger(Player.Secondary, other);
        }

        private static void SetXRTrigger(InputAction action, string hand)
        {
            var bindings = action.bindings;
            for (var i = 0; i < bindings.Count; i++)
            {
                if (bindings[i].groups == null || !bindings[i].groups.Contains(EngineInputActions.Groups.XR))
                {
                    continue;
                }

                var path = $"<XRController>{{{hand}}}/{{TriggerButton}}";
                if (bindings[i].path == path)
                {
                    action.RemoveBindingOverride(i);
                }
                else
                {
                    action.ApplyBindingOverride(i, path);
                }
            }
        }

        // Reads the bound controls directly rather than the action's value: an action forgets its
        // value after a device reset (e.g. the headset's system menu) until the pose changes again.
        private static bool TryReadPose(InputAction position, InputAction rotation, InputAction tracking, out Pose pose)
        {
            pose = Pose.identity;
            var positionControl = FirstControl<Vector3>(position);
            var rotationControl = FirstControl<Quaternion>(rotation);
            if (positionControl == null && rotationControl == null)
            {
                return false;
            }

            if (positionControl != null)
            {
                pose.position = positionControl.ReadValue();
            }

            if (rotationControl != null)
            {
                var value = rotationControl.ReadValue();
                if (value.x != 0f || value.y != 0f || value.z != 0f || value.w != 0f)
                {
                    pose.rotation = value;
                }
            }

            // No tracking state reported counts as tracked (simulators); otherwise the rotation must be.
            var trackingControl = FirstControl<int>(tracking);
            return trackingControl == null || ((UnityEngine.XR.InputTrackingState)trackingControl.ReadValue() & UnityEngine.XR.InputTrackingState.Rotation) != 0;
        }

        private static InputControl<T> FirstControl<T>(InputAction action) where T : struct
        {
            var controls = action.controls;
            for (var i = 0; i < controls.Count; i++)
            {
                if (controls[i] is InputControl<T> control && control.device.enabled)
                {
                    return control;
                }
            }

            return null;
        }

        // Simulated controllers (the XR Interaction Toolkit simulator) have only the grip pose; let them
        // answer to the aim pose paths too, so the same bindings work in the Editor and on a headset.
        private static void RegisterSimulatorAliases()
        {
            if (_aliasesRegistered)
            {
                return;
            }

            _aliasesRegistered = true;
            try
            {
                InputSystem.RegisterLayoutOverride(@"{
                    ""name"" : ""EngineSimulatedControllerAim"",
                    ""extend"" : ""XRSimulatedController"",
                    ""controls"" : [
                        { ""name"" : ""devicePosition"", ""alias"" : ""pointerPosition"" },
                        { ""name"" : ""deviceRotation"", ""alias"" : ""pointerRotation"" }
                    ]
                }");
            }
            catch (Exception exception)
            {
                EngineLog.Warning("Input", $"Simulated controllers will not aim: {exception.Message}");
            }
        }

        private static bool _aliasesRegistered;

        public EngineInput()
        {
            EngineTouchControls.Register();
            Asset = EngineInputActions.Create();
            Player = new PlayerActions(Asset.FindActionMap(EngineInputActions.PlayerMap, true));
            UI = new UIActions(Asset.FindActionMap(EngineInputActions.UIMap, true));
            XR = new XRActions(Asset.FindActionMap(EngineInputActions.XRMap, true));
            RegisterSimulatorAliases();

            InputSystem.onActionChange += OnActionChange;
            LoadBindingOverrides(EngineStorage.Current.GetString(BindingsKey));
            ApplyDominantHand();
            Asset.Enable();
        }

        /// <summary>Gameplay input on or off. Off while a menu is open; the UI map stays on.</summary>
        public bool PlayerEnabled
        {
            get => Player.Map.enabled;
            set
            {
                if (value)
                {
                    Player.Map.Enable();
                }
                else
                {
                    Player.Map.Disable();
                }
            }
        }

        /// <summary>
        /// This frame's look rotation in degrees (x = yaw, y = pitch, positive is up), the same
        /// for every device: pointer movement is scaled per pixel, stick tilt per second. Call
        /// once per frame from Update; apply your own sensitivity on top.
        /// </summary>
        public Vector2 ReadLookDegrees()
        {
            var value = Player.Look.ReadValue<Vector2>();
            if (value == Vector2.zero)
            {
                return Vector2.zero;
            }

            Vector2 degrees;
            switch (Player.Look.activeControl?.device)
            {
                case Pointer _:
                    degrees = value * PointerDegreesPerPixel;
                    break;
                case EngineTouchControls _:
                    degrees = value * (1080f / Mathf.Max(1, Screen.height) * PointerDegreesPerPixel * TouchLookScale);
                    break;
                default:
                    degrees = value * (StickDegreesPerSecond * Time.deltaTime);
                    break;
            }

            if (InvertY)
            {
                degrees.y = -degrees.y;
            }

            return degrees;
        }

        /// <summary>
        /// Adds a map of game-specific actions (e.g. "Scoreboard", "Shop") to the shared asset, so
        /// they follow the same schemes, rebinding and saving as the engine actions. Use the
        /// <see cref="EngineInputActions.Groups"/> names as binding groups. The map is enabled
        /// after <paramref name="define"/> runs.
        /// </summary>
        public InputActionMap AddMap(string name, Action<InputActionMap> define)
        {
            if (Asset.FindActionMap(name) != null)
            {
                throw new InvalidOperationException($"Input map '{name}' already exists.");
            }

            // An asset can't change while its maps are enabled; restore them afterwards.
            var enabled = new List<InputActionMap>();
            foreach (var existing in Asset.actionMaps)
            {
                if (existing.enabled)
                {
                    enabled.Add(existing);
                }
            }

            Asset.Disable();
            var map = Asset.AddActionMap(name);
            define?.Invoke(map);
            EngineInputActions.AssignStableIds(map);

            // The player's saved keys for this map were loaded before the map existed: apply them now.
            var saved = EngineStorage.Current.GetString(BindingsKey);
            if (!string.IsNullOrEmpty(saved))
            {
                map.LoadBindingOverridesFromJson(saved, false);
            }

            foreach (var existing in enabled)
            {
                existing.Enable();
            }

            map.Enable();
            return map;
        }

        /// <summary>The binding shown to the player for the current scheme, e.g. "Space" or "A".</summary>
        public string GetBindingDisplay(InputAction action)
        {
            return action.GetBindingDisplayString(InputBinding.MaskByGroup(EngineInputActions.Groups.For(Scheme)));
        }

        /// <summary>
        /// Waits for the player to press a new control for one binding of an action. Escape
        /// cancels. <paramref name="done"/> receives true when a new binding was set.
        /// </summary>
        public InputActionRebindingExtensions.RebindingOperation StartRebind(InputAction action, int bindingIndex, Action<bool> done = null)
        {
            var wasEnabled = action.enabled;
            action.Disable();

            // The key the player presses is for the binding, not for the menu around it (Space would click the button again).
            var uiWasEnabled = UI.Map.enabled && action.actionMap != UI.Map;
            if (uiWasEnabled)
            {
                UI.Map.Disable();
            }

            void Finish(InputActionRebindingExtensions.RebindingOperation operation, bool changed)
            {
                operation.Dispose();
                if (wasEnabled)
                {
                    action.Enable();
                }

                if (uiWasEnabled)
                {
                    UI.Map.Enable();
                }

                if (changed)
                {
                    SaveBindings();
                    BindingsChanged?.Invoke();
                }

                done?.Invoke(changed);
            }

            var rebind = action.PerformInteractiveRebinding(bindingIndex)
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(operation => Finish(operation, true))
                .OnCancel(operation => Finish(operation, false));

            // A keyboard binding stays a keyboard or mouse binding, a gamepad binding a gamepad one.
            foreach (var devicePath in DevicesForBinding(action, bindingIndex))
            {
                rebind.WithControlsHavingToMatchPath(devicePath);
            }

            return rebind.Start();
        }

        private List<string> DevicesForBinding(InputAction action, int bindingIndex)
        {
            var paths = new List<string>();
            if (bindingIndex < 0 || bindingIndex >= action.bindings.Count)
            {
                return paths;
            }

            var groups = action.bindings[bindingIndex].groups;
            if (string.IsNullOrEmpty(groups))
            {
                return paths;
            }

            foreach (var group in groups.Split(InputBinding.Separator))
            {
                var scheme = Asset.FindControlScheme(group);
                if (!scheme.HasValue)
                {
                    continue;
                }

                foreach (var requirement in scheme.Value.deviceRequirements)
                {
                    if (!string.IsNullOrEmpty(requirement.controlPath) && !paths.Contains(requirement.controlPath))
                    {
                        paths.Add(requirement.controlPath);
                    }
                }
            }

            return paths;
        }

        /// <summary>The player's changed bindings as JSON, e.g. to sync them to a cloud profile.</summary>
        public string SaveBindingOverrides()
        {
            return Asset.SaveBindingOverridesAsJson();
        }

        public void LoadBindingOverrides(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            Asset.LoadBindingOverridesFromJson(json);
            BindingsChanged?.Invoke();
        }

        public void ResetBindingOverrides()
        {
            Asset.RemoveAllBindingOverrides();
            // The dominant hand is a setting, not a rebind: keep it after a reset.
            ApplyDominantHand();
            SaveBindings();
            BindingsChanged?.Invoke();
        }

        /// <summary>Saves the current overrides to <see cref="EngineStorage"/>. Done automatically after rebinding and resetting.</summary>
        public void SaveBindings()
        {
            var storage = EngineStorage.Current;
            storage.SetString(BindingsKey, SaveBindingOverrides());
            storage.Save();
        }

        public void Dispose()
        {
            InputSystem.onActionChange -= OnActionChange;

            // Unity destroys objects created in Play mode when it ends, so the asset may be gone.
            if (Asset != null)
            {
                Asset.Disable();
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(Asset);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(Asset);
                }
            }

            if (_default == this)
            {
                _default = null;
            }
        }

        private void OnActionChange(object target, InputActionChange change)
        {
            if (change != InputActionChange.ActionPerformed || !(target is InputAction action) || action.actionMap?.asset != Asset)
            {
                return;
            }

            // A headset reports its pose every frame whether or not the player is using it: poses never switch the scheme.
            if (IsPoseAction(action))
            {
                return;
            }

            var device = action.activeControl?.device;
            if (device == null)
            {
                return;
            }

            var scheme = SchemeFor(device);
            if (scheme != Scheme)
            {
                Scheme = scheme;
                SchemeChanged?.Invoke(scheme);
            }
        }

        private bool IsPoseAction(InputAction action)
        {
            return action.actionMap == XR.Map
                || action == UI.TrackedDevicePosition
                || action == UI.TrackedDeviceOrientation;
        }

        private static InputScheme SchemeFor(InputDevice device)
        {
            switch (device)
            {
                case Gamepad _: return InputScheme.Gamepad;
                case Touchscreen _: return InputScheme.Touch;
                case EngineTouchControls _: return InputScheme.Touch;
                case TrackedDevice _: return InputScheme.XR;
                default: return InputScheme.KeyboardMouse;
            }
        }

        // Fast Enter Play Mode keeps statics between play sessions; start each one fresh.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDefault()
        {
            _default?.Dispose();
            _default = null;
        }

        /// <summary>Actions for moving, looking and acting in the world.</summary>
        public sealed class PlayerActions
        {
            public InputActionMap Map { get; }
            public InputAction Move { get; }
            public InputAction Look { get; }

            /// <summary>XR: turn the body, right stick x, -1..1. Flat screens turn with Look.</summary>
            public InputAction Turn { get; }
            public InputAction Jump { get; }
            public InputAction Sprint { get; }
            public InputAction Crouch { get; }
            public InputAction Primary { get; }
            public InputAction Secondary { get; }
            public InputAction Interact { get; }
            public InputAction ToggleView { get; }

            /// <summary>Next hotbar slot (XR: right stick click), for devices without number keys.</summary>
            public InputAction NextSlot { get; }

            private readonly InputAction[] _slots;

            internal PlayerActions(InputActionMap map)
            {
                Map = map;
                Move = map.FindAction("Move", true);
                Look = map.FindAction("Look", true);
                Turn = map.FindAction("Turn", true);
                Jump = map.FindAction("Jump", true);
                Sprint = map.FindAction("Sprint", true);
                Crouch = map.FindAction("Crouch", true);
                Primary = map.FindAction("Primary", true);
                Secondary = map.FindAction("Secondary", true);
                Interact = map.FindAction("Interact", true);
                ToggleView = map.FindAction("ToggleView", true);
                NextSlot = map.FindAction("NextSlot", true);

                _slots = new InputAction[EngineInputActions.SlotCount];
                for (var i = 0; i < _slots.Length; i++)
                {
                    _slots[i] = map.FindAction($"Slot{i + 1}", true);
                }
            }

            /// <summary>Hotbar slot action, 1-based: Slot(1) is the "1" key.</summary>
            public InputAction Slot(int number)
            {
                return _slots[number - 1];
            }

            /// <summary>The hotbar slot pressed this frame (1-based), or 0 if none.</summary>
            public int SlotPressedThisFrame()
            {
                for (var i = 0; i < _slots.Length; i++)
                {
                    if (_slots[i].WasPressedThisFrame())
                    {
                        return i + 1;
                    }
                }

                return 0;
            }
        }

        /// <summary>
        /// Headset and controller poses in tracking space. Read hands through
        /// <see cref="TryReadHandAim"/>; bind a TrackedPoseDriver to these actions for a camera.
        /// </summary>
        public sealed class XRActions
        {
            public InputActionMap Map { get; }
            public InputAction HeadPosition { get; }
            public InputAction HeadRotation { get; }
            public InputAction HeadTrackingState { get; }
            public InputAction LeftAimPosition { get; }
            public InputAction LeftAimRotation { get; }
            public InputAction LeftTrackingState { get; }
            public InputAction RightAimPosition { get; }
            public InputAction RightAimRotation { get; }
            public InputAction RightTrackingState { get; }

            internal XRActions(InputActionMap map)
            {
                Map = map;
                HeadPosition = map.FindAction("HeadPosition", true);
                HeadRotation = map.FindAction("HeadRotation", true);
                HeadTrackingState = map.FindAction("HeadTrackingState", true);
                LeftAimPosition = map.FindAction("LeftAimPosition", true);
                LeftAimRotation = map.FindAction("LeftAimRotation", true);
                LeftTrackingState = map.FindAction("LeftTrackingState", true);
                RightAimPosition = map.FindAction("RightAimPosition", true);
                RightAimRotation = map.FindAction("RightAimRotation", true);
                RightTrackingState = map.FindAction("RightTrackingState", true);
            }
        }

        /// <summary>Actions for menus. Names match what Unity's InputSystemUIInputModule expects.</summary>
        public sealed class UIActions
        {
            public InputActionMap Map { get; }
            public InputAction Navigate { get; }
            public InputAction Submit { get; }
            public InputAction Cancel { get; }
            public InputAction Point { get; }
            public InputAction Click { get; }
            public InputAction ScrollWheel { get; }
            public InputAction Pause { get; }
            public InputAction TrackedDevicePosition { get; }
            public InputAction TrackedDeviceOrientation { get; }

            internal UIActions(InputActionMap map)
            {
                Map = map;
                Navigate = map.FindAction("Navigate", true);
                Submit = map.FindAction("Submit", true);
                Cancel = map.FindAction("Cancel", true);
                Point = map.FindAction("Point", true);
                Click = map.FindAction("Click", true);
                ScrollWheel = map.FindAction("ScrollWheel", true);
                Pause = map.FindAction("Pause", true);
                TrackedDevicePosition = map.FindAction("TrackedDevicePosition", true);
                TrackedDeviceOrientation = map.FindAction("TrackedDeviceOrientation", true);
            }
        }
    }
}
