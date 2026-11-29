using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LavaGalli
{
    /// <summary>Title screen + level select with locks, best stars and pearls. Built in code.</summary>
    public class MainMenu : MonoBehaviour
    {
        public string[] levelScenes = { "L1_OldCity", "L2_CharminarBazaar", "L3_TankBundFlyover" };
        public string[] levelNames = { "Old City Galli", "Charminar Bazaar", "Tank Bund Flyover" };
        public string[] levelBlurbs =
        {
            "Parked autos, benches and a chai stall. Learn to jump.",
            "Moving autos, crumbling crates and bouncy tarps. Watch for lava surges.",
            "Sinking water tanks and double-jump gaps up to the flyover."
        };

        Canvas canvas;

        void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Build();
        }

        void Build()
        {
            if (canvas != null) Destroy(canvas.gameObject);
            canvas = UIFactory.CreateCanvas("Menu Canvas");
            Transform root = canvas.transform;
            Vector2 c = new Vector2(0.5f, 0.5f);
            Vector2 top = new Vector2(0.5f, 1f);

            var title = UIFactory.MakeText("Title", root, "LAVA GALLI", 130, TextAnchor.MiddleCenter, UIFactory.Saffron, top, top, new Vector2(0, -60), new Vector2(1600, 170));
            title.fontStyle = FontStyle.Bold;
            UIFactory.MakeText("Sub", root, "The streets of Hyderabad are flooding with lava. Jump across autos, carts and chai stalls to survive.",
                34, TextAnchor.MiddleCenter, UIFactory.Cream, top, top, new Vector2(0, -230), new Vector2(1500, 90));

            for (int i = 0; i < levelScenes.Length; i++)
            {
                int level = i + 1;
                string scene = levelScenes[i];
                bool unlocked = SaveSystem.IsUnlocked(level);
                Vector2 pos = new Vector2((i - 1) * 560f, -20f);

                var card = UIFactory.MakeImage("Card" + level, root, UIFactory.PanelColor, c, c, pos, new Vector2(500, 470));
                var t = card.transform;
                UIFactory.MakeText("Num", t, $"Level {level}", 34, TextAnchor.MiddleCenter, UIFactory.Saffron, top, top, new Vector2(0, -40), new Vector2(460, 50));
                UIFactory.MakeText("Name", t, levelNames[i], 44, TextAnchor.MiddleCenter, Color.white, top, top, new Vector2(0, -95), new Vector2(480, 60)).fontStyle = FontStyle.Bold;
                UIFactory.MakeText("Blurb", t, levelBlurbs[i], 26, TextAnchor.UpperCenter, UIFactory.Cream, top, top, new Vector2(0, -150), new Vector2(440, 110));
                UIFactory.Stars(t, c, new Vector2(0, -50), 34f, SaveSystem.GetStars(level));
                UIFactory.MakeText("Pearls", t, $"Best pearls: {SaveSystem.GetPearls(level)}", 24, TextAnchor.MiddleCenter, UIFactory.Cream, c, c, new Vector2(0, -100), new Vector2(440, 40));
                var btn = UIFactory.MakeButton(t, unlocked ? "Play" : "Locked", new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(300, 80),
                    () => SceneManager.LoadScene(scene), unlocked ? UIFactory.Saffron : new Color(0.3f, 0.3f, 0.3f));
                btn.interactable = unlocked;
            }

            Vector2 bottom = new Vector2(0.5f, 0f);
            UIFactory.MakeText("Pearls", root, $"Hyderabadi pearls collected: {SaveSystem.TotalPearls}", 32, TextAnchor.MiddleCenter, UIFactory.Cream, bottom, bottom, new Vector2(0, 200), new Vector2(1000, 50));
            UIFactory.MakeText("Help", root, "WASD / left stick to move   Mouse / right stick to look   Space / A to jump   Esc to pause\n" +
                "Osmania biscuit = points   Irani chai = slows the lava   Bangle = double jump   Pearl = rare bonus   Chai stall roof = checkpoint",
                24, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.75f), bottom, bottom, new Vector2(0, 120), new Vector2(1700, 80));
            UIFactory.MakeButton(root, "Reset Progress", bottom, new Vector2(-170, 45), new Vector2(300, 60), () => { SaveSystem.ResetAll(); Build(); }, new Color(0.45f, 0.2f, 0.2f));
            UIFactory.MakeButton(root, "Quit", bottom, new Vector2(170, 45), new Vector2(300, 60), Quit, new Color(0.35f, 0.25f, 0.6f));
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
