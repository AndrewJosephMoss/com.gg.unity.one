namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// A definition whose args and result types are known, so <c>OpenAsync(definition, args)</c> checks the
    /// args at compile time and returns the right type.
    /// </summary>
    public abstract class PanelDefinition<TArgs, TResult> : PanelDefinition
    {
        public sealed override IPanelController CreateController() => CreatePanelController();

        /// <summary>Return a new controller. Called each time the panel opens.</summary>
        protected abstract PanelController<TArgs, TResult> CreatePanelController();
    }

    /// <summary>A definition for a panel that takes args but doesn't return anything.</summary>
    public abstract class PanelDefinition<TArgs> : PanelDefinition<TArgs, object> { }
}
