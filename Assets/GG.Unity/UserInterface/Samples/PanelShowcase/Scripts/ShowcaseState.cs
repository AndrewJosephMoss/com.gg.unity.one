using System;

namespace GG.Unity.UserInterface.Samples
{
    public enum Difficulty
    {
        Easy,
        Normal,
        Hard,
    }

    /// <summary>Stands in for your game. It knows nothing about the UI; panels listen to it.</summary>
    public sealed class ShowcaseState
    {
        public event Action Changed;

        public string PlayerName { get; private set; } = "Player 1";
        public int Coins { get; private set; }
        public Difficulty Difficulty { get; private set; } = Difficulty.Normal;

        public void Rename(string playerName)
        {
            PlayerName = playerName;
            Changed?.Invoke();
        }

        public void AddCoins(int amount)
        {
            Coins += amount;
            Changed?.Invoke();
        }

        public void SetDifficulty(Difficulty difficulty)
        {
            Difficulty = difficulty;
            Changed?.Invoke();
        }
    }
}
