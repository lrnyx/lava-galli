using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace LavaGalli
{
    /// <summary>
    /// In-level UI built in code: lava distance meter, timer/score, item counts, challenge checklist,
    /// power-up status, heat vignette, flash messages and the pause / burnt / escaped screens.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        LevelManager lm;
        Canvas canvas;

        Image heatVignette;
        Image lavaFill;
        Text lavaLabel;
        Text levelLabel;
        Text statsLabel;
        Text itemsLabel;
        Text challengesLabel;
        Text powerLabel;
        Text messageLabel;
        float messageUntil;

        GameObject pausePanel, deadPanel, winPanel;
        Text winBody;
        Image[] winStars;
        Button nextButton;

        public void Init(LevelManager manager)
        {
            lm = manager;
            canvas = UIFactory.CreateCanvas("HUD Canvas", 10);
            Transform root = canvas.transform;
            Vector2 c = new Vector2(0.5f, 0.5f);

            heatVignette = UIFactory.MakeImage("Heat", root, new Color(1f, 0.2f, 0f, 0f), c, c, Vector2.zero, Vector2.zero);
            heatVignette.raycastTarget = false;
            var hv = heatVignette.rectTransform;
            hv.anchorMin = Vector2.zero; hv.anchorMax = Vector2.one; hv.offsetMin = hv.offsetMax = Vector2.zero;

            // Top-centre: lava meter
            Vector2 top = new Vector2(0.5f, 1f);
            UIFactory.MakeImage("LavaBarBg", root, new Color(0f, 0f, 0f, 0.55f), top, top, new Vector2(0, -30), new Vector2(620, 34));
            lavaFill = UIFactory.MakeImage("LavaBarFill", root, new Color(1f, 0.45f, 0.05f), top, new Vector2(0f, 1f), new Vector2(-305, -34), new Vector2(610, 26));
            lavaLabel = UIFactory.MakeText("LavaLabel", root, "", 28, TextAnchor.MiddleCenter, Color.white, top, top, new Vector2(0, -72), new Vector2(800, 40));

            // Top-left: level, time, score
            Vector2 tl = new Vector2(0f, 1f);
            levelLabel = UIFactory.MakeText("Level", root, "", 38, TextAnchor.UpperLeft, UIFactory.Saffron, tl, tl, new Vector2(30, -20), new Vector2(600, 50));
            levelLabel.fontStyle = FontStyle.Bold;
            statsLabel = UIFactory.MakeText("Stats", root, "", 28, TextAnchor.UpperLeft, UIFactory.Cream, tl, tl, new Vector2(30, -72), new Vector2(600, 80));
            challengesLabel = UIFactory.MakeText("Challenges", root, "", 26, TextAnchor.UpperLeft, UIFactory.Cream, tl, tl, new Vector2(30, -160), new Vector2(700, 200));

            // Top-right: items
            Vector2 tr = new Vector2(1f, 1f);
            itemsLabel = UIFactory.MakeText("Items", root, "", 28, TextAnchor.UpperRight, UIFactory.Cream, tr, tr, new Vector2(-30, -20), new Vector2(500, 200));

            // Bottom-centre: power-ups, centre: messages
            Vector2 bottom = new Vector2(0.5f, 0f);
            powerLabel = UIFactory.MakeText("Power", root, "", 32, TextAnchor.LowerCenter, new Color(0.6f, 1f, 0.9f), bottom, bottom, new Vector2(0, 40), new Vector2(1200, 100));
            messageLabel = UIFactory.MakeText("Message", root, "", 56, TextAnchor.MiddleCenter, Color.white, c, c, new Vector2(0, 160), new Vector2(1400, 200));
            messageLabel.fontStyle = FontStyle.Bold;

            UIFactory.MakeText("Controls", root, "WASD move   Mouse look   Space jump   Esc pause   R restart", 22,
                TextAnchor.LowerRight, new Color(1f, 1f, 1f, 0.6f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20, 14), new Vector2(900, 30));

            BuildPausePanel(root);
            BuildDeadPanel(root);
            BuildWinPanel(root);

            lm.OnMessage += ShowMessage;
            lm.OnStateChanged += HandleState;
            levelLabel.text = lm.config != null ? $"Level {lm.config.levelNumber}: {lm.config.displayName}" : "Lava Galli";
        }

        void OnDestroy()
        {
            if (lm != null) { lm.OnMessage -= ShowMessage; lm.OnStateChanged -= HandleState; }
        }

        GameObject Panel(Transform root, string name, Vector2 size)
        {
            Vector2 c = new Vector2(0.5f, 0.5f);
            var dim = UIFactory.Stretch(name, root);
            dim.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
            UIFactory.MakeImage("Box", dim, UIFactory.PanelColor, c, c, Vector2.zero, size);
            dim.gameObject.SetActive(false);
            return dim.gameObject;
        }

        void BuildPausePanel(Transform root)
        {
            Vector2 c = new Vector2(0.5f, 0.5f);
            pausePanel = Panel(root, "PausePanel", new Vector2(700, 560));
            var t = pausePanel.transform;
            UIFactory.MakeText("Title", t, "Paused", 72, TextAnchor.MiddleCenter, UIFactory.Saffron, c, c, new Vector2(0, 190), new Vector2(600, 100)).fontStyle = FontStyle.Bold;
            UIFactory.MakeButton(t, "Resume", c, new Vector2(0, 60), new Vector2(420, 90), () => lm.Resume());
            UIFactory.MakeButton(t, "Restart", c, new Vector2(0, -50), new Vector2(420, 90), () => lm.Restart());
            UIFactory.MakeButton(t, "Main Menu", c, new Vector2(0, -160), new Vector2(420, 90), () => lm.GoToMenu(), new Color(0.35f, 0.25f, 0.6f));
        }

        void BuildDeadPanel(Transform root)
        {
            Vector2 c = new Vector2(0.5f, 0.5f);
            deadPanel = new GameObject("DeadPanel", typeof(RectTransform));
            deadPanel.transform.SetParent(root, false);
            var rt = (RectTransform)deadPanel.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            deadPanel.AddComponent<Image>().color = new Color(0.6f, 0.05f, 0f, 0.45f);
            UIFactory.MakeText("Burnt", deadPanel.transform, "Ayyo! The lava got you!", 80, TextAnchor.MiddleCenter, Color.white, c, c, new Vector2(0, 40), new Vector2(1600, 140)).fontStyle = FontStyle.Bold;
            UIFactory.MakeText("Sub", deadPanel.transform, "Respawning at the last chai stall...", 36, TextAnchor.MiddleCenter, UIFactory.Cream, c, c, new Vector2(0, -60), new Vector2(1200, 60));
            deadPanel.SetActive(false);
        }

        void BuildWinPanel(Transform root)
        {
            Vector2 c = new Vector2(0.5f, 0.5f);
            winPanel = Panel(root, "WinPanel", new Vector2(900, 760));
            var t = winPanel.transform;
            UIFactory.MakeText("Title", t, "You escaped!", 76, TextAnchor.MiddleCenter, UIFactory.Saffron, c, c, new Vector2(0, 290), new Vector2(800, 100)).fontStyle = FontStyle.Bold;
            winStars = UIFactory.Stars(t, c, new Vector2(0, 190), 60f, 0);
            winBody = UIFactory.MakeText("Body", t, "", 30, TextAnchor.UpperCenter, UIFactory.Cream, c, c, new Vector2(0, 40), new Vector2(800, 240));
            nextButton = UIFactory.MakeButton(t, "Next Level", c, new Vector2(0, -150), new Vector2(460, 90), () => lm.NextLevel());
            UIFactory.MakeButton(t, "Play Again", c, new Vector2(-150, -265), new Vector2(280, 80), () => lm.Restart(), new Color(0.2f, 0.55f, 0.35f));
            UIFactory.MakeButton(t, "Menu", c, new Vector2(150, -265), new Vector2(280, 80), () => lm.GoToMenu(), new Color(0.35f, 0.25f, 0.6f));
        }

        void ShowMessage(string text, float seconds)
        {
            messageLabel.text = text;
            messageUntil = Time.unscaledTime + seconds;
        }

        void HandleState(GameState s)
        {
            pausePanel.SetActive(s == GameState.Paused);
            deadPanel.SetActive(s == GameState.Dead);
            winPanel.SetActive(s == GameState.Won);
            if (s == GameState.Won) FillWin();
        }

        void FillWin()
        {
            for (int i = 0; i < 3; i++)
                winStars[i].color = i < lm.StarsEarned ? new Color(1f, 0.82f, 0.15f) : new Color(0.3f, 0.25f, 0.25f, 0.9f);

            var sb = new StringBuilder();
            sb.AppendLine($"Time {FormatTime(lm.Stats.elapsed)}    Deaths {lm.Stats.deaths}    Score {lm.Stats.score}");
            sb.AppendLine();
            if (lm.config != null)
                foreach (var ch in lm.config.challenges)
                {
                    bool ok = ChallengeEvaluator.Status(ch, lm.Stats, true) == ChallengeStatus.Complete;
                    sb.AppendLine($"<color={(ok ? "#7CFF8A" : "#FF7A6A")}>{(ok ? "[done]" : "[missed]")}</color>  {ChallengeEvaluator.Describe(ch)}");
                }
            winBody.text = sb.ToString();
            nextButton.gameObject.SetActive(lm.HasNextLevel);
        }

        void Update()
        {
            if (lm == null) return;

            // Lava meter: full = safe (8m+), empty = touching.
            float dist = lm.LavaDistance;
            float safe01 = Mathf.Clamp01(dist / 8f);
            lavaFill.rectTransform.sizeDelta = new Vector2(610f * safe01, 26f);
            lavaFill.color = Color.Lerp(new Color(1f, 0.1f, 0f), new Color(1f, 0.75f, 0.1f), safe01);
            var lava = lm.lava;
            string lavaState = lava.SecondsUntilStart > 0f ? $"Lava starts in {Mathf.CeilToInt(lava.SecondsUntilStart)}s"
                : lava.IsSurging ? "<color=#FF5030>LAVA SURGE!</color>"
                : $"Lava {dist:0.0} m below you";
            lavaLabel.text = lavaState;

            float heat = Mathf.InverseLerp(4f, 0.3f, dist);
            heatVignette.color = new Color(1f, 0.2f, 0f, heat * 0.35f * (0.8f + 0.2f * Mathf.Sin(Time.time * 8f)));

            var s = lm.Stats;
            statsLabel.text = $"Time {FormatTime(s.elapsed)}    Score {s.score}\nHeight {lm.Player.transform.position.y:0} m    Deaths {s.deaths}";
            itemsLabel.text =
                $"Osmania biscuits  {s.Count(PickupType.OsmaniaBiscuit)}\n" +
                $"Pearls  {s.Count(PickupType.Pearl)}\n" +
                $"Irani chai  {s.Count(PickupType.IraniChai)}\n" +
                $"Bangles  {s.Count(PickupType.Bangle)}";

            if (lm.config != null && lm.config.challenges != null)
            {
                var sb = new StringBuilder("<b>Challenges</b>\n");
                foreach (var ch in lm.config.challenges)
                {
                    var st = ChallengeEvaluator.Status(ch, s, false);
                    string mark = st == ChallengeStatus.Complete ? "<color=#7CFF8A>[x]</color>"
                        : st == ChallengeStatus.Failed ? "<color=#FF7A6A>[-]</color>" : "[  ]";
                    string prog = ChallengeEvaluator.Progress(ch, s);
                    sb.AppendLine($"{mark} {ChallengeEvaluator.Describe(ch)}{(prog.Length > 0 && st == ChallengeStatus.InProgress ? $"  ({prog})" : "")}");
                }
                challengesLabel.text = sb.ToString();
            }

            var p = lm.Player;
            string power = "";
            if (lava.IsSlowed) power += $"Chai calm: lava slowed {lava.SlowRemaining:0.0}s    ";
            if (p.HasDoubleJump) power += $"Bangle: double jump {p.DoubleJumpRemaining:0.0}s";
            powerLabel.text = power;

            if (Time.unscaledTime > messageUntil) messageLabel.text = "";
        }

        static string FormatTime(float t) => $"{(int)(t / 60f)}:{(int)(t % 60f):00}";
    }
}
