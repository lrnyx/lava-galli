using UnityEngine;

namespace LavaGalli
{
    /// <summary>
    /// All difficulty tuning for one level lives here, so balancing is data, not code.
    /// </summary>
    [CreateAssetMenu(menuName = "Lava Galli/Level Config", fileName = "LevelConfig")]
    public class LevelConfig : ScriptableObject
    {
        [Header("Identity")]
        public int levelNumber = 1;
        public string displayName = "Old City Galli";
        [TextArea] public string tagline = "";
        public string nextScene = "";

        [Header("Lava")]
        public float lavaStartY = -0.5f;
        public float startDelay = 4f;
        public float riseSpeed = 0.12f;
        [Tooltip("Seconds between surges. 0 = no surges.")] public float surgeInterval;
        public float surgeDuration = 4f;
        public float surgeMultiplier = 2.5f;
        [Tooltip("On respawn, lava drops to this far below the checkpoint.")] public float respawnLavaDrop = 5f;

        [Header("Platforms")]
        public float platformSpeedMultiplier = 1f;

        [Header("Power-ups")]
        public float chaiSlowSeconds = 5f;
        public float bangleDoubleJumpSeconds = 10f;

        [Header("Challenges (up to 3)")]
        public ChallengeDef[] challenges = new ChallengeDef[0];
    }
}
