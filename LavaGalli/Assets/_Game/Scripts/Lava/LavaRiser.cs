using UnityEngine;

namespace LavaGalli
{
    /// <summary>
    /// The rising lava. Moves its own transform up over time; LevelManager kills the player
    /// when their feet go below <see cref="CurrentY"/>. Supports periodic surges, a temporary
    /// slow (Irani Chai power-up) and being dropped back down on respawn.
    /// Also animates the lava surface (scrolling procedural texture + pulsing glow).
    /// </summary>
    public class LavaRiser : MonoBehaviour
    {
        [Header("Defaults (overridden by LevelConfig)")]
        public float riseSpeed = 0.12f;
        public float startDelay = 3f;
        public float surgeInterval = 0f;
        public float surgeDuration = 3f;
        public float surgeMultiplier = 2.5f;
        [Range(0f, 1f)] public float slowFactor = 0.25f;

        [Header("Visuals")]
        public Renderer lavaRenderer;
        public Vector2 scrollSpeed = new Vector2(0.015f, 0.03f);
        public Color emission = new Color(2.6f, 0.8f, 0.12f);
        public AudioSource rumble;

        public float CurrentY => transform.position.y;
        public bool Running { get; set; } = true;
        public bool IsSurging => Time.time < surgeEnd;
        public bool IsSlowed => Time.time < slowUntil;
        public float SlowRemaining => Mathf.Max(0f, slowUntil - Time.time);
        public float SecondsUntilStart => Mathf.Max(0f, startAt - Time.time);
        public float CurrentSpeed { get; private set; }

        float startAt;
        float nextSurge = float.PositiveInfinity;
        float surgeEnd;
        float slowUntil;
        Material mat;

        void Awake()
        {
            if (lavaRenderer == null) lavaRenderer = GetComponent<Renderer>();
            if (lavaRenderer != null)
            {
                mat = lavaRenderer.material; // instance
                if (mat.mainTexture == null) mat.mainTexture = MakeLavaTexture(128);
                if (mat.HasProperty("_EmissionMap") && mat.GetTexture("_EmissionMap") == null) mat.SetTexture("_EmissionMap", mat.mainTexture);
                Vector3 s = transform.lossyScale;
                mat.mainTextureScale = new Vector2(Mathf.Max(1f, s.x * 10f / 12f), Mathf.Max(1f, s.z * 10f / 12f));
                mat.EnableKeyword("_EMISSION");
            }
            startAt = Time.time + startDelay;
        }

        public void Configure(LevelConfig c)
        {
            if (c == null) return;
            riseSpeed = c.riseSpeed;
            startDelay = c.startDelay;
            surgeInterval = c.surgeInterval;
            surgeDuration = c.surgeDuration;
            surgeMultiplier = c.surgeMultiplier;
            SetY(c.lavaStartY);
            startAt = Time.time + startDelay;
            nextSurge = surgeInterval > 0f ? startAt + surgeInterval : float.PositiveInfinity;
            surgeEnd = 0f;
        }

        public void Slow(float seconds) => slowUntil = Mathf.Max(slowUntil, Time.time) + seconds;

        /// <summary>Drop the lava to y and give the player a short grace period.</summary>
        public void DropTo(float y, float grace = 1.5f)
        {
            SetY(y);
            startAt = Time.time + grace;
            surgeEnd = 0f;
            if (surgeInterval > 0f) nextSurge = startAt + surgeInterval;
        }

        void SetY(float y)
        {
            Vector3 p = transform.position;
            p.y = y;
            transform.position = p;
        }

        void Update()
        {
            AnimateSurface();
            CurrentSpeed = 0f;
            if (!Running || Time.time < startAt) return;

            if (Time.time >= nextSurge)
            {
                surgeEnd = Time.time + surgeDuration;
                nextSurge = Time.time + surgeInterval;
            }

            float speed = riseSpeed;
            if (IsSurging) speed *= surgeMultiplier;
            if (IsSlowed) speed *= slowFactor;
            CurrentSpeed = speed;
            transform.position += Vector3.up * (speed * Time.deltaTime);
        }

        void AnimateSurface()
        {
            if (mat == null) return;
            mat.mainTextureOffset += scrollSpeed * Time.deltaTime;
            float pulse = (IsSurging ? 1.6f : 1f) * (1f + 0.25f * Mathf.Sin(Time.time * (IsSurging ? 9f : 2f)));
            mat.SetColor("_EmissionColor", emission * pulse);
        }

        public void SetRumble(float closeness01)
        {
            if (rumble == null) return;
            rumble.volume = Mathf.Lerp(0.15f, 1f, closeness01);
            rumble.pitch = Mathf.Lerp(0.8f, 1.2f, closeness01);
        }

        static Texture2D MakeLavaTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "LavaNoise" };
            Color dark = new Color(0.35f, 0.03f, 0.0f);
            Color mid = new Color(0.95f, 0.25f, 0.02f);
            Color hot = new Color(1f, 0.85f, 0.3f);
            float seedX = Random.value * 100f, seedY = Random.value * 100f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // tileable-ish fractal noise using wrapped coordinates
                float u = (float)x / size, v = (float)y / size;
                float n = 0f, amp = 0.5f, freq = 4f;
                for (int o = 0; o < 4; o++)
                {
                    float a = Mathf.PerlinNoise(seedX + Mathf.Cos(u * Mathf.PI * 2f) * freq, seedY + Mathf.Sin(u * Mathf.PI * 2f) * freq + v * 0f);
                    float b = Mathf.PerlinNoise(seedX + 37f + Mathf.Cos(v * Mathf.PI * 2f) * freq, seedY + 11f + Mathf.Sin(v * Mathf.PI * 2f) * freq);
                    n += (a * b * 2f) * amp;
                    amp *= 0.5f; freq *= 2f;
                }
                n = Mathf.Clamp01(n);
                Color c = n < 0.5f ? Color.Lerp(dark, mid, n * 2f) : Color.Lerp(mid, hot, (n - 0.5f) * 2f);
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return tex;
        }
    }
}
