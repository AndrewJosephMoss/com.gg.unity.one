using GG.Unity.UserInterface.Panels;
using UnityEngine;

namespace GG.Unity.UserInterface.Samples
{
    /// <summary>
    /// A panel of your own: takes the current difficulty and returns the chosen one. The result is nullable, so
    /// that "closed without choosing" is null rather than Easy.
    /// </summary>
    [CreateAssetMenu(menuName = "GG.Unity/UserInterface/Samples/Difficulty")]
    public sealed class DifficultyDefinition : PanelDefinition<Difficulty, Difficulty?>
    {
        protected override PanelKind DefaultKind => PanelKind.Dialog;

        protected override PanelController<Difficulty, Difficulty?> CreatePanelController() =>
            new DifficultyController();
    }
}
