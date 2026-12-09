using UnityEngine;

namespace LavaGalli
{
    /// <summary>
    /// Procedural run / jump animation for the blocky player: legs and arms swing with speed,
    /// arms go up in the air, and the body bobs and leans. Purely visual, no gameplay effect.
    /// Attach to the Player next to PlayerController; the level builder fills in the pivots.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class PlayerAnimator : MonoBehaviour
    {
        public Transform model;
        public Transform hipL, hipR, shoulderL, shoulderR;
        public float strideAngle = 40f;
        [Tooltip("Swing cycles per metre travelled.")] public float strideRate = 1.5f;
        public float bobHeight = 0.05f;
        public float leanAngle = 7f;
        public float blend = 14f;

        PlayerController controller;
        Vector3 modelBase;
        float phase;

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            if (model != null) modelBase = model.localPosition;
        }

        void LateUpdate()
        {
            Vector3 v = controller != null ? controller.Velocity : Vector3.zero;
            bool grounded = controller == null || controller.IsGrounded;
            float speed = new Vector2(v.x, v.z).magnitude;
            float run = Mathf.Clamp01(speed / 6.5f);
            float dt = Time.deltaTime;

            phase += speed * strideRate * dt;
            float s = Mathf.Sin(phase * Mathf.PI * 2f);

            Quaternion legL, legR, armL, armR;
            if (grounded)
            {
                float a = s * strideAngle * run;
                legL = Quaternion.Euler(-a, 0, 0);
                legR = Quaternion.Euler(a, 0, 0);
                armL = Quaternion.Euler(a * 0.9f, 0, -6f);
                armR = Quaternion.Euler(-a * 0.9f, 0, 6f);
            }
            else
            {
                // tucked jump pose, arms thrown up and out
                bool rising = v.y > 0f;
                legL = Quaternion.Euler(rising ? -45f : -20f, 0, 0);
                legR = Quaternion.Euler(rising ? 15f : 5f, 0, 0);
                armL = Quaternion.Euler(-30f, 0, rising ? -140f : -100f);
                armR = Quaternion.Euler(-30f, 0, rising ? 140f : 100f);
            }

            float k = 1f - Mathf.Exp(-blend * dt);
            Blend(hipL, legL, k); Blend(hipR, legR, k);
            Blend(shoulderL, armL, k); Blend(shoulderR, armR, k);

            if (model != null)
            {
                float bob = grounded ? Mathf.Abs(s) * bobHeight * run : 0f;
                model.localPosition = Vector3.Lerp(model.localPosition, modelBase + Vector3.up * bob, k);
                model.localRotation = Quaternion.Slerp(model.localRotation, Quaternion.Euler(leanAngle * run, 0, 0), k);
            }
        }

        static void Blend(Transform t, Quaternion target, float k)
        {
            if (t != null) t.localRotation = Quaternion.Slerp(t.localRotation, target, k);
        }
    }
}
