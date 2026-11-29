using UnityEngine;

namespace LavaGalli
{
    /// <summary>
    /// Stacked crates that wobble when you land, then drop into the lava, then reappear.
    /// </summary>
    public class CrumblingPlatform : Platform
    {
        public float shakeTime = 0.7f;
        public float fallTime = 1.0f;
        public float respawnTime = 3.5f;
        public float shakeAmount = 0.06f;
        public float fallSpeed = 9f;

        enum State { Idle, Shaking, Falling, Gone }
        State state;
        float timer;
        Vector3 home;
        Transform visual;
        Vector3 visualHome;
        Collider[] colliders;
        Renderer[] renderers;

        protected override void Awake()
        {
            home = transform.position;
            visual = Visual;
            if (visual != null) visualHome = visual.localPosition;
            colliders = GetComponentsInChildren<Collider>();
            renderers = GetComponentsInChildren<Renderer>();
            base.Awake();
        }

        public override void PlayerLanded(PlayerController player)
        {
            base.PlayerLanded(player);
            if (state == State.Idle) { state = State.Shaking; timer = shakeTime; }
        }

        protected override void Tick(float dt)
        {
            switch (state)
            {
                case State.Shaking:
                    timer -= dt;
                    if (visual != null)
                    {
                        Vector2 r = Random.insideUnitCircle * shakeAmount;
                        visual.localPosition = visualHome + new Vector3(r.x, 0f, r.y);
                    }
                    if (timer <= 0f)
                    {
                        state = State.Falling;
                        timer = fallTime;
                        SetColliders(false);
                        if (visual != null) visual.localPosition = visualHome;
                    }
                    break;
                case State.Falling:
                    timer -= dt;
                    transform.position += Vector3.down * (fallSpeed * dt);
                    if (timer <= 0f) { state = State.Gone; timer = respawnTime; SetVisible(false); }
                    break;
                case State.Gone:
                    timer -= dt;
                    if (timer <= 0f) ResetPlatform();
                    break;
            }
        }

        public override void ResetPlatform()
        {
            state = State.Idle;
            transform.position = home;
            if (visual != null) visual.localPosition = visualHome;
            SetColliders(true);
            SetVisible(true);
            SyncLastPosition();
        }

        void SetColliders(bool on) { foreach (var c in colliders) c.enabled = on; }
        void SetVisible(bool on) { foreach (var r in renderers) r.enabled = on; }
    }
}
