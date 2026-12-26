using GG.Unity.UserInterface.Panels;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Samples
{
    public sealed class DifficultyController : PanelController<Difficulty, Difficulty?>
    {
        protected override void Bind()
        {
            BindChoice("easy", Difficulty.Easy);
            BindChoice("normal", Difficulty.Normal);
            BindChoice("hard", Difficulty.Hard);
        }

        private void BindChoice(string buttonName, Difficulty difficulty)
        {
            var button = Root.Q<Button>(buttonName);
            button.clicked += () => Close(difficulty);

            if (difficulty == Args)
            {
                button.AddToClassList("gg-button--primary");
            }
        }
    }
}
