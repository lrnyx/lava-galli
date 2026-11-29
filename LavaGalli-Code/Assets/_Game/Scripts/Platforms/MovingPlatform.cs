using UnityEngine;

namespace LavaGalli
{
    /// <summary>
    /// Auto-rickshaws and push-carts: ping-pong between two local offsets with eased ends
    /// and an optional little rock (autos bounce on bad roads).
    /// Speed is scaled by the level's platform speed multiplier.
    /// </summary>
    public class MovingPlatform : Platform
    {
        public Vector3 offsetA = new Vector3(-2.2f, 0f, 0f);
        public Vector3 offsetB = new Vector3(2.2f, 0f, 0f);
        public float speed = 1.5f;
        public float pauseAtEnds = 0.4f;
        [Range(0f, 1f)] public float startPhase;
        public float rockAngle = 1.5f;
        public float rockSpeed = 4f;

        Vector3 origin;
        Quaternion baseRotation;
        float t;
        float direction = 1f;
        float pauseTimer;

        protected override void Awake()
        {
            origin = transform.position;
            baseRotation = transform.rotation;
            t = startPhase;
            Place();
            base.Awake();
        }

        protected override void Tick(float dt)
        {
            float length = Vector3.Distance(offsetA, offsetB);
            if (length > 0.01f)
            {
                if (pauseTimer > 0f) pauseTimer -= dt;
                else
                {
                    t += direction * speed * LevelManager.PlatformSpeedMultiplier * dt / length;
                    if (t >= 1f) { t = 1f; direction = -1f; pauseTimer = pauseAtEnds; }
                    else if (t <= 0f) { t = 0f; direction = 1f; pauseTimer = pauseAtEnds; }
                }
            }
            Place();
        }

        void Place()
        {
            transform.position = origin + Vector3.Lerp(offsetA, offsetB, Mathf.SmoothStep(0f, 1f, t));
            if (rockAngle > 0f)
                transform.rotation = baseRotation * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * rockSpeed + startPhase * 10f) * rockAngle);
        }

        void OnDrawGizmosSelected()
        {
            Vector3 o = Application.isPlaying ? origin : transform.position;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(o + offsetA, o + offsetB);
            Gizmos.DrawWireSphere(o + offsetA, 0.2f);
            Gizmos.DrawWireSphere(o + offsetB, 0.2f);
        }
    }
}
