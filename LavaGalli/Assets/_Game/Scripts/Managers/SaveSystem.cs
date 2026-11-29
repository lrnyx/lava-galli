using UnityEngine;

namespace LavaGalli
{
    /// <summary>PlayerPrefs-backed progress: best stars and best pearls per level, plus unlocks.</summary>
    public static class SaveSystem
    {
        public static string Prefix = "LavaGalli.";
        public const int MaxLevels = 10;

        static string StarsKey(int level) => $"{Prefix}stars.{level}";
        static string PearlsKey(int level) => $"{Prefix}pearls.{level}";
        static string UnlockKey(int level) => $"{Prefix}unlocked.{level}";

        public static int GetStars(int level) => PlayerPrefs.GetInt(StarsKey(level), 0);
        public static int GetPearls(int level) => PlayerPrefs.GetInt(PearlsKey(level), 0);
        public static bool IsUnlocked(int level) => level <= 1 || PlayerPrefs.GetInt(UnlockKey(level), 0) == 1;

        public static int TotalPearls
        {
            get
            {
                int sum = 0;
                for (int i = 1; i <= MaxLevels; i++) sum += GetPearls(i);
                return sum;
            }
        }

        public static void Unlock(int level) => PlayerPrefs.SetInt(UnlockKey(level), 1);

        /// <summary>Store a finished run. Keeps the best values and unlocks the next level.</summary>
        public static void RecordResult(int level, int stars, int pearls)
        {
            if (stars > GetStars(level)) PlayerPrefs.SetInt(StarsKey(level), stars);
            if (pearls > GetPearls(level)) PlayerPrefs.SetInt(PearlsKey(level), pearls);
            Unlock(level + 1);
            PlayerPrefs.Save();
        }

        public static void ResetAll()
        {
            for (int i = 1; i <= MaxLevels; i++)
            {
                PlayerPrefs.DeleteKey(StarsKey(i));
                PlayerPrefs.DeleteKey(PearlsKey(i));
                PlayerPrefs.DeleteKey(UnlockKey(i));
            }
            PlayerPrefs.Save();
        }
    }
}
