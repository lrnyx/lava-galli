using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LavaGalli
{
    public enum GameState { Playing, Paused, Dead, Won }

    /// <summary>
    /// Runs one level: game state, lava death + respawn at the last chai stall, pickups,
    /// challenges, win and saving. Builds the HUD at runtime.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class LevelManager : MonoBehaviour
    {
        public static LevelManager Instance { get; private set; }
        public static float PlatformSpeedMultiplier = 1f;

        public LevelConfig config;
        public PlayerController player;
        public LavaRiser lava;
        public ThirdPersonCamera cameraRig;
        public Transform startPoint;
        public string menuScene = "MainMenu";
        public float respawnDelay = 1.4f;

        public PlayerController Player => player;
        public GameState State { get; private set; } = GameState.Playing;
        public RunStats Stats { get; private set; } = new RunStats();
        public int StarsEarned { get; private set; }
        public float LavaDistance => player != null && lava != null ? player.transform.position.y - lava.CurrentY : 99f;

        public event Action<string, float> OnMessage;
        public event Action<GameState> OnStateChanged;

        Checkpoint lastCheckpoint;
        Vector3 respawnPosition;
        float respawnYaw;
        Platform[] platforms;
        HUD hud;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            PlatformSpeedMultiplier = config != null ? config.platformSpeedMultiplier : 1f;
        }

        void Start()
        {
            if (player == null) player = FindFirstObjectByType<PlayerController>();
            if (lava == null) lava = FindFirstObjectByType<LavaRiser>();
            if (cameraRig == null) cameraRig = FindFirstObjectByType<ThirdPersonCamera>();

            lava.Configure(config);
            respawnPosition = startPoint != null ? startPoint.position : player.transform.position;
            respawnYaw = startPoint != null ? startPoint.eulerAngles.y : player.transform.eulerAngles.y;
            platforms = FindObjectsByType<Platform>(FindObjectsSortMode.None);

            hud = gameObject.AddComponent<HUD>();
            hud.Init(this);

            SetState(GameState.Playing);
            string name = config != null ? config.displayName : SceneManager.GetActiveScene().name;
            Message($"{name}\nThe lava is rising. Climb!", 3.5f);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void Update()
        {
            if (GameInput.PausePressed)
            {
                if (State == GameState.Playing) SetState(GameState.Paused);
                else if (State == GameState.Paused) SetState(GameState.Playing);
            }
            if (GameInput.RestartPressed && State != GameState.Dead) Restart();

            if (State != GameState.Playing) return;

            Stats.elapsed += Time.deltaTime;
            lava.SetRumble(Mathf.InverseLerp(8f, 0.5f, LavaDistance));
            if (player.transform.position.y < lava.CurrentY + 0.05f) Die();
        }

        // ---------------------------------------------------------------- state

        void SetState(GameState s)
        {
            State = s;
            bool playing = s == GameState.Playing;
            Time.timeScale = s == GameState.Paused ? 0f : 1f;
            player.InputEnabled = playing;
            lava.Running = playing;
            if (cameraRig != null) cameraRig.LookEnabled = playing;
            Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !playing;
            OnStateChanged?.Invoke(s);
        }

        public void Resume() { if (State == GameState.Paused) SetState(GameState.Playing); }

        void Die()
        {
            Stats.deaths++;
            SetState(GameState.Dead);
            StartCoroutine(RespawnRoutine());
        }

        IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(respawnDelay);
            player.Teleport(respawnPosition, respawnYaw);
            float lavaTarget = respawnPosition.y - (config != null ? config.respawnLavaDrop : 5f);
            if (config != null) lavaTarget = Mathf.Max(lavaTarget, config.lavaStartY);
            lava.DropTo(Mathf.Min(lava.CurrentY, lavaTarget));
            foreach (var p in platforms) if (p != null) p.ResetPlatform();
            if (cameraRig != null) cameraRig.SnapBehind();
            SetState(GameState.Playing);
            Message(lastCheckpoint != null ? "Back at the chai stall. Go!" : "Try again. Go!", 1.5f);
        }

        // ---------------------------------------------------------------- gameplay events

        public void ReachCheckpoint(Checkpoint cp)
        {
            if (cp == lastCheckpoint) return;
            if (lastCheckpoint != null) lastCheckpoint.SetActive(false);
            lastCheckpoint = cp;
            cp.SetActive(true);
            respawnPosition = cp.RespawnPosition;
            respawnYaw = cp.RespawnYaw;
            Message("Checkpoint! Chai stall saved.", 2f);
        }

        public void OnPickup(Pickup p)
        {
            Stats.Add(p.type);
            switch (p.type)
            {
                case PickupType.IraniChai:
                    lava.Slow(config != null ? config.chaiSlowSeconds : 5f);
                    Message("Irani Chai! The lava slows down.", 1.5f);
                    break;
                case PickupType.Bangle:
                    player.GrantDoubleJump(config != null ? config.bangleDoubleJumpSeconds : 10f);
                    Message("Lucky bangle! Double jump unlocked.", 1.5f);
                    break;
                case PickupType.Pearl:
                    Message("A Hyderabadi pearl! +100", 1.5f);
                    break;
            }
        }

        public void CompleteLevel()
        {
            if (State != GameState.Playing) return;
            var challenges = config != null ? config.challenges : null;
            StarsEarned = ChallengeEvaluator.Stars(challenges, Stats);
            Stats.score += Mathf.Max(0, 300 - Mathf.RoundToInt(Stats.elapsed)) + StarsEarned * 100;
            if (config != null) SaveSystem.RecordResult(config.levelNumber, StarsEarned, Stats.Count(PickupType.Pearl));
            SetState(GameState.Won);
        }

        public void Message(string text, float seconds = 2f) => OnMessage?.Invoke(text, seconds);

        // ---------------------------------------------------------------- navigation

        public bool HasNextLevel => config != null && !string.IsNullOrEmpty(config.nextScene);
        public void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        public void NextLevel() { if (HasNextLevel) SceneManager.LoadScene(config.nextScene); else GoToMenu(); }
        public void GoToMenu() => SceneManager.LoadScene(menuScene);
    }
}
