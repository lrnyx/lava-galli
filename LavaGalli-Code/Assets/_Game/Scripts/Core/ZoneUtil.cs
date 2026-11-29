using UnityEngine;

namespace LavaGalli
{
    /// <summary>
    /// Trigger-free zone checks. We test the player's position against a local-space box,
    /// which avoids any Rigidbody/CharacterController trigger quirks.
    /// </summary>
    public static class ZoneUtil
    {
        public static bool Contains(Transform zone, Vector3 localCenter, Vector3 size, Vector3 worldPoint)
        {
            Vector3 p = zone.InverseTransformPoint(worldPoint) - localCenter;
            Vector3 h = size * 0.5f;
            return Mathf.Abs(p.x) <= h.x && Mathf.Abs(p.y) <= h.y && Mathf.Abs(p.z) <= h.z;
        }

        public static void DrawGizmo(Transform zone, Vector3 localCenter, Vector3 size, Color c)
        {
            Gizmos.color = c;
            Gizmos.matrix = zone.localToWorldMatrix;
            Gizmos.DrawWireCube(localCenter, size);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
