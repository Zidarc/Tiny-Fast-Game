# Tiny FAST

**🏆 Winner, Game Development – Game Jam 2026 at ACM Coders' Cup '26 (FAST NUCES Karachi)**

A 2.5D isometric Android game built in one competition morning on the surprise theme **"Tiny World"**.
The whole game lives on a miniature, floating version of the real **FAST Karachi campus**.
By day you build the campus. When the skeletons arrive, you fight.

Built by team **Tafreeh**.

**[📱 Download the APK](https://github.com/Zidarc/Tiny-Fast-Game/releases/download/v1.0/TinyFAST.apk)** · **[🎬 Watch the gameplay demo](https://github.com/Zidarc/Tiny-Fast-Game/releases/download/v1.0/demo_vid.mp4)**

![Tiny FAST main menu: the FAST Karachi campus as a tiny floating island](docs/screenshots/1-main-menu.png)

| Build the campus | Upgrade buildings |
|---|---|
| ![Knight in front of the CS building, Main Hall upgrade card](docs/screenshots/2-campus-main-hall.png) | ![Ballista defense upgrade card at the castle gate](docs/screenshots/3-campus-upgrade.png) |

![Arena: dashing through skeletons, collecting gems for combos](docs/screenshots/4-arena.png)

---

## How it plays

The game has two halves that feed each other:

**🏗️ Build the campus**
- Walk a small knight around a miniature FAST Karachi campus (CS, EE, Multipurpose, AI department, mosque, courts).
- Gold mines, elixir pumps and a dark elixir drill fill up in real time, even while the app is closed. Walk past them to collect.
- Stand next to a real FAST building to upgrade it:
  - **CS building** → Main Hall (bigger storage, unlocks higher levels)
  - **EE building** → powers the gold mines
  - **Multipurpose building** → elixir lab
  - **AI department** → dark lab
- Every level makes the building grow and raises a new flag on its roof.

**⚔️ Survive the arena**
- Walk onto the futsal ground and press **FIGHT!**
- Survive a 90-second skeleton fight: move with the joystick, **DASH** through enemies and collect gems for combos.
- Winning pays **diamonds**, with a bonus for a higher score.

**🔨 Level up**
- The Sports Room is the **Armory**: forge better weapons with diamonds (sword → battle axe → great sword → war axe → royal blade).
- A better weapon recharges your dash faster and gives more points per smash.

**Core loop:** mine → upgrade → fight for diamonds → forge a better weapon → fight better.

## Controls

| Action | Control |
|---|---|
| Move | Floating joystick (left half of the screen) |
| Collect | Walk next to a miner |
| Upgrade / Forge / Fight | Stand next to a building, tap the card button |
| Dash and smash | DASH button (bottom right, arena) |
| Pause | Pause button (top right) or Android back button |

The **GOAL** line at the top of the screen always tells you the next useful thing to do.

## Download and play

Both files are attached to the [v1.0 release](https://github.com/Zidarc/Tiny-Fast-Game/releases/tag/v1.0):

- **[TinyFAST.apk](https://github.com/Zidarc/Tiny-Fast-Game/releases/download/v1.0/TinyFAST.apk)**: install it on an Android phone (allow installs from unknown sources when asked).
- **[demo_vid.mp4](https://github.com/Zidarc/Tiny-Fast-Game/releases/download/v1.0/demo_vid.mp4)**: gameplay demo video.

## Tech stack

- **Unity 6.3 LTS** (6000.3.28f1)
- **C#**
- **Universal Render Pipeline (URP)**
- **Input System** (touch joystick and buttons)
- **AI Navigation / NavMesh** (skeleton pathfinding)
- **TextMeshPro**
- **Blender** (FAST campus model, split and exported per building)

## Project structure

```
Assets/_Game/
├── Scenes/       MainMenu, Campus, Game (arena)
├── Scripts/
│   ├── Campus/   buildings, miners, campus HUD
│   ├── Core/     game manager, economy, audio, score
│   ├── Enemies/  skeletons and spawner
│   ├── Player/   player controller and dash
│   ├── Pickups/  gems, hearts, power-ups
│   ├── UI/       joystick, dash button, HUD, menus
│   ├── CameraFX/ isometric camera, floating text, torches
│   └── Editor/   build pipeline and content generation
└── Tests/        EditMode and PlayMode tests
Tools/            build, install and test scripts (Windows)
```

## Run it yourself

1. Install **Unity 6000.3.28f1** with the **Android Build Support** module (Unity Hub → Installs → Add modules).
2. Clone the repo and open the folder in Unity Hub (**Add → Add project from disk**).
3. Open `Assets/_Game/Scenes/MainMenu.unity` and press **Play**.
4. To build the APK: **File → Build Profiles → Android → Build**, or run `Tools/build_apk.cmd` (edit the Unity path inside it first).

To run the tests, use **Window → General → Test Runner**, or run `Tools/run_tests.cmd`.

## Team Tafreeh

- Abdul Rahman Azam
- Mufeez Hanif
- Asfand Ahmed
- Ali Hussain
- Raghib Rizwan

Thanks to **ACM NUCES Karachi**, **TEKNOFEST Pakistan** and the Coders' Cup organizers.

## Credits

Every third-party asset (KayKit, Kenney, Ninja Adventure, Lilita One font) is CC0 or OFL. The full list with sources is in [CREDITS.md](CREDITS.md).
The FAST Karachi campus model is our team's own work.
