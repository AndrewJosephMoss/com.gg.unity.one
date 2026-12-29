using System;
using GG.Unity.Advertisement.Rewards;
using GG.Unity.Persistence;
using GG.Unity.Timers;

namespace GG.Unity.Advertisement.Showcase
{
    /// <summary>
    /// What gets saved. Free rewards are counted here, in data shared by the whole game. In a save
    /// slot, every slot would have its own daily limit.
    /// </summary>
    public sealed class ShowcaseSave
    {
        public int coins;
        public int level = 1;
        public FreeRewardState freeRewards = new FreeRewardState();
    }

    /// <summary>Stands in for your game. It knows nothing about the UI; panels listen to it.</summary>
    public sealed class ShowcaseGame : IDisposable
    {
        public const int AttemptsForFreeReward = 3;
        public const int MaxFreeRewardsPerDay = 3;

        private readonly PersistentData<ShowcaseSave> save;

        public ShowcaseGame(ISaveStore store)
        {
            save = new PersistentData<ShowcaseSave>(store);
            save.Changed += () => Changed?.Invoke();
        }

        public event Action Changed;

        public int Coins => save.Data.coins;
        public int Level => save.Data.level;
        public int FailedAttempts => save.Data.freeRewards.failedAttempts;

        public int FreeRewardsToday
        {
            get
            {
                // The saved count is for the last day it was used, which may not be today.
                int day = save.Data.freeRewards.day;
                bool isNewDay = DailyReset.TryAdvance(ref day, DateTime.UtcNow);
                return isNewDay ? 0 : save.Data.freeRewards.grantedToday;
            }
        }

        /// <summary>The last paid impression, or null. A real game would send it to analytics.</summary>
        public AdRevenue? LastRevenue { get; private set; }

        /// <summary>The policy changes the save only through this function, so every change is saved.</summary>
        public FreeRewardPolicy CreateFreeRewardPolicy() =>
            new FreeRewardPolicy(
                AttemptsForFreeReward,
                MaxFreeRewardsPerDay,
                change => save.Update(data => change(data.freeRewards))
            );

        public void AddCoins(int amount) => save.Update(data => data.coins += amount);

        public void FinishLevel() => save.Update(data => data.level++);

        public void ForgetFreeRewards() =>
            save.Update(data => data.freeRewards = new FreeRewardState());

        public void RecordRevenue(AdRevenue revenue)
        {
            LastRevenue = revenue;
            Changed?.Invoke();
        }

        public void Dispose() => save.Dispose();
    }
}
