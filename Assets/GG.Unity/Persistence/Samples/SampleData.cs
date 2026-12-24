using System.Collections.Generic;

namespace GG.Unity.Persistence.Samples
{
    public class GameData
    {
        public int version = 2;
        public int level = 1;
        public int coins;
        public Dictionary<string, int> boosters = new Dictionary<string, int>();
        public List<string> achievements = new List<string>();
    }

    /// <summary>What GameData looked like before coins were made worth ten times less.</summary>
    public class GameDataVersion1
    {
        public int version = 1;
        public int coins = 5;
    }

    /// <summary>Applies to every slot, so it's saved outside of them.</summary>
    public class SharedData
    {
        public int lastSlot;
        public bool adsRemoved;
    }
}
