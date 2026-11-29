using UnityEngine;

namespace LavaGalli
{
    /// <summary>
    /// Stretchy shop tarp / awning: launches the player high on landing.
    /// </summary>
    public class BouncePlatform : Platform
    {
        public float bounceHeight = 3.6f;
        public float squashTime = 0.25f;

        Transform visual;
        Vector3 visualScale;
        float squashTimer;

        protected override void Awake()
        {
            visual = Visual;
            if (visual != null) visualScale = visual.localScale;
            base.Awake();
        }

        public override void PlayerLanded(PlayerController player)
        {
            base.PlayerLanded(player);
            player.Bounce(bounceHeight);
            squashTimer = squashTime;
        }

        protected override void Tick(float dt)
        {
            if (visual == null) return;
            if (squashTimer > 0f)
            {
                squashTimer -= dt;
                float k = Mathf.Sin((1f - squashTimer / squashTime) * Mathf.PI);
                visual.localScale = new Vector3(visualScale.x * (1f + 0.08f * k), visualScale.y * (1f - 0.35f * k), visualScale.z * (1f + 0.08f * k));
            }
            else visual.localScale = visualScale;
        }
    }
}
