# Lava Galli — Explainer Video Script (about 8–10 minutes)

**How to record on a Mac:** press **Cmd + Shift + 5**, choose **Record Selected Portion** (or Entire Screen),
turn on your microphone under **Options**, and click **Record**. Stop from the menu bar icon. The video is
saved to the Desktop. Upload it to YouTube as **Unlisted** (or Public), and paste the link in the README,
the report and the submission form.

**Before recording:** close other apps, plug in the charger, open the project in Unity, set the Game view
**Scale** to 1x, and run **Tools → Lava Galli → Reset Saved Progress** so the demo starts fresh.

If you're a team, each member can record the part they built (section 5 of the report says who did what).

---

## 0:00 — Intro (30 s)
**Show:** the main menu in Play mode.
**Say:** "Hi, we're [names]. This is *Lava Galli*, a 3D survival platformer set in a Hyderabad neighbourhood.
Lava floods the street, and you escape by jumping across autos, push-carts, benches and chai stalls.
You collect items, complete challenges and get through three levels that get harder. In this video we'll show
how we built it step by step, so you can re-create it, and finish with a demo."

## 0:30 — Goal and plan (45 s)
**Show:** the report, section 1 (the "smaller steps" table).
**Say:** "We split the goal into ten smaller steps: the project setup, the player, the lava, the platforms,
pickups, challenges, game flow and UI, the three levels, graphics, and testing. We'll go through each one."

## 1:15 — Step 1: create the project (1 min)
**Show:** Unity Hub → New project → **Universal 3D** template; then Project Settings → Player → Active Input Handling;
then the `Assets/_Game` folders and the three `.asmdef` files in the Project window.
**Say:** "We used Unity 6.3 LTS with the Universal Render Pipeline. We switched to the new Input System,
created our folders, and added assembly definitions for runtime code, editor code and tests.
We don't use any third-party assets — everything is built from code."

## 2:15 — Step 2: player and camera (1 min)
**Show:** `PlayerController.cs` in the code editor (scroll to the coyote time / jump buffer fields), then the Player in the Inspector.
**Say:** "The player uses a CharacterController. We added coyote time, a jump buffer, variable jump height,
double jump and bounce. When you stand on a moving auto, the platform's movement is added to the player so you ride along.
`ThirdPersonCamera` goes on the Main Camera and orbits with the mouse."

## 3:15 — Step 3: lava (45 s)
**Show:** the Lava object with `LavaRiser`, then a Level Config asset in the Inspector.
**Say:** "`LavaRiser` sits on a big plane and rises over time, with surges in later levels. Irani chai slows it down.
All difficulty numbers live in a LevelConfig ScriptableObject, one per level, so balancing doesn't need code changes.
If the player's feet go below the lava, the LevelManager kills and respawns them at the last checkpoint."

## 4:00 — Step 4–5: platforms and pickups (1 min 15 s)
**Show:** the Hierarchy → Level → Platforms; click an auto (MovingPlatform), a crate (CrumblingPlatform), a tarp (BouncePlatform), a chai stall (Checkpoint). Then a Pickup.
**Say:** "Every street object has a box collider and a platform script on the root, and its meshes under a child called Visual.
Moving autos and carts slide back and forth, crates crumble, tarps bounce you up, water tanks sink, and chai stalls with a flag are checkpoints.
Pickups — Osmania biscuits, Irani chai, bangles and pearls — use one script with a type."
**Point to:** report section 3, the table of which script goes on which GameObject.

## 5:15 — Step 6–7: challenges, UI and saving (45 s)
**Show:** `Challenges.cs`, then the HUD in Play mode (challenge checklist top-left).
**Say:** "Each level has three challenges. ChallengeEvaluator turns the run's stats into stars; it's plain C#, so we unit-tested it.
The LevelManager runs the game states, and the HUD and menu are built from code. Progress is saved with PlayerPrefs."

## 6:00 — Step 8–9: level builder and graphics (1 min)
**Show:** the `Specs` table at the top of `LevelBuilder.cs`, then **Tools → Lava Galli → Build All Scenes** (with Play stopped) and the scene appearing.
**Say:** "Instead of placing hundreds of objects by hand, we wrote a level builder. Each level has a seed and settings
like gap size and which objects appear. One click builds all four scenes — the platforms, pickups, buildings, lava, player,
camera and manager — and wires them together. A second file sets up the lighting, the sunset sky, bloom and colour grading,
procedural textures and the lava's embers and smoke."

## 7:00 — Step 10: testing (20 s)
**Show:** Window → General → Test Runner → EditMode → Run All → 7 green ticks.
**Say:** "We have seven unit tests for challenges, scoring and saving, and they all pass."

## 7:20 — Demo (2 min)
**Show:** press Play. Main menu → Level 1. Play through part of it:
- collect a biscuit, an Irani chai (point out the lava slowing), reach a chai-stall checkpoint (flag changes),
- fall in the lava on purpose once to show respawn,
- finish the level and show the win screen with stars.
Then start Level 2 briefly to show moving autos, crumbling crates and a bouncy tarp. If you can, show Level 3's sinking water tanks and a double jump with a bangle.

## 9:20 — Wrap-up (20 s)
**Show:** the GitHub page.
**Say:** "The code, the report and step-by-step run instructions are on GitHub — the link is in the description. Thanks for watching!"

---

**YouTube description template:**

> Lava Galli — a 3D lava-escape platformer set in Hyderabad, made in Unity 6 (URP) for the Foundations of Immersive Technology course.
> GitHub (code + report + run instructions): https://github.com/palakora123/lava-galli
> 0:00 Intro · 0:30 Plan · 1:15 Project setup · 2:15 Player · 3:15 Lava · 4:00 Platforms & pickups · 5:15 Challenges & UI · 6:00 Level builder & graphics · 7:00 Tests · 7:20 Demo
