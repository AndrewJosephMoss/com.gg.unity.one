namespace GG.Unity.UserInterface.Panels
{
    /// <summary>What a panel is for. Sets its layer and how it handles input.</summary>
    /// <remarks>
    /// <code>
    ///          Layer    Modal  Close on Back  Takes focus
    /// Screen   Window   yes    yes            yes
    /// Dialog   Popup    yes    yes            yes
    /// Toast    Overlay  no     no             no
    /// Hud      Hud      no     no             no
    /// Loading  Overlay  yes    no             no
    /// </code>
    /// All of them are singletons: only one panel of each definition is open at a time.
    /// </remarks>
    public enum PanelKind
    {
        // Must stay 0 and the field's default: assets saved before this enum existed load as Custom,
        // which keeps the individual settings they were saved with.
        Custom = 0, // uses the individual settings on the definition
        Screen = 1, // menus and full screens
        Dialog = 2, // questions and messages the player has to deal with
        Toast = 3, // short notices that never interrupt, shown one after another
        Hud = 4, // always-on display
        Loading = 5, // blocks everything until the work is done
    }
}
