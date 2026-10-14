using System;
using System.Collections.Generic;
using ITKamianets.Engine.Core;
using UnityEngine;
using UnityEngine.InputSystem;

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

        private static EngineInput _default;

        /// <summary>The shared instance, created and enabled on first use.</summary>
        public static EngineInput Default => _default ??= new EngineInput();

        public InputActionAsset Asset { get; }
        public PlayerActions Player { get; }
        public UIActions UI { get; }

        /// <summary>Device kind the player used last. Starts as keyboard and mouse.</summary>
        public InputScheme Scheme { get; private set; } = InputScheme.KeyboardMouse;

        /// <summary>Raised when the player switches device kind, e.g. picks up a gamepad.</summary>
        public event Action<InputScheme> SchemeChanged;

        /// <summary>Raised after bindings change: a rebind, a load or a reset.</summary>
        public event Action BindingsChanged;

        /// <summary>Look rotation per pixel of mouse or touch movement, in degrees.</summary>
        public float PointerDegreesPerPixel { get; set; } = 0.1f;

        /// <summary>Look rotation with a stick held fully over, in degrees per second.</summary>
        public float StickDegreesPerSecond { get; set; } = 180f;

        public bool InvertY { get; set; }

        public EngineInput()
        {
            Asset = EngineInputActions.Create();
            Player = new PlayerActions(Asset.FindActionMap(EngineInputActions.PlayerMap, true));
            UI = new UIActions(Asset.FindActionMap(EngineInputActions.UIMap, true));

            InputSystem.onActionChange += OnActionChange;
            LoadBindingOverrides(EngineStorage.Current.GetString(BindingsKey));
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

            var degrees = Player.Look.activeControl?.device is Pointer
                ? value * PointerDegreesPerPixel
                : value * (StickDegreesPerSecond * Time.deltaTime);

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

            void Finish(InputActionRebindingExtensions.RebindingOperation operation, bool changed)
            {
                operation.Dispose();
                if (wasEnabled)
                {
                    action.Enable();
                }

                if (changed)
                {
                    SaveBindings();
                    BindingsChanged?.Invoke();
                }

                done?.Invoke(changed);
            }

            return action.PerformInteractiveRebinding(bindingIndex)
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(operation => Finish(operation, true))
                .OnCancel(operation => Finish(operation, false))
                .Start();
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

        private static InputScheme SchemeFor(InputDevice device)
        {
            switch (device)
            {
                case Gamepad _: return InputScheme.Gamepad;
                case Touchscreen _: return InputScheme.Touch;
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
            public InputAction Jump { get; }
            public InputAction Sprint { get; }
            public InputAction Crouch { get; }
            public InputAction Primary { get; }
            public InputAction Secondary { get; }
            public InputAction Interact { get; }
            public InputAction ToggleView { get; }

            private readonly InputAction[] _slots;

            internal PlayerActions(InputActionMap map)
            {
                Map = map;
                Move = map.FindAction("Move", true);
                Look = map.FindAction("Look", true);
                Jump = map.FindAction("Jump", true);
                Sprint = map.FindAction("Sprint", true);
                Crouch = map.FindAction("Crouch", true);
                Primary = map.FindAction("Primary", true);
                Secondary = map.FindAction("Secondary", true);
                Interact = map.FindAction("Interact", true);
                ToggleView = map.FindAction("ToggleView", true);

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
            }
        }
    }
}
