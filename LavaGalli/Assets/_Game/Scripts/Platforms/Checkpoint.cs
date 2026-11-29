using UnityEngine;

namespace LavaGalli
{
    /// <summary>
    /// Chai stall roof: reaching it saves your respawn point. The flag turns green when active.
    /// Sits next to a Platform component on the same object.
    /// </summary>
    public class Checkpoint : MonoBehaviour
    {
        public Vector3 zoneCenter = new Vector3(0f, 1f, 0f);
        public Vector3 zoneSize = new Vector3(3.2f, 2f, 3.2f);
        public Transform respawnPoint;
        public Renderer flag;
        public Color inactiveColor = new Color(0.85f, 0.15f, 0.1f);
        public Color activeColor = new Color(0.1f, 0.85f, 0.25f);

        public bool Activated { get; private set; }
        public Vector3 RespawnPosition => respawnPoint != null ? respawnPoint.position : transform.position + Vector3.up * 0.1f;
        public float RespawnYaw => transform.eulerAngles.y;

        MaterialPropertyBlock block;

        void Start() => SetFlag(inactiveColor);

        void Update()
        {
            var lm = LevelManager.Instance;
            if (lm == null || lm.Player == null || lm.State != GameState.Playing) return;
            if (ZoneUtil.Contains(transform, zoneCenter, zoneSize, lm.Player.transform.position + Vector3.up * 0.2f))
                lm.ReachCheckpoint(this);
        }

        public void SetActive(bool on)
        {
            Activated = on;
            SetFlag(on ? activeColor : inactiveColor);
        }

        void SetFlag(Color c)
        {
            if (flag == null) return;
            block ??= new MaterialPropertyBlock();
            flag.GetPropertyBlock(block);
            block.SetColor("_BaseColor", c);
            block.SetColor("_Color", c);
            flag.SetPropertyBlock(block);
        }

        void OnDrawGizmos() => ZoneUtil.DrawGizmo(transform, zoneCenter, zoneSize, new Color(0.2f, 1f, 0.3f, 0.8f));
    }
}
