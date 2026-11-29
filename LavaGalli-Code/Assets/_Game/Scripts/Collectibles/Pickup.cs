using UnityEngine;

namespace LavaGalli
{
    public enum PickupType
    {
        OsmaniaBiscuit = 0, // score
        IraniChai = 1,      // slows the lava
        Pearl = 2,          // rare Hyderabadi pearl, tracked across levels
        Bangle = 3          // double jump for a while
    }

    /// <summary>
    /// Spinning, bobbing collectible. Uses a distance check against the player (no triggers needed).
    /// Power-ups can respawn so a player who died can grab them again.
    /// </summary>
    public class Pickup : MonoBehaviour
    {
        public PickupType type;
        public float radius = 0.9f;
        [Tooltip("0 = never comes back")] public float respawnSeconds;
        public float spinSpeed = 120f;
        public float bobHeight = 0.15f;
        public float bobSpeed = 2.5f;

        public static int ScoreFor(PickupType t) => t switch
        {
            PickupType.OsmaniaBiscuit => 10,
            PickupType.Pearl => 100,
            _ => 5
        };

        Vector3 home;
        bool taken;
        float respawnAt;
        Renderer[] renderers;
        float phase;

        void Awake()
        {
            home = transform.localPosition;
            renderers = GetComponentsInChildren<Renderer>();
            phase = Random.value * 10f;
        }

        void Update()
        {
            if (taken)
            {
                if (respawnSeconds > 0f && Time.time >= respawnAt) SetTaken(false);
                return;
            }

            transform.localPosition = home + Vector3.up * (Mathf.Sin(Time.time * bobSpeed + phase) * bobHeight);
            transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

            var lm = LevelManager.Instance;
            if (lm == null || lm.Player == null || lm.State != GameState.Playing) return;
            Vector3 chest = lm.Player.transform.position + Vector3.up * 0.9f;
            if ((chest - transform.position).sqrMagnitude <= radius * radius)
            {
                lm.OnPickup(this);
                SetTaken(true);
                respawnAt = Time.time + respawnSeconds;
            }
        }

        void SetTaken(bool value)
        {
            taken = value;
            foreach (var r in renderers) r.enabled = !value;
        }
    }
}
