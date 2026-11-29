using UnityEngine;

namespace LavaGalli
{
    /// <summary>
    /// Simple orbit follow camera with wall collision. Kept dependency-free (no Cinemachine needed),
    /// so the project works straight out of the URP template.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class ThirdPersonCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 pivotOffset = new Vector3(0f, 1.6f, 0f);
        public float distance = 6.5f;
        public float minDistance = 1.2f;
        public float minPitch = -25f;
        public float maxPitch = 70f;
        public float collisionRadius = 0.25f;
        public float followSharpness = 18f;

        [HideInInspector] public float yaw;
        [HideInInspector] public float pitch = 18f;
        public bool LookEnabled { get; set; } = true;

        Vector3 pivot;

        void Start() => SnapBehind();

        public void SnapBehind()
        {
            if (target == null) return;
            yaw = target.eulerAngles.y;
            pitch = 18f;
            pivot = target.position + pivotOffset;
            Apply();
        }

        void LateUpdate()
        {
            if (target == null) return;
            if (LookEnabled)
            {
                Vector2 look = GameInput.Look;
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
            }
            Vector3 desired = target.position + pivotOffset;
            pivot = Vector3.Lerp(pivot, desired, 1f - Mathf.Exp(-followSharpness * Time.unscaledDeltaTime));
            Apply();
        }

        void Apply()
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 dir = rot * Vector3.back;
            float d = distance;
            if (Physics.SphereCast(pivot, collisionRadius, dir, out RaycastHit hit, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                d = Mathf.Max(minDistance, hit.distance);
            }
            transform.SetPositionAndRotation(pivot + dir * d, rot);
        }
    }
}
