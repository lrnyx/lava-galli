using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LavaGalli.EditorTools
{
    /// <summary>
    /// Renders still screenshots of every scene without entering Play mode.
    /// Batchmode: -executeMethod LavaGalli.EditorTools.ShotTaker.CaptureAll -shotDir /some/folder
    /// Editor:   Tools > Lava Galli > Capture Screenshots (saves to the project's Screenshots folder).
    /// </summary>
    public static class ShotTaker
    {
        const int W = 1600, H = 900;

        [MenuItem("Tools/Lava Galli/Capture Screenshots", priority = 40)]
        public static void CaptureFromMenu() => Capture(Path.GetFullPath("Screenshots"));

        /// <summary>Batchmode: rebuild every scene, then capture.</summary>
        public static void BuildAndCapture()
        {
            LevelBuilder.BuildAll();
            CaptureAll();
        }

        public static void CaptureAll()
        {
            string dir = Path.GetFullPath("Screenshots");
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-shotDir") dir = args[i + 1];
            Capture(dir);
        }

        static void Capture(string dir)
        {
            Directory.CreateDirectory(dir);
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/MainMenu.unity");
            Shoot(Camera.main, Path.Combine(dir, "menu.png"));

            foreach (var name in new[] { "L1_OldCity", "L2_CharminarBazaar", "L3_TankBundFlyover" })
            {
                EditorSceneManager.OpenScene($"Assets/_Game/Scenes/{name}.unity");
                var cam = Camera.main;
                var player = GameObject.Find("Player").transform;
                var platforms = GameObject.Find("Platforms").transform;

                // 1) gameplay view: behind the player at the start, like the third-person camera
                Place(cam, player.position, player.forward, 6.5f, 18f);
                Shoot(cam, Path.Combine(dir, $"{name}_start.png"));

                // 2) mid-level: move the player onto a platform about a third of the way in
                var mid = platforms.GetChild(Mathf.Min(platforms.childCount - 1, platforms.childCount / 3));
                player.position = mid.position + Vector3.up * 0.05f;
                var next = platforms.GetChild(Mathf.Min(platforms.childCount - 1, mid.GetSiblingIndex() + 1));
                Vector3 fwd = next.position - mid.position; fwd.y = 0f;
                Place(cam, player.position, fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward, 6.5f, 20f);
                Shoot(cam, Path.Combine(dir, $"{name}_mid.png"));

                // 3) high overview looking up the lane
                Vector3 c = mid.position;
                cam.transform.position = new Vector3(0f, c.y + 9f, c.z - 15f);
                cam.transform.LookAt(c + Vector3.up * 1f);
                Shoot(cam, Path.Combine(dir, $"{name}_side.png"));

                // 4) close-up of the player
                player.position = mid.position + Vector3.up * 0.05f;
                player.rotation = Quaternion.LookRotation(-fwd.normalized);
                cam.transform.position = player.position + player.forward * 2.6f + Vector3.up * 1.5f + player.right * 0.8f;
                cam.transform.LookAt(player.position + Vector3.up * 1.1f);
                Shoot(cam, Path.Combine(dir, $"{name}_player.png"));
            }
            Debug.Log("Lava Galli: screenshots saved to " + dir);
        }

        static void Place(Camera cam, Vector3 target, Vector3 forward, float dist, float pitch)
        {
            Vector3 pivot = target + Vector3.up * 1.6f;
            var rot = Quaternion.LookRotation(forward) * Quaternion.Euler(pitch, 0f, 0f);
            cam.transform.position = pivot - rot * Vector3.forward * dist;
            cam.transform.rotation = rot;
        }

        static void Shoot(Camera cam, string path)
        {
            // advance particle systems so embers and smoke are visible in a still frame
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (ps.transform.parent == null || ps.transform.parent.GetComponentInParent<ParticleSystem>() == null)
                    ps.Simulate(6f, true, true);

            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.aspect = (float)W / H;
            cam.Render();
            cam.targetTexture = prev;

            var old = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = old;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}
