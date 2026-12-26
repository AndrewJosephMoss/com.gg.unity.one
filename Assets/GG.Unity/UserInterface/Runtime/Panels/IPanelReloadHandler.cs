namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// Optional addition to <see cref="IPanelController"/> for panels that should survive a UI reload.
    /// </summary>
    /// <remarks>
    /// When the PanelRenderer reloads (its source asset or panel settings change, or its UXML is
    /// live-reloaded) Unity releases every element under the old root for good. The service then
    /// builds a new <see cref="Panel.Root"/> for each open panel and calls <see cref="OnReload"/>.
    /// A panel whose controller doesn't implement this interface is closed instead, and anything
    /// awaiting it is cancelled. Panels without a controller are always rebuilt.
    /// </remarks>
    public interface IPanelReloadHandler
    {
        /// <summary>
        /// Called on the existing controller, instead of OnOpen, once <see cref="Panel.Root"/> has
        /// been replaced. Query the elements and register UI callbacks again. Don't repeat
        /// subscriptions to anything outside the UI, because those are still active.
        /// </summary>
        void OnReload(Panel panel);
    }
}
