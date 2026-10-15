using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ITKamianets.Engine.Input
{
    /// <summary>
    /// Builds the shared action asset: the "Player" map (moving, looking and acting in the world)
    /// and the "UI" map (menus). Defined in code rather than an .inputactions file so every
    /// package and game gets the same actions without importing an asset.
    ///
    /// Actions are named by intent, never by device or game: "Primary" is the main action
    /// (cast a spell, shoot, place an object), not "LeftMouse" or "Cast".
    /// </summary>
    public static class EngineInputActions
    {
        public const string PlayerMap = "Player";
        public const string UIMap = "UI";

        /// <summary>
        /// Map of headset and controller poses (positions and rotations in tracking space). Always
        /// on, also while a menu is open, so the view and the hands keep following the player.
        /// </summary>
        public const string XRMap = "XR";

        /// <summary>Binding group names, one per <see cref="InputScheme"/>.</summary>
        public static class Groups
        {
            public const string KeyboardMouse = "KeyboardMouse";
            public const string Gamepad = "Gamepad";
            public const string Touch = "Touch";
            public const string XR = "XR";

            public static string For(InputScheme scheme)
            {
                switch (scheme)
                {
                    case InputScheme.Gamepad: return Gamepad;
                    case InputScheme.Touch: return Touch;
                    case InputScheme.XR: return XR;
                    default: return KeyboardMouse;
                }
            }
        }

        /// <summary>Number of hotbar slots (Slot1..SlotN): spells, items, weapons, tools.</summary>
        public const int SlotCount = 4;

        public static InputActionAsset Create()
        {
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "EngineInput";

            asset.AddControlScheme(Groups.KeyboardMouse).WithRequiredDevice("<Keyboard>").WithRequiredDevice("<Mouse>");
            asset.AddControlScheme(Groups.Gamepad).WithRequiredDevice("<Gamepad>");
            asset.AddControlScheme(Groups.Touch).WithRequiredDevice("<Touchscreen>");
            asset.AddControlScheme(Groups.XR).WithOptionalDevice("<XRController>{LeftHand}").WithOptionalDevice("<XRController>{RightHand}");

            AddPlayerMap(asset);
            AddUIMap(asset);
            AddXRMap(asset);

            foreach (var map in asset.actionMaps)
            {
                AssignStableIds(map);
            }

            return asset;
        }

        /// <summary>
        /// Gives every binding of a map an id derived from the map name, action name and position,
        /// the same in every session. Saved binding overrides find their binding by id, so without
        /// this a rebound key would be lost on the next start. Call after defining a map in code.
        /// </summary>
        public static void AssignStableIds(InputActionMap map)
        {
            using var md5 = MD5.Create();
            var bindings = map.bindings;
            for (var i = 0; i < bindings.Count; i++)
            {
                var binding = bindings[i];
                var key = $"{map.name}/{binding.action}/{i}";
                binding.id = new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(key)));
                map.ChangeBinding(i).To(binding);
            }
        }

        private static void AddPlayerMap(InputActionAsset asset)
        {
            const string kbm = Groups.KeyboardMouse;
            const string pad = Groups.Gamepad;
            const string xr = Groups.XR;
            const string touch = Groups.Touch;

            var map = asset.AddActionMap(PlayerMap);

            var move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w", kbm)
                .With("Down", "<Keyboard>/s", kbm)
                .With("Left", "<Keyboard>/a", kbm)
                .With("Right", "<Keyboard>/d", kbm);
            move.AddBinding("<Gamepad>/leftStick", groups: pad);
            move.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}", groups: xr);
            move.AddBinding(EngineTouchControls.Path(EngineTouchControls.Move), groups: touch);

            // Raw value: pixels for a mouse or a touch drag, -1..1 for a stick. Read it through
            // EngineInput.ReadLookDegrees() to get the same rotation from every device. Touch
            // looks only through the on-screen look area, so a finger on a stick or a button
            // does not turn the view.
            var look = map.AddAction("Look", InputActionType.Value, expectedControlLayout: "Vector2");
            look.AddBinding("<Mouse>/delta", groups: kbm);
            look.AddBinding("<Pen>/delta", groups: kbm);
            look.AddBinding(EngineTouchControls.Path(EngineTouchControls.Look), groups: touch);
            look.AddBinding("<Gamepad>/rightStick", groups: pad);

            // XR turns the body with the right stick's x (the head looks around by itself): snap
            // or smooth turning, decided by the XR rig. -1..1.
            var turn = map.AddAction("Turn", InputActionType.Value, expectedControlLayout: "Axis");
            turn.AddBinding("<XRController>{RightHand}/{Primary2DAxis}/x", groups: xr);

            AddButton(map, "Jump", ("<Keyboard>/space", kbm), ("<Gamepad>/buttonSouth", pad), ("<XRController>{RightHand}/{PrimaryButton}", xr), (EngineTouchControls.Path(EngineTouchControls.Jump), touch));
            AddButton(map, "Sprint", ("<Keyboard>/leftShift", kbm), ("<Gamepad>/leftStickPress", pad), ("<XRController>{LeftHand}/{Primary2DAxisClick}", xr), (EngineTouchControls.Path(EngineTouchControls.Sprint), touch));
            AddButton(map, "Crouch", ("<Keyboard>/leftCtrl", kbm), ("<Gamepad>/buttonEast", pad), ("<XRController>{RightHand}/{SecondaryButton}", xr), (EngineTouchControls.Path(EngineTouchControls.Crouch), touch));
            AddButton(map, "Primary", ("<Mouse>/leftButton", kbm), ("<Gamepad>/rightTrigger", pad), ("<XRController>{RightHand}/{TriggerButton}", xr), (EngineTouchControls.Path(EngineTouchControls.Primary), touch));
            AddButton(map, "Secondary", ("<Mouse>/rightButton", kbm), ("<Gamepad>/leftTrigger", pad), ("<XRController>{LeftHand}/{TriggerButton}", xr), (EngineTouchControls.Path(EngineTouchControls.Secondary), touch));
            AddButton(map, "Interact", ("<Keyboard>/e", kbm), ("<Gamepad>/buttonWest", pad), ("<XRController>{RightHand}/{GripButton}", xr), (EngineTouchControls.Path(EngineTouchControls.Interact), touch));
            AddButton(map, "ToggleView", ("<Keyboard>/v", kbm), ("<Gamepad>/rightStickPress", pad), (EngineTouchControls.Path(EngineTouchControls.ToggleView), touch));

            // Next hotbar slot, for devices without number keys (XR: click the right stick).
            AddButton(map, "NextSlot", ("<XRController>{RightHand}/{Primary2DAxisClick}", xr));

            var padSlots = new[] { "<Gamepad>/dpad/up", "<Gamepad>/dpad/right", "<Gamepad>/dpad/down", "<Gamepad>/dpad/left" };
            for (var i = 1; i <= SlotCount; i++)
            {
                var slot = map.AddAction($"Slot{i}", InputActionType.Button);
                slot.AddBinding($"<Keyboard>/{i}", groups: kbm);
                if (i <= padSlots.Length)
                {
                    slot.AddBinding(padSlots[i - 1], groups: pad);
                }

                slot.AddBinding(EngineTouchControls.Path(EngineTouchControls.Slot(i)), groups: touch);
            }
        }

        private static void AddUIMap(InputActionAsset asset)
        {
            const string kbm = Groups.KeyboardMouse;
            const string pad = Groups.Gamepad;
            const string touch = Groups.Touch;
            const string xr = Groups.XR;

            var map = asset.AddActionMap(UIMap);

            var navigate = map.AddAction("Navigate", InputActionType.PassThrough, expectedControlLayout: "Vector2");
            navigate.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow", kbm)
                .With("Down", "<Keyboard>/downArrow", kbm)
                .With("Left", "<Keyboard>/leftArrow", kbm)
                .With("Right", "<Keyboard>/rightArrow", kbm);
            navigate.AddBinding("<Gamepad>/leftStick", groups: pad);
            navigate.AddBinding("<Gamepad>/dpad", groups: pad);

            AddButton(map, "Submit", ("<Keyboard>/enter", kbm), ("<Gamepad>/buttonSouth", pad));
            AddButton(map, "Cancel", ("<Keyboard>/escape", kbm), ("<Gamepad>/buttonEast", pad));

            var point = map.AddAction("Point", InputActionType.PassThrough, expectedControlLayout: "Vector2");
            point.AddBinding("<Mouse>/position", groups: kbm);
            // Every finger is its own UI pointer, so a stick and a button work at the same time.
            point.AddBinding("<Touchscreen>/touch*/position", groups: touch);

            var click = map.AddAction("Click", InputActionType.PassThrough, expectedControlLayout: "Button");
            click.AddBinding("<Mouse>/leftButton", groups: kbm);
            click.AddBinding("<Touchscreen>/touch*/press", groups: touch);
            click.AddBinding("<XRController>{LeftHand}/{TriggerButton}", groups: xr);
            click.AddBinding("<XRController>{RightHand}/{TriggerButton}", groups: xr);

            // Each controller is its own UI pointer (a ray from its aim pose) on world-space canvases.
            var trackedPosition = map.AddAction("TrackedDevicePosition", InputActionType.PassThrough, expectedControlLayout: "Vector3");
            trackedPosition.AddBinding("<XRController>/pointerPosition", groups: xr);
            var trackedOrientation = map.AddAction("TrackedDeviceOrientation", InputActionType.PassThrough, expectedControlLayout: "Quaternion");
            trackedOrientation.AddBinding("<XRController>/pointerRotation", groups: xr);

            var scroll = map.AddAction("ScrollWheel", InputActionType.PassThrough, expectedControlLayout: "Vector2");
            scroll.AddBinding("<Mouse>/scroll", groups: kbm);

            // Opens or closes the pause menu. Lives in the UI map so it works while gameplay
            // input is turned off.
            AddButton(map, "Pause", ("<Keyboard>/escape", kbm), ("<Gamepad>/start", pad), ("<XRController>{LeftHand}/{MenuButton}", xr), (EngineTouchControls.Path(EngineTouchControls.Pause), touch));
        }

        private static void AddXRMap(InputActionAsset asset)
        {
            const string xr = Groups.XR;
            var map = asset.AddActionMap(XRMap);

            AddValue(map, "HeadPosition", "Vector3", "<XRHMD>/centerEyePosition");
            AddValue(map, "HeadRotation", "Quaternion", "<XRHMD>/centerEyeRotation");
            AddValue(map, "HeadTrackingState", "Integer", "<XRHMD>/trackingState");

            // The aim pose: where the controller points (a ray from the front of the controller).
            foreach (var hand in new[] { "Left", "Right" })
            {
                AddValue(map, $"{hand}AimPosition", "Vector3", $"<XRController>{{{hand}Hand}}/pointerPosition");
                AddValue(map, $"{hand}AimRotation", "Quaternion", $"<XRController>{{{hand}Hand}}/pointerRotation");
                AddValue(map, $"{hand}TrackingState", "Integer", $"<XRController>{{{hand}Hand}}/trackingState");
            }

            void AddValue(InputActionMap target, string name, string layout, string path)
            {
                var action = target.AddAction(name, InputActionType.Value, expectedControlLayout: layout);
                action.AddBinding(path, groups: xr);
            }
        }

        private static InputAction AddButton(InputActionMap map, string name, params (string path, string group)[] bindings)
        {
            var action = map.AddAction(name, InputActionType.Button);
            foreach (var (path, group) in bindings)
            {
                action.AddBinding(path, groups: group);
            }

            return action;
        }
    }
}
