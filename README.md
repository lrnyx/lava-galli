# Lava Galli 🌋🛺

A 3D third-person survival platformer set in a Hyderabad neighbourhood. Lava floods the street,
so you jump across **auto-rickshaws, push-carts, benches, chai stalls, crates, tarps and water tanks**
to climb out. Along the way you complete challenges, collect items, and work through 3 levels that get harder.

| Level | Setting | New mechanics | Lava |
|---|---|---|---|
| 1 | Old City Galli | parked autos, benches, carts, chai stall checkpoints | slow and steady |
| 2 | Charminar Bazaar | moving autos, crumbling crates, bouncy tarps | faster, with surges |
| 3 | Tank Bund Flyover | sinking water tanks, double-jump gaps, Buddha statue view | fast, frequent surges |

**Collectibles:** Osmania biscuit (points) · Irani chai (slows the lava for 5s) · Bangle (double jump for 10s) · Pearl (rare, floats high, best per level is saved).
**Challenges:** 3 per level (collect N, finish under a time limit, no deaths / max deaths). Finishing gives 1 star, and each challenge you complete counts toward the 3 stars.
**Checkpoints:** landing on a chai stall roof with a flag saves your respawn. When you die, the lava drops back below that checkpoint.

---

## Setup (about 10 minutes)

1. **Install an editor.** Open Unity Hub, go to Installs, then Install Editor, and pick **Unity 6 LTS (6000.0.x)**. Add the "Mac Build Support" module.
2. **Create the project.** In Unity Hub, go to Projects, then New project, and pick the **Universal 3D (URP)** template.
   Name it `LavaGalli` and set the location to this folder (`~/fit assignment `). Note that the folder name ends with a space.
3. **Copy the game code in** while Unity is closed or open (it hot-reloads):
   ```bash
   cp -R "$HOME/fit assignment /LavaGalli-Code/Assets/_Game" "$HOME/fit assignment /LavaGalli/Assets/"
   ```
4. In Unity, check **Edit > Project Settings > Player > Active Input Handling**. It should be
   *Input System Package (New)* or *Both*, which is the default in Unity 6.
5. Run **Tools > Lava Galli > Build All Scenes**. This generates the MainMenu plus 3 level scenes, the materials and the LevelConfig
   assets, and adds the scenes to Build Settings.
6. Open `Assets/_Game/Scenes/MainMenu` and press **Play**. Click inside the Game view to lock the mouse.

Controls: **WASD** to move · **mouse** to look · **Space** to jump (hold it for a higher jump) · **Esc** to pause · **R** to restart. A gamepad works too.

## How it's built

```
Assets/_Game/Scripts/
  Core/        GameInput (new Input System wrapper), ZoneUtil (trigger-free zone checks)
  Player/      PlayerController (CharacterController: coyote time, jump buffer, variable jump,
               double jump, bounce, rides moving platforms), ThirdPersonCamera (orbit + wall collision)
  Lava/        LavaRiser (rise speed, surges, chai slow, drop on respawn, animated procedural lava texture)
  Platforms/   Platform base (tracks per-frame delta), MovingPlatform (autos/carts), CrumblingPlatform (crates),
               BouncePlatform (tarps), SinkingPlatform (water tanks), Checkpoint (chai stall), GoalZone
  Collectibles/Pickup + PickupType
  Challenges/  ChallengeDef, RunStats, ChallengeEvaluator (pure logic, unit tested)
  Managers/    LevelManager (state machine: Playing/Paused/Dead/Won, respawn, win), LevelConfig (ScriptableObject
               holding all difficulty numbers), SaveSystem (PlayerPrefs: stars, pearls, unlocks)
  UI/          UIFactory, HUD, MainMenu. All UI is built in code, so there's no prefab wiring.
  Editor/      LevelBuilder: procedural level generator (seeded, so it builds the same every time)
  Tests/       Edit-mode tests for challenges and saving
```

- **Tuning difficulty:** edit `Assets/_Game/ScriptableObjects/Levels/Level1..3.asset` (lava speed, surges, platform speed,
  challenge targets). To change the *layout* (gaps, heights, platform mix, step count), edit the `Specs` table at the top of
  `LevelBuilder.cs` and run Build All Scenes again. Re-running it **overwrites the generated scenes**, so make any manual
  scene edits after you've finished tuning the layout.
- **Better art:** every platform keeps its meshes under a `Visual` child, separate from the collider and script on the root.
  Drop in free low-poly models (Kenney City/Car kits, Quaternius, CC0 Sketchfab autos) under `Visual` and delete the primitives.
  Gameplay won't change.
- **Audio:** `LavaRiser.rumble` takes an AudioSource. Add a looping rumble clip and it gets louder as the lava gets closer.
  Street ambience (horns, vendor calls) can go on an AudioSource on the camera. freesound.org has CC0 clips.

## Tests

Open **Window > General > Test Runner**, go to **EditMode**, and click **Run All**. This covers challenge status and stars, scoring and save data.

## Roadmap (3-week plan)

- **Week 1:** set up the project, the player and camera feel, rising lava, death and respawn, and Level 1 as a grey box. *(Code done. Tune the feel in the editor.)*
- **Week 2:** all platform types, pickups, challenges, HUD, menu and saving. *(Code done.)* Swap in real models for L1 and L2.
- **Week 3:** L3 art pass, lava VFX (ember particles, heat haze post-process), audio, difficulty tuning, a standalone build
  (File > Build Profiles), and a demo video.
