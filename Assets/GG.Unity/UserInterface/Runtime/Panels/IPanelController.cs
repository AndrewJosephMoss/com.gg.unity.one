namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// Per-instance behaviour for an open panel. Created by
    /// <see cref="PanelDefinition.CreateController"/> each time a panel opens,
    /// so it can safely hold state (unlike the shared definition asset).
    /// Derive from <see cref="PanelController{TArgs, TResult}"/> unless you need full control.
    /// </summary>
    public interface IPanelController
    {
        /// <summary>
        /// Called after the panel is added to the hierarchy. Runtime arguments are in
        /// <see cref="Panel.Args"/>. The controller may close its own panel from here.
        /// </summary>
        void OnOpen(Panel panel);

        /// <summary>
        /// Called once when the panel is closed, before its close transition runs.
        /// The UI is still attached, so values can be read from it. <see cref="Panel.Result"/> is set.
        /// Also called if OnOpen threw, or if the UI was reloaded and the panel can't be restored. In the
        /// second case the elements are already released, so don't modify them.
        /// </summary>
        void OnClose(Panel panel);
    }
}
