using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LavaGalli.EditorTools
{
    /// <summary>
    /// Tools > Lava Galli > Build All Scenes
    /// Generates the main menu and all three levels out of primitives (autos, carts, benches,
    /// chai stalls, crates, tarps, water tanks, buildings), creates materials and LevelConfig assets,
    /// and registers everything in Build Settings. Re-run any time; it overwrites the generated files.
    /// Swap the primitive "Visual" children for real low-poly models later without touching gameplay.
    /// </summary>
    public static partial class LevelBuilder
    {
        const string Root = "Assets/_Game";
        const string MatDir = Root + "/Materials/Generated";
        const string SceneDir = Root + "/Scenes";
        const string ConfigDir = Root + "/ScriptableObjects/Levels";
        const float LaneHalfWidth = 5.5f;

        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static VolumeProfile volumeProfile;
        static Transform fxRoot;   // glows and shafts: kept out of the merged city so they can billboard
        static System.Random rng;

        enum Kind { Bench, ParkedAuto, MovingAuto, PushCart, ChaiStall, Crates, Tarp, WaterTank }
        enum Landmark { Rooftop, Charminar, Flyover }

        class Spec
        {
            public int number; public string scene, name, next; public int seed, steps;
            public float gapMin, gapMax, upMin, upMax, lateral;
            public int checkpointEvery, chaiEvery, doubleJumpEvery;
            public (Kind kind, float weight)[] weights;
            public Landmark landmark;
            public Color[] palette;
        }

        static readonly Spec[] Specs =
        {
            new Spec {
                number = 1, scene = "L1_OldCity", name = "Old City Galli", next = "L2_CharminarBazaar", seed = 11, steps = 28,
                gapMin = 1.0f, gapMax = 2.0f, upMin = 0.3f, upMax = 0.75f, lateral = 1.6f,
                checkpointEvery = 9, chaiEvery = 7, doubleJumpEvery = 0, landmark = Landmark.Rooftop,
                weights = new[] { (Kind.Bench, 3f), (Kind.ParkedAuto, 3f), (Kind.PushCart, 2f), (Kind.MovingAuto, 0.6f) },
                palette = new[] { Hex("F2C6B4"), Hex("F6E3A1"), Hex("A8D5BA"), Hex("E8A87C"), Hex("C3B1E1"), Hex("F4F1DE") }
            },
            new Spec {
                number = 2, scene = "L2_CharminarBazaar", name = "Charminar Bazaar", next = "L3_TankBundFlyover", seed = 22, steps = 38,
                gapMin = 1.3f, gapMax = 2.5f, upMin = 0.4f, upMax = 0.9f, lateral = 1.9f,
                checkpointEvery = 10, chaiEvery = 6, doubleJumpEvery = 0, landmark = Landmark.Charminar,
                weights = new[] { (Kind.Bench, 1f), (Kind.ParkedAuto, 2f), (Kind.MovingAuto, 2.5f), (Kind.PushCart, 2f), (Kind.Crates, 2f), (Kind.Tarp, 1.2f) },
                palette = new[] { Hex("E9D8A6"), Hex("D9A066"), Hex("EE9B00"), Hex("94D2BD"), Hex("CA6702"), Hex("F2E8CF") }
            },
            new Spec {
                number = 3, scene = "L3_TankBundFlyover", name = "Tank Bund Flyover", next = "", seed = 33, steps = 46,
                gapMin = 1.5f, gapMax = 2.7f, upMin = 0.5f, upMax = 1.0f, lateral = 2.0f,
                checkpointEvery = 11, chaiEvery = 6, doubleJumpEvery = 9, landmark = Landmark.Flyover,
                weights = new[] { (Kind.ParkedAuto, 1f), (Kind.MovingAuto, 3f), (Kind.PushCart, 1.5f), (Kind.Crates, 2.5f), (Kind.Tarp, 1.5f), (Kind.WaterTank, 2.5f) },
                palette = new[] { Hex("BFC0C0"), Hex("EAE2B7"), Hex("8ECAE6"), Hex("FFB703"), Hex("D4A373"), Hex("CCD5AE") }
            },
        };

        // ================================================================ entry points

        [MenuItem("Tools/Lava Galli/Build All Scenes", priority = 0)]
        public static void BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Lava Galli: stop Play mode before building scenes.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolders();
            Mats.Clear();
            Textures.Clear();
            TunePipeline();
            volumeProfile = BuildVolumeProfile();

            var scenePaths = new List<string> { BuildMenuScene() };
            foreach (var spec in Specs)
            {
                var cfg = CreateConfig(spec);
                scenePaths.Add(BuildLevelScene(spec, cfg));
            }
            EditorBuildSettings.scenes = scenePaths.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(scenePaths[0]);
            Debug.Log("Lava Galli: built MainMenu + 3 levels and added them to Build Settings. Press Play to start.");
        }

        [MenuItem("Tools/Lava Galli/Reset Saved Progress", priority = 20)]
        public static void ResetProgress()
        {
            SaveSystem.ResetAll();
            Debug.Log("Lava Galli: progress reset.");
        }

        static void EnsureFolders()
        {
            foreach (var d in new[] { MatDir, SceneDir, ConfigDir }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
        }

        // ================================================================ configs

        static LevelConfig CreateConfig(Spec s)
        {
            string path = $"{ConfigDir}/Level{s.number}.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<LevelConfig>(path);
            if (cfg == null) { cfg = ScriptableObject.CreateInstance<LevelConfig>(); AssetDatabase.CreateAsset(cfg, path); }

            cfg.levelNumber = s.number;
            cfg.displayName = s.name;
            cfg.nextScene = s.next;
            cfg.lavaStartY = -0.5f;
            cfg.respawnLavaDrop = 5f;
            switch (s.number)
            {
                case 1:
                    cfg.tagline = "Learn the ropes in the lanes of the Old City.";
                    cfg.startDelay = 5f; cfg.riseSpeed = 0.12f; cfg.surgeInterval = 0f; cfg.platformSpeedMultiplier = 0.8f;
                    cfg.challenges = new[]
                    {
                        new ChallengeDef { type = ChallengeType.CollectCount, pickup = PickupType.OsmaniaBiscuit, targetCount = 8 },
                        new ChallengeDef { type = ChallengeType.FinishUnderTime, timeLimit = 110f },
                        new ChallengeDef { type = ChallengeType.NoDeaths },
                    };
                    break;
                case 2:
                    cfg.tagline = "Weave through the bazaar before the lava swallows the Charminar.";
                    cfg.startDelay = 4f; cfg.riseSpeed = 0.19f; cfg.surgeInterval = 25f; cfg.surgeDuration = 4f; cfg.surgeMultiplier = 2.2f;
                    cfg.platformSpeedMultiplier = 1f;
                    cfg.challenges = new[]
                    {
                        new ChallengeDef { type = ChallengeType.CollectCount, pickup = PickupType.Pearl, targetCount = 3 },
                        new ChallengeDef { type = ChallengeType.FinishUnderTime, timeLimit = 160f },
                        new ChallengeDef { type = ChallengeType.MaxDeaths, targetCount = 2 },
                    };
                    break;
                default:
                    cfg.tagline = "Climb to the flyover above Hussain Sagar.";
                    cfg.startDelay = 4f; cfg.riseSpeed = 0.26f; cfg.surgeInterval = 18f; cfg.surgeDuration = 4f; cfg.surgeMultiplier = 2.4f;
                    cfg.platformSpeedMultiplier = 1.25f;
                    cfg.challenges = new[]
                    {
                        new ChallengeDef { type = ChallengeType.CollectCount, pickup = PickupType.OsmaniaBiscuit, targetCount = 14 },
                        new ChallengeDef { type = ChallengeType.FinishUnderTime, timeLimit = 210f },
                        new ChallengeDef { type = ChallengeType.NoDeaths },
                    };
                    break;
            }
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        // ================================================================ menu scene

        static string BuildMenuScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            fxRoot = null;
            RoundedCache.Clear();
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.transform.position = new Vector3(0, 3, -9);
            camGo.transform.eulerAngles = new Vector3(8, 0, 0);
            SetupCamera(cam);
            SetupSkyAndLight(false);
            AddGlobalVolume(volumeProfile);

            // A little auto-rickshaw on a lava pool behind the menu.
            // a lava sea out to the horizon; its own material so the texture keeps the same scale as in the levels
            var seaMat = new Material(LavaMat()) { name = "Lava Sea" };
            seaMat.mainTextureScale = LavaMat().mainTextureScale * (40f / 3f);
            var lava = Prim(PrimitiveType.Plane, "Lava", null, new Vector3(0, 0, 150f), new Vector3(40, 1, 40), seaMat);
            lava.AddComponent<LavaRiser>().riseSpeed = 0f;
            var near = new GameObject("Ember Area").transform;   // keep embers near the camera
            near.position = new Vector3(0, 0, 6f);
            near.localScale = new Vector3(3, 1, 3);
            AddLavaParticles(near.gameObject, 30f);
            var auto = BuildAuto(null, new Vector3(0, 1.8f, 2f), false);
            auto.transform.eulerAngles = new Vector3(0, 35, 0);
            Object.DestroyImmediate(auto.GetComponent<Platform>());

            new GameObject("MainMenu").AddComponent<MainMenu>();
            string path = $"{SceneDir}/MainMenu.unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        // ================================================================ level scene

        static string BuildLevelScene(Spec spec, LevelConfig cfg)
        {
            rng = new System.Random(spec.seed);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoundedCache.Clear();
            SetupSkyAndLight(true);
            AddGlobalVolume(volumeProfile);

            var level = new GameObject("Level").transform;
            var platformsRoot = new GameObject("Platforms").transform; platformsRoot.SetParent(level);
            var pickupsRoot = new GameObject("Pickups").transform; pickupsRoot.SetParent(level);
            var cityRoot = new GameObject("City").transform; cityRoot.SetParent(level);
            fxRoot = new GameObject("Light FX").transform; fxRoot.SetParent(level);

            // ---------------- path of platforms
            var path = new List<Vector3>();          // top centres, used to size buildings
            Vector3 top = new Vector3(0, 1.0f, 0);
            Kind prev = Kind.ChaiStall;
            var start = BuildChaiStall(platformsRoot, top, false);
            path.Add(top);
            float prevHalfLen = HalfLength(prev);
            int pearlsOwed = 0;   // pearls whose chosen step was unsuitable roll over to the next stable one
            var pearlSteps = new HashSet<int>();
            while (pearlSteps.Count < 3) pearlSteps.Add(Range(spec.steps / 5, spec.steps * 3 / 4));

            for (int i = 1; i <= spec.steps; i++)
            {
                bool checkpoint = spec.checkpointEvery > 0 && i % spec.checkpointEvery == 0;
                bool djGap = spec.doubleJumpEvery > 0 && i % spec.doubleJumpEvery == 0 && !checkpoint;
                bool djNext = spec.doubleJumpEvery > 0 && (i + 1) % spec.doubleJumpEvery == 0;

                Kind kind = checkpoint ? Kind.ChaiStall : Pick(spec.weights);
                if (djNext && !checkpoint && kind != Kind.ChaiStall) kind = Kind.Bench == kind || Kind.ParkedAuto == kind ? kind : Kind.ParkedAuto; // stable place for the bangle
                if (prev == Kind.Tarp && kind == Kind.Tarp) kind = Kind.ParkedAuto;

                float halfLen = HalfLength(kind);
                float gap = Lerp(spec.gapMin, spec.gapMax, (float)rng.NextDouble());
                float up = Lerp(spec.upMin, spec.upMax, (float)rng.NextDouble());
                if (prev == Kind.Tarp) { up = 2.3f; gap = Mathf.Min(gap, 1.9f); }
                if (djGap) { up = 2.5f; gap = 2.1f; }

                float x = Mathf.Clamp(top.x + Lerp(-spec.lateral, spec.lateral, (float)rng.NextDouble()), -2.6f, 2.6f);
                if (kind == Kind.MovingAuto) x = Mathf.Clamp(x, -1.8f, 1.8f);
                top = new Vector3(x, top.y + up, top.z + prevHalfLen + gap + halfLen);
                path.Add(top);

                GameObject go = kind switch
                {
                    Kind.Bench => BuildBench(platformsRoot, top),
                    Kind.ParkedAuto => BuildAuto(platformsRoot, top, false),
                    Kind.MovingAuto => BuildAuto(platformsRoot, top, true),
                    Kind.PushCart => BuildCart(platformsRoot, top, rng.NextDouble() < 0.5),
                    Kind.ChaiStall => BuildChaiStall(platformsRoot, top, true),
                    Kind.Crates => BuildCrates(platformsRoot, top),
                    Kind.Tarp => BuildTarp(platformsRoot, top),
                    _ => BuildWaterTank(platformsRoot, top),
                };
                go.name = $"{i:00}_{kind}";

                // ---------------- pickups
                if (pearlSteps.Contains(i)) pearlsOwed++;
                bool stable = kind == Kind.Bench || kind == Kind.ParkedAuto || kind == Kind.ChaiStall || kind == Kind.PushCart && !go.GetComponent<MovingPlatform>();
                if (djNext && !checkpoint)
                    MakePickup(pickupsRoot, PickupType.Bangle, top + Vector3.up * 0.9f, 6f);
                else if (stable && spec.chaiEvery > 0 && i % spec.chaiEvery == 0)
                    MakePickup(pickupsRoot, PickupType.IraniChai, top + Vector3.up * 0.9f, 10f);
                else if (pearlsOwed > 0 && stable)
                {
                    pearlsOwed--;
                    // rare: floats high above the platform, needs a jump from it
                    MakePickup(pickupsRoot, PickupType.Pearl, top + Vector3.up * 2.1f, 0f);
                }
                else if (rng.NextDouble() < 0.55)
                {
                    // biscuit in the air on the way to this platform
                    Vector3 mid = Vector3.Lerp(path[path.Count - 2], top, 0.5f) + Vector3.up * 1.4f;
                    MakePickup(pickupsRoot, PickupType.OsmaniaBiscuit, mid, 0f);
                }

                prev = kind;
                prevHalfLen = halfLen;
            }

            // ---------------- goal landmark
            Vector3 goalTop = new Vector3(0, top.y + 0.6f, top.z + prevHalfLen + 2.0f + 4f);
            path.Add(goalTop);
            BuildLandmark(spec.landmark, level, goalTop);
            for (int k = 0; k < pearlsOwed; k++) // safety net: never leave the 3-pearl challenge impossible
                MakePickup(pickupsRoot, PickupType.Pearl, goalTop + new Vector3(-2f + k * 2f, 2.1f, 0f), 0f);

            float endZ = goalTop.z + 25f;
            BuildStreet(cityRoot, -15f, endZ);
            BuildBuildings(cityRoot, spec, path, -15f, endZ);
            CombineStatic(cityRoot, spec.scene);
            AddLightShafts(fxRoot, path, -15f, endZ);

            // ---------------- lava
            float len = endZ + 30f;
            var lavaGo = Prim(PrimitiveType.Plane, "Lava", level, new Vector3(0, cfg.lavaStartY, len * 0.5f - 25f), new Vector3(6f, 1f, len / 10f), LavaMat());
            var lava = lavaGo.AddComponent<LavaRiser>();
            AddLavaParticles(lavaGo, LaneHalfWidth * 2f + 2f);
            AddHeatHaze(lavaGo, -10f, endZ);
            var lavaLight = new GameObject("Lava Glow").AddComponent<Light>();
            lavaLight.transform.SetParent(lavaGo.transform, false);
            lavaLight.transform.localPosition = new Vector3(0, 0.5f, 0);
            lavaLight.transform.localEulerAngles = new Vector3(-90, 0, 0);
            lavaLight.type = LightType.Directional;
            lavaLight.color = new Color(1f, 0.45f, 0.15f);
            lavaLight.intensity = 0.3f;
            lavaLight.shadows = LightShadows.None;

            // ---------------- player + camera + manager
            var player = BuildPlayer(start.transform.position + Vector3.up * 0.05f);
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.farClipPlane = 500f;
            cam.fieldOfView = 62f;
            SetupCamera(cam);
            var rig = camGo.AddComponent<ThirdPersonCamera>();
            rig.target = player.transform;
            camGo.transform.position = player.transform.position + new Vector3(0, 3, -6);
            player.cameraTransform = camGo.transform;

            var startPoint = new GameObject("StartPoint").transform;
            startPoint.SetParent(level);
            startPoint.position = player.transform.position;

            var mgr = new GameObject("LevelManager").AddComponent<LevelManager>();
            mgr.config = cfg;
            mgr.player = player;
            mgr.lava = lava;
            mgr.cameraRig = rig;
            mgr.startPoint = startPoint;

            string scenePath = $"{SceneDir}/{spec.scene}.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            return scenePath;
        }

        // ================================================================ builders: platforms
        // Each platform root sits at the TOP CENTRE of its walkable surface.
        // Visual parts live under a "Visual" child (shaken / squashed by scripts, easy to replace with models).

        static float HalfLength(Kind k) => k switch
        {
            Kind.Bench => 1.2f,
            Kind.ParkedAuto => 1.3f,
            Kind.MovingAuto => 0.75f, // turned sideways
            Kind.PushCart => 1.1f,
            Kind.ChaiStall => 1.7f,
            Kind.Crates => 0.85f,
            Kind.Tarp => 1.1f,
            _ => 0.95f,
        };

        static GameObject PlatformRoot<T>(Transform parent, Vector3 top, string name, Vector3 colliderSize, string label) where T : Platform
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = top;
            var box = go.AddComponent<BoxCollider>();
            box.size = colliderSize;
            box.center = new Vector3(0, -colliderSize.y * 0.5f, 0);
            var p = go.AddComponent<T>();
            p.displayName = label;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            return go;
        }

        static Transform V(GameObject root) => root.transform.Find("Visual");

        static void Bamboo(Transform visual, float fromY, Vector3 localXZ)
        {
            // bamboo scaffolding pole from the platform down to the street
            float h = fromY;
            if (h <= 0.1f) return;
            Prim(PrimitiveType.Cylinder, "Bamboo", visual, new Vector3(localXZ.x, localXZ.y - h * 0.5f, localXZ.z), new Vector3(0.12f, h * 0.5f, 0.12f), Mat("Bamboo", Hex("B08D57")));
        }

        static GameObject BuildBench(Transform parent, Vector3 top)
        {
            var go = PlatformRoot<Platform>(parent, top, "Bench", new Vector3(1.0f, 0.15f, 2.4f), "Bench");
            var v = V(go);
            var wood = Mat("BenchWood", Hex("9A6A3B"), 0.25f, null, WoodTex());
            var iron = Mat("Iron", Hex("2E2E2E"), 0.5f, null, null, null, 0.6f);
            Prim(PrimitiveType.Cube, "Seat", v, new Vector3(0, -0.075f, 0), new Vector3(1.0f, 0.15f, 2.4f), wood);
            Prim(PrimitiveType.Cube, "Back", v, new Vector3(-0.45f, 0.35f, 0), new Vector3(0.1f, 0.5f, 2.4f), wood);
            foreach (var z in new[] { -1f, 1f })
            foreach (var x in new[] { -0.4f, 0.4f })
                Prim(PrimitiveType.Cube, "Leg", v, new Vector3(x, -0.4f, z), new Vector3(0.08f, 0.5f, 0.08f), iron);
            Bamboo(v, top.y - 0.65f, new Vector3(0, -0.65f, 0));
            return go;
        }

        static GameObject BuildAuto(Transform parent, Vector3 top, bool moving)
        {
            var go = moving
                ? PlatformRoot<MovingPlatform>(parent, top, "Auto", new Vector3(1.5f, 1.7f, 2.6f), "Auto-rickshaw")
                : PlatformRoot<Platform>(parent, top, "Auto", new Vector3(1.5f, 1.7f, 2.6f), "Auto-rickshaw");
            var v = V(go);
            var yellow = Mat("AutoYellow", Hex("F2C230"), 0.7f, null, null, null, 0.25f);
            var green = Mat("AutoGreen", Hex("2F8F3A"), 0.7f, null, null, null, 0.25f);
            var black = Mat("AutoCanvas", Hex("1C1C1C"), 0.15f, null, WoodTex(), new Vector2(3f, 3f));
            var tyre = Mat("Tyre", Hex("111111"), 0.1f);
            var glass = Mat("Glass", Hex("6E95A8"), 0.95f, null, null, null, 0.3f);

            Prim(PrimitiveType.Cube, "Canopy", v, new Vector3(0, -0.08f, -0.2f), new Vector3(1.5f, 0.16f, 2.1f), black);
            Prim(PrimitiveType.Cube, "CanopyBack", v, new Vector3(0, -0.55f, -1.2f), new Vector3(1.45f, 0.95f, 0.12f), black);
            Prim(PrimitiveType.Cube, "Body", v, new Vector3(0, -1.25f, -0.2f), new Vector3(1.45f, 0.5f, 2.2f), green);
            Prim(PrimitiveType.Cube, "Nose", v, new Vector3(0, -1.0f, 1.0f), new Vector3(0.9f, 1.0f, 0.5f), yellow);
            Prim(PrimitiveType.Cube, "Windshield", v, new Vector3(0, -0.45f, 0.85f), new Vector3(1.1f, 0.55f, 0.06f), glass, euler: new Vector3(-12, 0, 0));
            Prim(PrimitiveType.Cube, "Stripe", v, new Vector3(0, -0.95f, -0.2f), new Vector3(1.47f, 0.1f, 2.2f), yellow);
            Prim(PrimitiveType.Cylinder, "WheelF", v, new Vector3(0, -1.5f, 1.05f), new Vector3(0.4f, 0.08f, 0.4f), tyre, euler: new Vector3(0, 0, 90));
            Prim(PrimitiveType.Cylinder, "WheelL", v, new Vector3(-0.65f, -1.5f, -0.8f), new Vector3(0.4f, 0.08f, 0.4f), tyre, euler: new Vector3(0, 0, 90));
            Prim(PrimitiveType.Cylinder, "WheelR", v, new Vector3(0.65f, -1.5f, -0.8f), new Vector3(0.4f, 0.08f, 0.4f), tyre, euler: new Vector3(0, 0, 90));
            Prim(PrimitiveType.Sphere, "Headlight", v, new Vector3(0, -0.75f, 1.26f), new Vector3(0.18f, 0.18f, 0.08f), Mat("Headlight", Hex("FFF3B0"), 0.8f, Hex("FFE680") * 1.5f));

            if (moving)
            {
                var mp = go.GetComponent<MovingPlatform>();
                float sideRoom = LaneHalfWidth - 1.6f - Mathf.Abs(top.x);
                float amp = Mathf.Clamp(sideRoom, 1.2f, 2.4f);
                mp.offsetA = new Vector3(-amp, 0, 0);
                mp.offsetB = new Vector3(amp, 0, 0);
                mp.speed = Lerp(1.2f, 2.0f, (float)rng.NextDouble());
                mp.startPhase = (float)rng.NextDouble();
                mp.rockAngle = 1.5f;
                // horn-honking autos drive sideways across the lane
                go.transform.eulerAngles = new Vector3(0, rng.NextDouble() < 0.5 ? 90 : -90, 0);
            }
            else
            {
                go.transform.eulerAngles = new Vector3(0, rng != null && rng.NextDouble() < 0.5 ? 0 : 180, 0);
                Bamboo(v, top.y - 1.7f, new Vector3(0, -1.7f, 0));
            }
            return go;
        }

        static GameObject BuildCart(Transform parent, Vector3 top, bool moving)
        {
            var go = moving
                ? PlatformRoot<MovingPlatform>(parent, top, "PushCart", new Vector3(1.4f, 0.3f, 2.2f), "Push-cart")
                : PlatformRoot<Platform>(parent, top, "PushCart", new Vector3(1.4f, 0.3f, 2.2f), "Push-cart");
            var v = V(go);
            var wood = Mat("CartWood", Hex("B0623D"), 0.25f, null, WoodTex());
            Prim(PrimitiveType.Cube, "Bed", v, new Vector3(0, -0.15f, 0), new Vector3(1.4f, 0.3f, 2.2f), wood);
            Prim(PrimitiveType.Cube, "RimL", v, new Vector3(-0.66f, 0.06f, 0), new Vector3(0.08f, 0.12f, 2.2f), wood);
            Prim(PrimitiveType.Cube, "RimR", v, new Vector3(0.66f, 0.06f, 0), new Vector3(0.08f, 0.12f, 2.2f), wood);
            Prim(PrimitiveType.Cube, "Handle", v, new Vector3(0, -0.1f, -1.4f), new Vector3(1.0f, 0.06f, 0.6f), wood);
            var tyre = Mat("Tyre", Hex("111111"), 0.1f);
            Prim(PrimitiveType.Cylinder, "WheelL", v, new Vector3(-0.72f, -0.6f, 0.2f), new Vector3(0.7f, 0.04f, 0.7f), tyre, euler: new Vector3(0, 0, 90));
            Prim(PrimitiveType.Cylinder, "WheelR", v, new Vector3(0.72f, -0.6f, 0.2f), new Vector3(0.7f, 0.04f, 0.7f), tyre, euler: new Vector3(0, 0, 90));
            // fruit piled at the edges (mangoes, guavas, bananas)
            var fruitMats = new[] { Mat("Mango", Hex("F9A825")), Mat("Guava", Hex("8BC34A")), Mat("Banana", Hex("FFE135")) };
            for (int i = 0; i < 10; i++)
            {
                float side = i % 2 == 0 ? -0.5f : 0.5f;
                Prim(PrimitiveType.Sphere, "Fruit", v, new Vector3(side, 0.08f, -0.9f + i * 0.2f), Vector3.one * 0.18f, fruitMats[i % 3]);
            }
            if (moving)
            {
                var mp = go.GetComponent<MovingPlatform>();
                mp.offsetA = new Vector3(0, 0, -0.6f); // small shove back and forth so gaps stay jumpable
                mp.offsetB = new Vector3(0, 0, 0.6f);
                mp.speed = 0.8f;
                mp.rockAngle = 0.5f;
                mp.startPhase = (float)rng.NextDouble();
            }
            else Bamboo(v, top.y - 0.3f, new Vector3(0, -0.3f, 0));
            return go;
        }

        static GameObject BuildChaiStall(Transform parent, Vector3 top, bool checkpoint)
        {
            var go = PlatformRoot<Platform>(parent, top, "ChaiStall", new Vector3(3.2f, 0.25f, 3.2f), "Irani chai stall");
            var v = V(go);
            var roof = Mat("StallRoof", Hex("8D99AE"), 0.55f, null, null, null, 0.6f);
            var shutter = Mat("StallBlue", Hex("1D5FAF"), 0.3f, null, WoodTex(), new Vector2(1f, 3f));
            var counter = Mat("StallCounter", Hex("6D4C41"), 0.3f, null, WoodTex());
            Prim(PrimitiveType.Cube, "Roof", v, new Vector3(0, -0.125f, 0), new Vector3(3.2f, 0.25f, 3.2f), roof);
            Prim(PrimitiveType.Cube, "Booth", v, new Vector3(0, -1.35f, 0), new Vector3(2.8f, 2.2f, 2.8f), shutter);
            Prim(PrimitiveType.Cube, "Counter", v, new Vector3(0, -1.7f, -1.55f), new Vector3(2.8f, 0.9f, 0.3f), counter);
            Prim(PrimitiveType.Cylinder, "Kettle", v, new Vector3(0.6f, -1.1f, -1.55f), new Vector3(0.3f, 0.2f, 0.3f), Mat("Brass", Hex("C9A227"), 0.8f));
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cylinder, "Glass", v, new Vector3(-0.8f + i * 0.2f, -1.15f, -1.55f), new Vector3(0.08f, 0.08f, 0.08f), Mat("ChaiGlass", Hex("D7A86E"), 0.9f));
            Prim(PrimitiveType.Cube, "SignBoard", v, new Vector3(0, -0.5f, -1.62f), new Vector3(2.4f, 0.5f, 0.06f), Mat("SignYellow", Hex("F4A261")));
            Prim(PrimitiveType.Cube, "SignStripe", v, new Vector3(0, -0.5f, -1.66f), new Vector3(2.2f, 0.12f, 0.02f), Mat("SignRed", Hex("E63946")));
            Prim(PrimitiveType.Cylinder, "SignCup", v, new Vector3(0.95f, -0.5f, -1.67f), new Vector3(0.22f, 0.02f, 0.22f), Mat("ChaiCup", Hex("F5F5F5"), 0.7f), euler: new Vector3(90, 0, 0));
            var bulb = Mat("Bulb", Hex("FFE8A3"), 0.5f, Hex("FFC85A") * 3f);
            for (int i = 0; i < 6; i++)
                Prim(PrimitiveType.Sphere, "Bulb", v, new Vector3(-1.4f + i * 0.56f, -0.22f, -1.64f), Vector3.one * 0.09f, bulb);
            Bamboo(v, top.y - 2.45f, new Vector3(0, -2.45f, 0));

            if (checkpoint)
            {
                var cp = go.AddComponent<Checkpoint>();
                Prim(PrimitiveType.Cylinder, "FlagPole", v, new Vector3(1.4f, 0.9f, 1.4f), new Vector3(0.06f, 0.9f, 0.06f), Mat("Iron", Hex("2E2E2E"), 0.5f));
                var flag = Prim(PrimitiveType.Cube, "Flag", v, new Vector3(1.4f, 1.5f, 1.05f), new Vector3(0.04f, 0.45f, 0.7f), Mat("Flag", Color.white));
                cp.flag = flag.GetComponent<Renderer>();
                var rp = new GameObject("Respawn").transform;
                rp.SetParent(go.transform, false);
                rp.localPosition = new Vector3(0, 0.1f, 0);
                cp.respawnPoint = rp;
            }
            return go;
        }

        static GameObject BuildCrates(Transform parent, Vector3 top)
        {
            var go = PlatformRoot<CrumblingPlatform>(parent, top, "Crates", new Vector3(1.6f, 0.8f, 1.6f), "Crumbling crates");
            var v = V(go);
            var crate = Mat("Crate", Hex("C68E4E"), 0.2f, null, WoodTex(), new Vector2(2f, 2f));
            var dark = Mat("CrateDark", Hex("7A4E24"));
            Prim(PrimitiveType.Cube, "Crate", v, new Vector3(0, -0.4f, 0), new Vector3(1.6f, 0.8f, 1.6f), crate);
            Prim(PrimitiveType.Cube, "Band", v, new Vector3(0, -0.4f, 0), new Vector3(1.62f, 0.12f, 1.62f), dark);
            Prim(PrimitiveType.Cube, "Crack", v, new Vector3(0.3f, -0.01f, 0.1f), new Vector3(0.05f, 0.02f, 1.2f), dark, euler: new Vector3(0, 25, 0));
            return go;
        }

        static GameObject BuildTarp(Transform parent, Vector3 top)
        {
            var go = PlatformRoot<BouncePlatform>(parent, top, "Tarp", new Vector3(2.0f, 0.2f, 2.2f), "Bouncy tarp");
            var v = V(go);
            var red = Mat("TarpRed", Hex("D62828"), 0.3f);
            var white = Mat("TarpWhite", Hex("F1FAEE"), 0.3f);
            for (int i = 0; i < 5; i++)
                Prim(PrimitiveType.Cube, "Stripe", v, new Vector3(-0.8f + i * 0.4f, -0.1f, 0), new Vector3(0.4f, 0.2f, 2.2f), i % 2 == 0 ? red : white);
            foreach (var x in new[] { -0.95f, 0.95f })
            foreach (var z in new[] { -1.05f, 1.05f })
                Bamboo(v, top.y - 0.2f, new Vector3(x, -0.2f, z));
            return go;
        }

        static GameObject BuildWaterTank(Transform parent, Vector3 top)
        {
            var go = PlatformRoot<SinkingPlatform>(parent, top, "WaterTank", new Vector3(1.8f, 1.2f, 1.8f), "Sinking water tank");
            var v = V(go);
            Prim(PrimitiveType.Cylinder, "Tank", v, new Vector3(0, -0.6f, 0), new Vector3(1.9f, 0.6f, 1.9f), Mat("TankBlack", Hex("1E1E1E"), 0.4f));
            Prim(PrimitiveType.Cylinder, "Lid", v, new Vector3(0, 0.0f, 0), new Vector3(0.6f, 0.04f, 0.6f), Mat("TankLid", Hex("3A3A3A"), 0.4f));
            Prim(PrimitiveType.Cylinder, "Ring", v, new Vector3(0, -0.4f, 0), new Vector3(1.95f, 0.03f, 1.95f), Mat("TankRing", Hex("444444"), 0.4f));
            return go;
        }

        // ================================================================ builders: pickups

        static void MakePickup(Transform parent, PickupType type, Vector3 pos, float respawn)
        {
            var go = new GameObject(type.ToString());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var p = go.AddComponent<Pickup>();
            p.type = type;
            p.respawnSeconds = respawn;
            switch (type)
            {
                case PickupType.OsmaniaBiscuit:
                    Prim(PrimitiveType.Cylinder, "Biscuit", go.transform, Vector3.zero, new Vector3(0.45f, 0.05f, 0.45f), Mat("Biscuit", Hex("E0A458"), 0.2f, Hex("E0A458") * 0.4f), euler: new Vector3(90, 0, 0));
                    break;
                case PickupType.IraniChai:
                    Prim(PrimitiveType.Cylinder, "Cup", go.transform, Vector3.zero, new Vector3(0.3f, 0.2f, 0.3f), Mat("ChaiCup", Hex("F5F5F5"), 0.7f));
                    Prim(PrimitiveType.Cylinder, "Tea", go.transform, new Vector3(0, 0.18f, 0), new Vector3(0.26f, 0.02f, 0.26f), Mat("Tea", Hex("B5651D"), 0.8f, Hex("B5651D") * 0.6f));
                    break;
                case PickupType.Pearl:
                    Prim(PrimitiveType.Sphere, "Pearl", go.transform, Vector3.zero, Vector3.one * 0.4f, Mat("Pearl", Hex("FFF8F0"), 0.95f, Hex("FFEFE0") * 1.2f));
                    p.radius = 1.0f;
                    break;
                case PickupType.Bangle:
                    // ring made of small spheres
                    var glassBangle = Mat("Bangle", Hex("E040FB"), 0.9f, Hex("E040FB") * 1.2f);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i / 12f * Mathf.PI * 2f;
                        Prim(PrimitiveType.Sphere, "Bead", go.transform, new Vector3(Mathf.Cos(a) * 0.3f, Mathf.Sin(a) * 0.3f, 0), Vector3.one * 0.12f, glassBangle);
                    }
                    break;
            }
        }

        // ================================================================ builders: world

        static PlayerController BuildPlayer(Vector3 feet)
        {
            var go = new GameObject("Player");
            go.layer = 2; // Ignore Raycast: camera + ground probes skip the player
            go.transform.position = feet;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.35f; cc.slopeLimit = 50f; cc.skinWidth = 0.05f;
            var pc = go.AddComponent<PlayerController>();
            var kurta = Mat("Kurta", Hex("FF8C1A"), 0.3f);
            var kurtaTrim = Mat("KurtaTrim", Hex("C8102E"), 0.3f);
            var skin = Mat("Skin", Hex("B5835A"), 0.35f);
            var pants = Mat("Pants", Hex("F5F1E6"), 0.2f);
            var hair = Mat("Hair", Hex("1B1411"), 0.45f);
            var dark = Mat("Eye", Hex("120D0B"), 0.8f);
            var shoe = Mat("Chappal", Hex("5A3A22"), 0.3f);
            var dupatta = Mat("Dupatta", Hex("2A9D8F"), 0.3f);

            // everything visible lives under "Model" so the animator can bob it without moving the controller
            var model = new GameObject("Model").transform;
            model.SetParent(go.transform, false);
            Transform Pivot(string n, Vector3 pos) { var t = new GameObject(n).transform; t.SetParent(model, false); t.localPosition = pos; return t; }

            Prim(PrimitiveType.Cube, "Torso", model, new Vector3(0, 1.13f, 0), new Vector3(0.5f, 0.56f, 0.3f), kurta, round: 0.1f);
            Prim(PrimitiveType.Cube, "Kurta Hem", model, new Vector3(0, 0.78f, 0), new Vector3(0.54f, 0.24f, 0.33f), kurta, round: 0.08f);
            Prim(PrimitiveType.Cube, "Hem Trim", model, new Vector3(0, 0.67f, 0), new Vector3(0.55f, 0.04f, 0.34f), kurtaTrim, round: 0.015f);
            Prim(PrimitiveType.Cube, "Placket", model, new Vector3(0, 1.22f, 0.152f), new Vector3(0.07f, 0.34f, 0.02f), kurtaTrim, round: 0.008f);
            Prim(PrimitiveType.Cube, "Dupatta", model, new Vector3(0, 1.38f, 0), new Vector3(0.56f, 0.1f, 0.36f), dupatta, euler: new Vector3(0, 0, 12), round: 0.045f);
            Prim(PrimitiveType.Cube, "Dupatta End", model, new Vector3(0.14f, 1.12f, -0.17f), new Vector3(0.14f, 0.46f, 0.04f), dupatta, round: 0.015f);

            foreach (var side in new[] { -1f, 1f })
            {
                string s = side < 0 ? "L" : "R";
                var hip = Pivot("Hip" + s, new Vector3(side * 0.12f, 0.7f, 0));
                Prim(PrimitiveType.Cube, "Leg", hip, new Vector3(0, -0.3f, 0), new Vector3(0.17f, 0.6f, 0.19f), pants, round: 0.07f);
                Prim(PrimitiveType.Cube, "Chappal", hip, new Vector3(0, -0.64f, 0.05f), new Vector3(0.17f, 0.08f, 0.3f), shoe, round: 0.035f);

                var shoulder = Pivot("Shoulder" + s, new Vector3(side * 0.31f, 1.35f, 0));
                Prim(PrimitiveType.Cube, "Sleeve", shoulder, new Vector3(side * 0.01f, -0.22f, 0), new Vector3(0.15f, 0.46f, 0.16f), kurta, round: 0.065f);
                Prim(PrimitiveType.Sphere, "Hand", shoulder, new Vector3(side * 0.01f, -0.5f, 0), Vector3.one * 0.13f, skin);

                Prim(PrimitiveType.Sphere, "Eye", model, new Vector3(side * 0.075f, 1.69f, 0.165f), new Vector3(0.055f, 0.065f, 0.03f), dark);
                Prim(PrimitiveType.Sphere, "Ear", model, new Vector3(side * 0.185f, 1.66f, 0), new Vector3(0.05f, 0.09f, 0.07f), skin);
            }
            Prim(PrimitiveType.Cylinder, "Neck", model, new Vector3(0, 1.46f, 0), new Vector3(0.13f, 0.05f, 0.13f), skin);
            Prim(PrimitiveType.Sphere, "Head", model, new Vector3(0, 1.66f, 0), new Vector3(0.36f, 0.38f, 0.35f), skin);
            Prim(PrimitiveType.Sphere, "Hair", model, new Vector3(0, 1.72f, -0.025f), new Vector3(0.375f, 0.32f, 0.36f), hair);
            Prim(PrimitiveType.Cylinder, "Topi", model, new Vector3(0, 1.83f, -0.01f), new Vector3(0.3f, 0.055f, 0.3f), Mat("Topi", Hex("FFFFFF"), 0.3f));
            Prim(PrimitiveType.Sphere, "Nose", model, new Vector3(0, 1.63f, 0.175f), new Vector3(0.05f, 0.06f, 0.05f), skin);
            Prim(PrimitiveType.Cube, "Moustache", model, new Vector3(0, 1.585f, 0.165f), new Vector3(0.13f, 0.025f, 0.03f), hair, round: 0.012f);

            var anim = go.AddComponent<PlayerAnimator>();
            anim.model = model;
            anim.hipL = model.Find("HipL"); anim.hipR = model.Find("HipR");
            anim.shoulderL = model.Find("ShoulderL"); anim.shoulderR = model.Find("ShoulderR");

            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
            return pc;
        }

        static void BuildStreet(Transform parent, float z0, float z1)
        {
            float len = z1 - z0, mid = (z0 + z1) * 0.5f;
            Prim(PrimitiveType.Cube, "Road", parent, new Vector3(0, -0.05f, mid), new Vector3(LaneHalfWidth * 2f, 0.1f, len),
                Mat("Road", Hex("4A4642"), 0.25f, null, AsphaltTex(), new Vector2(2f, len / 6f)), keepCollider: true);
            var footpath = Mat("Footpath", Hex("A39E93"), 0.15f, null, PlasterTex(), new Vector2(1f, len / 3f));
            var kerb = Mat("Kerb", Hex("E8E2D0"), 0.2f);
            var kerbDark = Mat("KerbDark", Hex("2B2B2B"), 0.2f);
            foreach (var sx in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, "Footpath", parent, new Vector3(sx * (LaneHalfWidth - 0.6f), 0.08f, mid), new Vector3(1.2f, 0.16f, len), footpath, keepCollider: true);
                // classic black-and-white painted kerb
                for (float z = z0; z < z1; z += 1.2f)
                    Prim(PrimitiveType.Cube, "Kerb", parent, new Vector3(sx * (LaneHalfWidth - 1.22f), 0.09f, z + 0.3f), new Vector3(0.06f, 0.18f, 0.6f),
                        Mathf.RoundToInt((z - z0) / 1.2f) % 2 == 0 ? kerb : kerbDark);
            }
            var paint = Mat("Paint", Hex("EEEEEE"), 0.3f);
            var iron = Mat("Iron", Hex("2E2E2E"), 0.5f, null, null, null, 0.6f);
            var lamp = Mat("LampGlow", Hex("FFE8A3"), 0.5f, Hex("FFC060") * 4f);
            for (float z = z0 + 4f; z < z1; z += 12f)
            {
                Prim(PrimitiveType.Cube, "Lane Mark", parent, new Vector3(0, 0.005f, z), new Vector3(0.15f, 0.02f, 3f), paint);
                float sx = Mathf.RoundToInt(z / 12f) % 2 == 0 ? -1f : 1f; // staggered street lights
                Prim(PrimitiveType.Cylinder, "Lamp Post", parent, new Vector3(sx * (LaneHalfWidth - 0.7f), 3f, z + 6f), new Vector3(0.12f, 3f, 0.12f), iron);
                Prim(PrimitiveType.Cube, "Lamp Arm", parent, new Vector3(sx * (LaneHalfWidth - 1.3f), 5.95f, z + 6f), new Vector3(1.2f, 0.08f, 0.08f), iron);
                Prim(PrimitiveType.Cube, "Lamp", parent, new Vector3(sx * (LaneHalfWidth - 1.85f), 5.85f, z + 6f), new Vector3(0.5f, 0.12f, 0.25f), lamp);
                if (fxRoot != null)
                    Halo(fxRoot, new Vector3(sx * (LaneHalfWidth - 1.85f), 5.72f, z + 6f), 2.2f, GlowMat("LampHalo", new Color(1f, 0.7f, 0.35f) * 0.55f, 0f, 2.2f));
                BuildTree(parent, new Vector3(sx * (LaneHalfWidth - 0.55f), 0.16f, z));
            }
        }

        /// <summary>A neem tree (or a flowering gulmohar) on the footpath: trunk, a fork and a cluster of leafy blobs.</summary>
        static void BuildTree(Transform parent, Vector3 foot)
        {
            var bark = Mat("Bark", Hex("5B4636"), 0.15f, null, WoodTex(), new Vector2(1f, 3f));
            bool gulmohar = rng != null && rng.NextDouble() < 0.3;
            var leaves = gulmohar
                ? new[] { WindMat("Gulmohar", Hex("E2462B"), 0.07f, 0f), WindMat("GulmoharDeep", Hex("C1301C"), 0.07f, 0f), WindMat("LeafLight", Hex("5E9E3A"), 0.07f, 0f) }
                : new[] { WindMat("LeafDark", Hex("2F6B2F"), 0.07f, 0f), WindMat("LeafLight", Hex("5E9E3A"), 0.07f, 0f), WindMat("LeafMid", Hex("467F31"), 0.07f, 0f) };
            float h = 3.4f + (rng != null ? (float)rng.NextDouble() : 0.5f) * 1.2f;
            float lean = -Mathf.Sign(foot.x) * 6f;   // lean out over the lane a little
            Prim(PrimitiveType.Cylinder, "Trunk", parent, foot + new Vector3(0, h * 0.5f, 0), new Vector3(0.28f, h * 0.5f, 0.28f), bark, euler: new Vector3(0, 0, lean));
            Prim(PrimitiveType.Cylinder, "Tree Guard", parent, foot + new Vector3(0, 0.45f, 0), new Vector3(0.7f, 0.45f, 0.7f), Mat("TreeGuard", Hex("C9B79C"), 0.1f, null, PlasterTex()));
            Vector3 crown = foot + new Vector3(-Mathf.Sign(foot.x) * 0.45f, h + 0.6f, 0);
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f + (rng != null ? (float)rng.NextDouble() : 0f);
                float rr = i == 0 ? 0f : 0.9f;
                Vector3 offset = new Vector3(Mathf.Cos(a) * rr, (i == 0 ? 0.5f : Mathf.Sin(a * 1.7f) * 0.35f), Mathf.Sin(a) * rr * 1.2f);
                float size = i == 0 ? 2.1f : 1.5f + (rng != null ? (float)rng.NextDouble() : 0.5f) * 0.5f;
                Blob("Leaves", parent, crown + offset, new Vector3(size, size * 0.8f, size), leaves[i % leaves.Length]);
            }
        }

        static float PathHeightAt(List<Vector3> path, float z)
        {
            float best = 0f;
            foreach (var p in path) if (Mathf.Abs(p.z - z) < 8f) best = Mathf.Max(best, p.y);
            return best;
        }

        static void BuildBuildings(Transform parent, Spec spec, List<Vector3> path, float z0, float z1)
        {
            var plaster = PlasterTex();
            var wood = WoodTex();
            var glass = Mat("WindowGlass", Hex("4A6074"), 0.93f, null, null, null, 0.55f);  // metallic, so it mirrors the sunset sky
            var curtainMats = new[] { Mat("CurtainRose", Hex("D96C75"), 0.2f), Mat("CurtainTeal", Hex("3F8F8A"), 0.2f), Mat("CurtainSaffron", Hex("E9A23B"), 0.2f), Mat("CurtainLilac", Hex("9C89B8"), 0.2f) };
            var potMat = Mat("TerracottaPot", Hex("B5582E"), 0.2f);
            var leafMats = new[] { WindMat("LeafDark", Hex("2F6B2F"), 0.07f, 0f), WindMat("LeafLight", Hex("5E9E3A"), 0.07f, 0f) };
            var clothMats = new[] { WindMat("Cloth0", Hex("E63946"), 0.03f, 0.025f, 1.6f), WindMat("Cloth1", Hex("2A9D8F"), 0.03f, 0.025f, 1.6f), WindMat("Cloth2", Hex("F4A261"), 0.03f, 0.025f, 1.6f), WindMat("Cloth3", Hex("8338EC"), 0.03f, 0.025f, 1.6f), WindMat("Cloth4", Hex("FFFFFF"), 0.03f, 0.025f, 1.6f) };
            var lit = Mat("WindowLit", Hex("FFD9A0"), 0.4f, Hex("FFB347") * 0.9f);
            var frame = Mat("WindowFrame", Hex("EFE8DA"), 0.25f);
            var shutterMats = new[] { Mat("ShutterGreen", Hex("2E7D5B"), 0.3f, null, wood), Mat("ShutterBlue", Hex("2F6690"), 0.3f, null, wood), Mat("ShutterMaroon", Hex("7A1F2B"), 0.3f, null, wood) };
            var cornice = Mat("Cornice", Hex("E9E3D5"), 0.15f, null, plaster);
            var tankMat = Mat("TankBlack", Hex("1E1E1E"), 0.45f);
            var dish = Mat("Dish", Hex("D9D9D9"), 0.6f, null, null, null, 0.6f);
            var metal = Mat("RollingShutter", Hex("8A8F94"), 0.55f, null, wood, new Vector2(1f, 8f), 0.7f);
            var railing = Mat("Iron", Hex("2E2E2E"), 0.5f, null, null, null, 0.6f);
            var awningMats = new[] { Mat("AwningRed", Hex("C1121F"), 0.3f), Mat("AwningBlue", Hex("1D4E89"), 0.3f), Mat("AwningYellow", Hex("F4B400"), 0.3f), Mat("AwningGreen", Hex("2A9D8F"), 0.3f) };
            var signMats = new[] { Mat("SignRed", Hex("E63946")), Mat("SignGreen", Hex("2A9D8F")), Mat("SignBlue", Hex("457B9D")), Mat("SignYellow", Hex("F4A261")), Mat("SignPink", Hex("E5689A")) };
            var signGlow = Mat("SignGlow", Hex("FFF1C1"), 0.4f, Hex("FFE08A") * 1.5f);
            float lakeStart = spec.landmark == Landmark.Flyover ? path[path.Count - 1].z - 45f : float.PositiveInfinity;

            foreach (var side in new[] { -1f, 1f })
            {
                float z = z0;
                while (z < z1)
                {
                    float w = Lerp(4.5f, 7.5f, (float)rng.NextDouble());
                    if (side > 0 && z > lakeStart) break; // open view over Hussain Sagar
                    float depth = Lerp(6f, 9f, (float)rng.NextDouble());
                    float minH = PathHeightAt(path, z + w * 0.5f) + 5f;
                    float h = Mathf.Max(minH, Lerp(8f, 16f, (float)rng.NextDouble())) + Lerp(0f, 8f, (float)rng.NextDouble());
                    float cz = z + w * 0.5f;
                    float x = side * (LaneHalfWidth + depth * 0.5f);
                    var colour = spec.palette[rng.Next(spec.palette.Length)];
                    var wall = Mat("Wall_" + ColorUtility.ToHtmlStringRGB(colour), colour, 0.1f, null, plaster, new Vector2(1f, Mathf.Max(1f, h / 8f)));
                    if (spec.landmark != Landmark.Flyover && rng.NextDouble() < 0.22) // old exposed-brick house
                        wall = Mat("Wall_Brick", new Color(0.95f, 0.93f, 0.9f), 0.08f, null, BrickTex(), new Vector2(1f, 2f));

                    Prim(PrimitiveType.Cube, "Building", parent, new Vector3(x, h * 0.5f, cz), new Vector3(depth, h, w - 0.3f), wall, keepCollider: true);
                    Prim(PrimitiveType.Cube, "Cornice", parent, new Vector3(x, h + 0.15f, cz), new Vector3(depth + 0.3f, 0.3f, w - 0.1f), cornice);
                    Prim(PrimitiveType.Cube, "Parapet", parent, new Vector3(side * (LaneHalfWidth + 0.1f), h + 0.65f, cz), new Vector3(0.2f, 0.7f, w - 0.3f), wall);

                    // rooftop clutter: Sintex-style tanks, dishes, stair rooms
                    float roofX = side * (LaneHalfWidth + depth * 0.6f);
                    if (rng.NextDouble() < 0.6)
                        Prim(PrimitiveType.Cylinder, "Roof Tank", parent, new Vector3(roofX, h + 0.75f, cz + Lerp(-1f, 1f, (float)rng.NextDouble())), new Vector3(1.4f, 0.75f, 1.4f), tankMat);
                    if (rng.NextDouble() < 0.35)
                        Prim(PrimitiveType.Sphere, "Dish", parent, new Vector3(side * (LaneHalfWidth + 1.2f), h + 1.0f, cz), new Vector3(0.9f, 0.9f, 0.2f), dish, euler: new Vector3(-30f, side * 90f, 0f));
                    if (rng.NextDouble() < 0.35)
                        Prim(PrimitiveType.Cube, "Stair Room", parent, new Vector3(side * (LaneHalfWidth + depth - 1.5f), h + 1.1f, cz), new Vector3(2.4f, 2.2f, 2.2f), wall);

                    float face = side * LaneHalfWidth;
                    // ground floor shop: rolling shutter or open shop with awning + sign board
                    if (rng.NextDouble() < 0.4)
                        Prim(PrimitiveType.Cube, "Rolling Shutter", parent, new Vector3(face - side * 0.03f, 1.2f, cz), new Vector3(0.06f, 2.4f, w - 1.2f), metal);
                    else
                    {
                        Prim(PrimitiveType.Cube, "Shop Inside", parent, new Vector3(face - side * 0.02f, 1.2f, cz), new Vector3(0.04f, 2.4f, w - 1.2f), glass);
                        Prim(PrimitiveType.Cube, "Awning", parent, new Vector3(face - side * 0.6f, 2.55f, cz), new Vector3(1.3f, 0.08f, w - 0.8f),
                            awningMats[rng.Next(awningMats.Length)], euler: new Vector3(0f, 0f, side * 18f));
                    }
                    var signMat = signMats[rng.Next(signMats.Length)];
                    Prim(PrimitiveType.Cube, "Shop Sign", parent, new Vector3(face - side * 0.06f, 3.15f, cz), new Vector3(0.1f, 0.75f, w - 1f), signMat);
                    Prim(PrimitiveType.Cube, "Sign Lettering", parent, new Vector3(face - side * 0.12f, 3.15f, cz), new Vector3(0.02f, 0.18f, (w - 1f) * 0.6f), signGlow);

                    // upper floors: framed windows, shutters, balconies
                    for (float fy = 4.6f; fy < h - 1.3f; fy += 3.2f)
                    {
                        int n = Mathf.Max(1, Mathf.FloorToInt((w - 0.8f) / 1.9f));
                        float spacing = (w - 0.6f) / n;
                        for (int k = 0; k < n; k++)
                        {
                            float wz = z + 0.3f + spacing * (k + 0.5f);
                            double r = rng.NextDouble();
                            Prim(PrimitiveType.Cube, "Window Frame", parent, new Vector3(face - side * 0.03f, fy, wz), new Vector3(0.06f, 1.55f, 1.15f), frame);
                            Material pane = r < 0.16 ? lit : r < 0.4 ? shutterMats[rng.Next(shutterMats.Length)] : glass;
                            Prim(PrimitiveType.Cube, "Window", parent, new Vector3(face - side * 0.07f, fy, wz), new Vector3(0.04f, 1.3f, 0.9f), pane);
                            if (pane == glass && rng.NextDouble() < 0.5) // half-drawn curtain panel just in front of the pane
                                Prim(PrimitiveType.Cube, "Curtain", parent, new Vector3(face - side * 0.096f, fy + 0.1f, wz + Lerp(-0.2f, 0.2f, (float)rng.NextDouble())),
                                    new Vector3(0.01f, 1.05f, 0.42f), curtainMats[rng.Next(curtainMats.Length)]);
                            Prim(PrimitiveType.Cube, "Sill", parent, new Vector3(face - side * 0.12f, fy - 0.72f, wz), new Vector3(0.22f, 0.07f, 1.2f), frame);
                            if (rng.NextDouble() < 0.22) // tulsi / money-plant pot on the sill
                            {
                                Prim(PrimitiveType.Cylinder, "Pot", parent, new Vector3(face - side * 0.14f, fy - 0.58f, wz + 0.3f), new Vector3(0.18f, 0.1f, 0.18f), potMat);
                                Blob("Plant", parent, new Vector3(face - side * 0.14f, fy - 0.38f, wz + 0.3f), new Vector3(0.3f, 0.26f, 0.3f), leafMats[rng.Next(2)]);
                            }
                        }
                        if (rng.NextDouble() < 0.22)
                        {
                            Prim(PrimitiveType.Cube, "Balcony", parent, new Vector3(face - side * 0.45f, fy - 0.8f, cz), new Vector3(0.9f, 0.12f, w * 0.65f), cornice);
                            Prim(PrimitiveType.Cube, "Railing", parent, new Vector3(face - side * 0.88f, fy - 0.35f, cz), new Vector3(0.04f, 0.8f, w * 0.65f), railing);
                            if (rng.NextDouble() < 0.6) // washing drying on the railing
                            {
                                int clothes = rng.Next(2, 5);
                                for (int c = 0; c < clothes; c++)
                                    Prim(PrimitiveType.Cube, "Laundry", parent,
                                        new Vector3(face - side * 0.92f, fy - 0.45f, cz - w * 0.28f + c * (w * 0.56f / Mathf.Max(1, clothes - 1))),
                                        new Vector3(0.03f, Lerp(0.5f, 0.9f, (float)rng.NextDouble()), Lerp(0.5f, 0.8f, (float)rng.NextDouble())), clothMats[rng.Next(clothMats.Length)]);
                            }
                        }
                    }
                    z += w;
                }
            }

            BuildOverheads(parent, path, z0, z1);

            if (spec.landmark == Landmark.Flyover)
            {
                // Hussain Sagar lake with the Buddha statue on its rock
                var goal = path[path.Count - 1];
                Prim(PrimitiveType.Cube, "Hussain Sagar", parent, new Vector3(60f, -0.2f, goal.z), new Vector3(100f, 0.1f, 160f), Mat("Lake", Hex("2A6F97"), 0.97f, null, null, null, 0.1f));
                var stone = Mat("Granite", Hex("E8E4DA"), 0.35f, null, plaster);
                Vector3 b = new Vector3(55f, 0f, goal.z + 10f);
                Prim(PrimitiveType.Cylinder, "Rock", parent, b + new Vector3(0, 2f, 0), new Vector3(10f, 2f, 10f), Mat("Rock", Hex("7D7461"), 0.1f, null, plaster));
                Prim(PrimitiveType.Cube, "Pedestal", parent, b + new Vector3(0, 6f, 0), new Vector3(5f, 4f, 5f), stone);
                Prim(PrimitiveType.Capsule, "Statue Body", parent, b + new Vector3(0, 13f, 0), new Vector3(4f, 6f, 3f), stone);
                Prim(PrimitiveType.Sphere, "Statue Head", parent, b + new Vector3(0, 20f, 0), Vector3.one * 2.6f, stone);
            }
        }

        /// <summary>Festival buntings and tangled electric wires strung across the lane.</summary>
        static void BuildOverheads(Transform parent, List<Vector3> path, float z0, float z1)
        {
            var rope = Mat("Rope", Hex("3B3026"), 0.1f);
            var wire = Mat("Wire", Hex("111111"), 0.2f);
            var flagMats = new[]
            {
                WindMat("FlagSaffron", Hex("FF9933"), 0.05f, 0.03f, 2f), WindMat("FlagWhite", Hex("F8F8F8"), 0.05f, 0.03f, 2f), WindMat("FlagGreen", Hex("138808"), 0.05f, 0.03f, 2f),
                WindMat("FlagPink", Hex("FF4F9A"), 0.05f, 0.03f, 2f), WindMat("FlagYellow", Hex("FFD60A"), 0.05f, 0.03f, 2f), WindMat("FlagBlue", Hex("3A86FF"), 0.05f, 0.03f, 2f)
            };
            float span = LaneHalfWidth * 2f;
            for (float z = z0 + 10f; z < z1 - 10f; z += 13f)
            {
                float y = PathHeightAt(path, z) + 4.6f;
                Prim(PrimitiveType.Cylinder, "Bunting Rope", parent, new Vector3(0, y, z), new Vector3(0.03f, span * 0.5f, 0.03f), rope, euler: new Vector3(0, 0, 90));
                int flags = 16;
                for (int i = 0; i < flags; i++)
                {
                    float fx = -LaneHalfWidth + (i + 0.5f) * span / flags;
                    float sag = 0.35f * (1f - Mathf.Pow(fx / LaneHalfWidth, 2f)); // hang lower in the middle
                    Prim(PrimitiveType.Cube, "Flag", parent, new Vector3(fx, y - 0.16f - sag, z), new Vector3(0.19f, 0.19f, 0.015f), flagMats[i % flagMats.Length], euler: new Vector3(0, 0, 45));
                }
                if (rng.NextDouble() < 0.7)
                {
                    float wy = y + Lerp(1f, 2.2f, (float)rng.NextDouble());
                    float yaw = Lerp(-15f, 15f, (float)rng.NextDouble());
                    Prim(PrimitiveType.Cylinder, "Wire", parent, new Vector3(0, wy, z + 4f), new Vector3(0.025f, span * 0.52f, 0.025f), wire, euler: new Vector3(0, yaw, 90));
                    Prim(PrimitiveType.Cylinder, "Wire", parent, new Vector3(0, wy + 0.25f, z + 4.4f), new Vector3(0.025f, span * 0.52f, 0.025f), wire, euler: new Vector3(0, -yaw * 0.5f, 88));
                }
            }
        }

        static void BuildLandmark(Landmark lm, Transform parent, Vector3 top)
        {
            var goalRoot = new GameObject("Goal");
            goalRoot.transform.SetParent(parent, false);
            goalRoot.transform.position = top;
            var zone = goalRoot.AddComponent<GoalZone>();
            var stone = Mat("Charminar", Hex("D8C3A5"), 0.2f, null, PlasterTex(), new Vector2(2f, 2f));
            var concrete = Mat("Concrete", Hex("CFCFCF"), 0.1f, null, PlasterTex());

            switch (lm)
            {
                case Landmark.Rooftop:
                {
                    zone.zoneSize = new Vector3(7f, 3f, 7f);
                    Prim(PrimitiveType.Cube, "Terrace", goalRoot.transform, new Vector3(0, -0.25f, 0), new Vector3(8f, 0.5f, 8f), concrete, keepCollider: true);
                    Prim(PrimitiveType.Cube, "House", goalRoot.transform, new Vector3(0, -top.y * 0.5f - 0.25f, 0), new Vector3(7.8f, top.y, 7.8f), Mat("Wall_Goal", Hex("F7B2AD")), keepCollider: true);
                    Prim(PrimitiveType.Cylinder, "Water Tank", goalRoot.transform, new Vector3(2.5f, 0.8f, 2.5f), new Vector3(1.5f, 0.8f, 1.5f), Mat("TankBlack", Hex("1E1E1E"), 0.4f));
                    Prim(PrimitiveType.Cube, "Clothesline", goalRoot.transform, new Vector3(-1.5f, 1.6f, 0), new Vector3(0.03f, 0.03f, 5f), Mat("Iron", Hex("2E2E2E"), 0.5f));
                    var cloth = new[] { Hex("E63946"), Hex("2A9D8F"), Hex("F4A261"), Hex("8338EC") };
                    for (int i = 0; i < 4; i++)
                        Prim(PrimitiveType.Cube, "Saree", goalRoot.transform, new Vector3(-1.5f, 1.1f, -1.8f + i * 1.2f), new Vector3(0.02f, 1f, 0.9f), Mat("Cloth" + i, cloth[i]));
                    break;
                }
                case Landmark.Charminar:
                {
                    zone.zoneSize = new Vector3(9f, 3f, 9f);
                    // the balcony platform you land on
                    Prim(PrimitiveType.Cube, "Balcony", goalRoot.transform, new Vector3(0, -0.25f, 0), new Vector3(10f, 0.5f, 10f), stone, keepCollider: true);
                    // body below with four arches suggested by darker panels
                    Prim(PrimitiveType.Cube, "Body", goalRoot.transform, new Vector3(0, -top.y * 0.5f - 0.25f, 0), new Vector3(9.5f, top.y, 9.5f), stone, keepCollider: true);
                    var arch = Mat("ArchShadow", Hex("6B5B4B"));
                    foreach (var r in new[] { 0f, 90f, 180f, 270f })
                    {
                        var q = Quaternion.Euler(0, r, 0);
                        Prim(PrimitiveType.Cube, "Arch", goalRoot.transform, q * new Vector3(0, -top.y * 0.45f, 4.77f), new Vector3(4f, top.y * 0.6f, 0.05f), arch, euler: new Vector3(0, r, 0));
                    }
                    // four minarets
                    foreach (var x in new[] { -4.5f, 4.5f })
                    foreach (var z in new[] { -4.5f, 4.5f })
                    {
                        Prim(PrimitiveType.Cylinder, "Minaret", goalRoot.transform, new Vector3(x, 3.5f - top.y * 0.5f, z), new Vector3(1.2f, (top.y + 7f) * 0.5f, 1.2f), stone, keepCollider: true);
                        Prim(PrimitiveType.Cylinder, "Minaret Ring", goalRoot.transform, new Vector3(x, 4f, z), new Vector3(1.6f, 0.1f, 1.6f), stone);
                        Prim(PrimitiveType.Sphere, "Dome", goalRoot.transform, new Vector3(x, 7.3f, z), new Vector3(1.4f, 1.6f, 1.4f), stone);
                    }
                    Prim(PrimitiveType.Sphere, "Central Dome", goalRoot.transform, new Vector3(0, 0.6f, -3f), new Vector3(2.4f, 1.6f, 2.4f), stone);
                    break;
                }
                case Landmark.Flyover:
                {
                    zone.zoneSize = new Vector3(9f, 3f, 12f);
                    zone.zoneCenter = new Vector3(0, 1.5f, 0);
                    Prim(PrimitiveType.Cube, "Flyover Deck", goalRoot.transform, new Vector3(0, -0.4f, 14f), new Vector3(10f, 0.8f, 40f), Mat("Asphalt", Hex("4A4642"), 0.25f, null, AsphaltTex(), new Vector2(2f, 6f)), keepCollider: true);
                    foreach (var x in new[] { -5f, 5f })
                        Prim(PrimitiveType.Cube, "Railing", goalRoot.transform, new Vector3(x, 0.5f, 14f), new Vector3(0.3f, 1f, 40f), concrete, keepCollider: true);
                    for (int i = 0; i < 3; i++)
                        Prim(PrimitiveType.Cylinder, "Pillar", goalRoot.transform, new Vector3(0, -top.y * 0.5f - 0.4f, i * 14f), new Vector3(2.5f, top.y * 0.5f, 2.5f), concrete, keepCollider: true);
                    Prim(PrimitiveType.Cube, "Lane Paint", goalRoot.transform, new Vector3(0, 0.01f, 14f), new Vector3(0.2f, 0.02f, 40f), Mat("Paint", Hex("EEEEEE")));
                    break;
                }
            }
        }

        // ================================================================ helpers

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat,
            bool keepCollider = false, Vector3? euler = null, float round = -1f)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            if (type == PrimitiveType.Cube && TryRoundedBox(scale, round, out var rounded))
            {
                // bake the size into a bevelled mesh instead of scaling a sharp cube
                go.GetComponent<MeshFilter>().sharedMesh = rounded;
                go.transform.localScale = Vector3.one;
                if (keepCollider) go.GetComponent<BoxCollider>().size = Abs(scale);
            }
            else go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static Shader LitShader()
        {
            Shader s = null;
            if (GraphicsSettings.currentRenderPipeline != null) s = Shader.Find("Universal Render Pipeline/Lit");
            return s != null ? s : Shader.Find("Standard");
        }

        static Material Mat(string name, Color color, float smoothness = 0.15f, Color? emission = null,
            Texture tex = null, Vector2? tiling = null, float metallic = 0f)
        {
            if (Mats.TryGetValue(name, out var cached)) return cached;
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(LitShader()); AssetDatabase.CreateAsset(m, path); }
            else m.shader = LitShader();
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            m.mainTexture = tex;
            m.mainTextureScale = tiling ?? Vector2.one;
            var (bump, bumpScale) = NormalFor(tex);
            if (bump != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", bump);
                m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
            else if (m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", null);
                m.DisableKeyword("_NORMALMAP");
            }
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(m);
            Mats[name] = m;
            return m;
        }


        static Kind Pick((Kind kind, float weight)[] weights)
        {
            float total = weights.Sum(w => w.weight);
            float r = (float)rng.NextDouble() * total;
            foreach (var w in weights) { r -= w.weight; if (r <= 0f) return w.kind; }
            return weights[weights.Length - 1].kind;
        }

        static int Range(int min, int max) => rng.Next(min, max + 1);
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;
    }
}
