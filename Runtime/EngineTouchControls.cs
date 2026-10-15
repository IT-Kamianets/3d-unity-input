using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace ITKamianets.Engine.Input
{
    /// <summary>
    /// The on-screen controls of a touch device as one virtual input device: a move stick, a look
    /// delta and the Player map's buttons. On-screen controls (<see cref="TouchLookArea"/>, and
    /// the Input System's <c>OnScreenStick</c> and <c>OnScreenButton</c>) write to it through
    /// paths from <see cref="Path"/>; the "Touch" bindings of <see cref="EngineInput"/> read it.
    /// So a game draws its own touch layout and every package keeps reading the same actions.
    ///
    /// The Input System adds the device while an on-screen control using it is enabled and removes
    /// it when the last one is disabled.
    /// </summary>
    [InputControlLayout(stateType = typeof(EngineTouchControlsState), displayName = "Engine Touch Controls")]
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoad]
#endif
    public class EngineTouchControls : InputDevice
    {
        public const string Layout = "EngineTouchControls";

        // Control names, for Path(...).
        public const string Move = "move";
        public const string Look = "look";
        public const string Jump = "jump";
        public const string Sprint = "sprint";
        public const string Crouch = "crouch";
        public const string Primary = "primary";
        public const string Secondary = "secondary";
        public const string Interact = "interact";
        public const string ToggleView = "toggleView";
        public const string Pause = "pause";

        static EngineTouchControls()
        {
            InputSystem.RegisterLayout<EngineTouchControls>(Layout);
        }

        // Runs the static constructor in players; the Editor runs it through InitializeOnLoad.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        internal static void Register()
        {
        }

        /// <summary>Control path for on-screen controls and bindings, e.g. Path(Jump) or Path(Slot(1)).</summary>
        public static string Path(string control)
        {
            return $"<{Layout}>/{control}";
        }

        /// <summary>Name of hotbar slot control <paramref name="number"/> (1-based).</summary>
        public static string Slot(int number)
        {
            return $"slot{number}";
        }
    }

    /// <summary>Memory layout of <see cref="EngineTouchControls"/>.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 20)]
    public struct EngineTouchControlsState : IInputStateTypeInfo
    {
        public FourCC format => new FourCC('E', 'T', 'C', 'H');

        [InputControl(name = EngineTouchControls.Move, layout = "Stick")]
        [FieldOffset(0)] public Vector2 move;

        /// <summary>Look drag this frame, in screen pixels.</summary>
        [InputControl(name = EngineTouchControls.Look, layout = "Vector2")]
        [FieldOffset(8)] public Vector2 look;

        [InputControl(name = EngineTouchControls.Jump, layout = "Button", bit = 0)]
        [InputControl(name = EngineTouchControls.Sprint, layout = "Button", bit = 1)]
        [InputControl(name = EngineTouchControls.Crouch, layout = "Button", bit = 2)]
        [InputControl(name = EngineTouchControls.Primary, layout = "Button", bit = 3)]
        [InputControl(name = EngineTouchControls.Secondary, layout = "Button", bit = 4)]
        [InputControl(name = EngineTouchControls.Interact, layout = "Button", bit = 5)]
        [InputControl(name = EngineTouchControls.ToggleView, layout = "Button", bit = 6)]
        [InputControl(name = EngineTouchControls.Pause, layout = "Button", bit = 7)]
        [InputControl(name = "slot1", layout = "Button", bit = 8)]
        [InputControl(name = "slot2", layout = "Button", bit = 9)]
        [InputControl(name = "slot3", layout = "Button", bit = 10)]
        [InputControl(name = "slot4", layout = "Button", bit = 11)]
        [FieldOffset(16)] public uint buttons;
    }
}
