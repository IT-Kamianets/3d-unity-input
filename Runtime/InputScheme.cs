namespace ITKamianets.Engine.Input
{
    /// <summary>
    /// The kind of device the player is currently using. Each value is also a binding group in
    /// <see cref="EngineInput.Asset"/>, so bindings can be shown or rebound per scheme.
    /// </summary>
    public enum InputScheme
    {
        KeyboardMouse,
        Gamepad,
        Touch,
        XR,
    }
}
