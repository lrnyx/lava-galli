using UnityEngine;

namespace LavaGalli
{
    /// <summary>The safe spot at the top of the level (rooftop, Charminar balcony, flyover).</summary>
    public class GoalZone : MonoBehaviour
    {
        public Vector3 zoneCenter = new Vector3(0f, 1.5f, 0f);
        public Vector3 zoneSize = new Vector3(6f, 3f, 6f);

        void Update()
        {
            var lm = LevelManager.Instance;
            if (lm == null || lm.Player == null || lm.State != GameState.Playing) return;
            if (ZoneUtil.Contains(transform, zoneCenter, zoneSize, lm.Player.transform.position + Vector3.up * 0.2f))
                lm.CompleteLevel();
        }

        void OnDrawGizmos() => ZoneUtil.DrawGizmo(transform, zoneCenter, zoneSize, new Color(1f, 0.85f, 0.1f, 0.9f));
    }
}
