<h1 align="center">Temporal Echo</h1>

<p align="center">
  <b>A grid puzzle game where your past selves are part of the solution.</b><br>
  Record a turn, rewind time and cooperate with clones that replay exactly what you did.
</p>

<p align="center">
  <img src="Media/Screenshots/main-menu.jpg" alt="Temporal Echo main menu" width="820">
</p>

<p align="center">
  <img alt="Unity 6000.0.67f1" src="https://img.shields.io/badge/Unity-6000.0.67f1-black?logo=unity">
  <img alt="URP 17" src="https://img.shields.io/badge/Render%20Pipeline-URP%2017-7b5cff">
  <img alt="C#" src="https://img.shields.io/badge/Language-C%23-239120">
  <img alt="Platforms" src="https://img.shields.io/badge/Platforms-Windows%20%7C%20Android-1f8ad2">
  <img alt="Status" src="https://img.shields.io/badge/Status-In%20development-f0a500">
</p>

---

## 🎬 Trailer

[Watch the Temporal Echo trailer](https://drive.google.com/file/d/1fF9CMgP0KFvGJqrpRR0kongFRP1gkNtv/view?usp=drive_link)

## 🎮 How it plays

Each level is a small isometric diorama with pressure plates, sliding doors, ramps, pushable crates and an exit portal. Most of them cannot be solved alone.

1. **Move** across the grid one tile at a time. Recording starts with your first move.
2. **Press CLONE** to end the turn. Time rewinds and your recorded turn becomes a holographic clone.
3. **Play the next turn** while every clone replays its moves at exactly the same moments, holding plates, opening doors and pushing crates.
4. **Reach the exit** before the level timer runs out.

The challenge is planning: what each recording must do, how long it must wait and what the next actor inherits from the previous one.

<table>
  <tr>
    <td align="center" width="33%">
      <img src="Media/Level1_gif.gif" alt="Level 1 gameplay"><br>
      <b>Level 1:</b> a clone holds the plate so the door stays open.
    </td>
    <td align="center" width="33%">
      <img src="Media/Level3_gif.gif" alt="Level 3 gameplay"><br>
      <b>Level 3:</b> two clones, where the first one makes the second one's route possible.
    </td>
    <td align="center" width="33%">
      <img src="Media/Level6_gif.gif" alt="Level 6 gameplay"><br>
      <b>Level 6:</b> one crate becomes two bridges at two different moments.
    </td>
  </tr>
</table>

## 🖼️ Screenshots

<table>
  <tr>
    <td><img src="Media/Screenshots/level-9.jpg" alt="Level 9: Double-timed bridge"></td>
    <td><img src="Media/Screenshots/level-12.jpg" alt="Level 12: Narrow turn"></td>
  </tr>
  <tr>
    <td align="center">Level 9: crates, ramps and two clones on a raised route</td>
    <td align="center">Level 12: two crates and a narrow corridor</td>
  </tr>
</table>

<p align="center">
  <img src="Media/Screenshots/level-complete.jpg" alt="Level complete card" width="640"><br>
  The level-complete card shows your time and highlights a new personal best.
</p>

## ✨ Features

- **12 handcrafted levels** that introduce plates, doors, ramps and crates step by step, then combine them into multi-clone puzzles.
- **Deterministic replay.** Clones keep their original timing in every turn. A blocked step is skipped and never lets a clone pass through a closed door.
- **Readable cause and effect.** Mechanics are colour-linked (cyan, magenta and amber). Clones render as holograms and VFX mark plate presses, door movement and crate pushes.
- **Expressive robot hero** that blinks, looks surprised when it bumps into a wall and celebrates at the exit.
- **Neon diorama look** with URP lighting, colour grading, ambient particles and scene fades.
- **Keyboard and touch controls** with a HUD that respects the screen's safe area on phones.
- **Best times per level**, shown in level select and on the completion card.

## 🕹️ Controls

| Action | Keyboard (Windows) | Touch (Android) |
| --- | --- | --- |
| Move one tile | `W` `A` `S` `D` / arrow keys | Swipe |
| Create a clone and rewind | `R` | **CLONE** button |
| Restart the level | Reset button | Reset button |
| Pause and audio settings | Pause button | Pause button |

## 🧩 Levels

| # | Theme | What it teaches |
| --- | --- | --- |
| 1–3 | Plates and doors | Clones hold plates; waiting is part of a recording; two clones depend on each other |
| 4 | Ramps | Timing three elevated doors in sequence |
| 5–6 | Crates | Crates pushed on the floor become bridges on the upper route |
| 7 | Service Room | Two clones hold checkpoints while the player builds a bridge |
| 8–9 | Handover, Double-Timed Bridge | Handing a task from one recording to the next |
| 10 | Shared Load | Two clones pass the same crate to each other |
| 11 | Resonance Lock | Holding matching symbol plates at the same time |
| 12 | Narrow Turn | Two crates and a corridor that only opens for the final run |

## 🧠 Technical highlights

- **Recording and replay** (`Assets/Scripts/Recording`, `Assets/Scripts/Clone`). Accepted moves are stored with timestamps and replayed tile by tile, so the result does not depend on frame rate.
- **Turn flow** (`Assets/Scripts/Level/LevelResetManager.cs`). Rewinds the world, spawns clones, starts replays and the player's recording together, and handles the level timer, exit and best times.
- **Grid mechanics** (`Assets/Scripts/Mechanics`). Pressure plates, sliding doors, ramps, pushable crates and the resonance lock react to clones exactly as they react to the player.
- **Input** (`Assets/Scripts/Player`). The Unity Input System drives keyboard input. Swipes have distance and axis dead-zone thresholds, and touches that start on UI never move the player.
- **Presentation** (`Assets/Scripts/VFX`, `Assets/Scripts/UI`). Pooled VFX, hologram clone materials, robot eye expressions, a neon HUD built by editor tools and a safe-area fitter for notched phones.
- **Automated tests** (`Assets/Tests/PlayMode`). PlayMode tests play the full solution of every level with synthetic keyboard input and cover replay rules, touch input, menus and movement trails.

## 🛠️ Getting started

1. Install **Unity 6000.0.67f1**. Add the Android Build Support module if you want to build for Android.
2. Clone the repository and open the `Time Clone Puzzle Game` folder in Unity Hub.
3. Open `Assets/Scenes/MainMenu.unity` and press Play.

To run the PlayMode test suite from PowerShell (close the editor first):

```powershell
.\Tools\Test-Unity.ps1 -UnityPath 'C:\Path\To\Unity\6000.0.67f1\Editor\Unity.exe'
```

Use `-TestFilter <TestName>` to run a single test.

## 📁 Project structure

```text
Assets/
  Scenes/          MainMenu, Level_1 … Level_12, _LevelTemplate
  Scripts/         Player, Recording, Clone, Level, Mechanics, UI, VFX, Audio
  Prefabs/         Player, Clone, mechanics, environment tiles and VFX
  Editor/          Art and HUD builder tools
  Tests/PlayMode/  Level solutions and gameplay rule tests
docs/              Design review and per-level design notes
Media/             README screenshots and GIFs
Tools/             Command-line test runner
```

## 👤 About the project

Temporal Echo is an independently developed game. I handle game design, programming, puzzle and level design, UI, audio integration, visual polish and testing.

The goal is to take the game through the full cycle, from concept to development, polish, playtesting, marketing, release and player feedback, as my first commercial release.

### Roadmap

- [x] Core record and replay loop with multiple clones
- [x] 12 levels with plates, doors, ramps and crates
- [x] Neon visual pass: mechanics, characters, lighting, HUD
- [ ] Mobile performance pass and on-device testing
- [ ] Onboarding hints for the first levels
- [ ] Playtesting with new players
- [ ] Store page and release

## 📬 Contact

Questions and feedback are welcome through GitHub issues.
