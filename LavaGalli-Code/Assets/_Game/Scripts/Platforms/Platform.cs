using UnityEngine;

namespace LavaGalli
{
    /// <summary>
    /// Base class for anything the player can stand on (autos, carts, benches, chai stalls...).
    /// Records its per-frame movement so the player can ride it.
    /// Runs before the player in the frame.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class Platform : MonoBehaviour
    {
        public string displayName = "Platform";

        public Vector3 Delta { get; private set; }
        public bool PlayerOn { get; private set; }

        Vector3 lastPosition;

        protected virtual void Awake() => lastPosition = transform.position;

        protected virtual void Update()
        {
            Tick(Time.deltaTime);
            Delta = transform.position - lastPosition;
            lastPosition = transform.position;
        }

        /// <summary>Move/animate the platform here.</summary>
        protected virtual void Tick(float dt) { }

        public virtual void PlayerLanded(PlayerController player) => PlayerOn = true;
        public virtual void PlayerStay(PlayerController player) { }
        public virtual void PlayerLeft(PlayerController player) => PlayerOn = false;

        /// <summary>Called by LevelManager when the player respawns.</summary>
        public virtual void ResetPlatform() { }

        /// <summary>Call after teleporting the platform so it does not report a huge delta.</summary>
        protected void SyncLastPosition()
        {
            lastPosition = transform.position;
            Delta = Vector3.zero;
        }

        protected Transform Visual => transform.Find("Visual");
    }
}
