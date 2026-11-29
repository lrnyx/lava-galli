using UnityEngine;

namespace LavaGalli
{
    /// <summary>
    /// Floating water tank: sinks while you stand on it, floats back up when you leave.
    /// </summary>
    public class SinkingPlatform : Platform
    {
        public float sinkSpeed = 0.7f;
        public float recoverSpeed = 0.5f;
        public float maxSink = 2.2f;

        Vector3 home;
        float offset;

        protected override void Awake()
        {
            home = transform.position;
            base.Awake();
        }

        protected override void Tick(float dt)
        {
            offset = PlayerOn
                ? Mathf.Max(offset - sinkSpeed * dt, -maxSink)
                : Mathf.Min(offset + recoverSpeed * dt, 0f);
            transform.position = home + Vector3.up * offset;
        }

        public override void ResetPlatform()
        {
            offset = 0f;
            transform.position = home;
            SyncLastPosition();
        }
    }
}
