# Psyche Mission: VR Experience

> This work was created in partial fulfillment of Arizona State University Capstone Course "SER 401/402". The work is a result of the Psyche Student Collaborations component of NASA's Psyche Mission (https://psyche.ssl.berkeley.edu). "Psyche: A Journey to a Metal World" [Contract number NNM16AA09C] is part of the NASA Discovery Program mission to solar system targets. Trade names and trademarks of ASU and NASA are used in this work for identification only. Their usage does not constitute an official endorsement, either expressed or implied, by Arizona State University or National Aeronautics and Space Administration. The content is solely the responsibility of the authors and does not necessarily represent the official views of ASU or NASA.

A virtual reality experience about NASA's Psyche mission for the Meta Quest 3, made for outreach booths. The visitor steps into a small mission control room and, using only their hands, builds a model of the Psyche spacecraft, explores the mission control computer and flips through picture books about the mission, before the real launch video plays.

Built by capstone team Platinum 20d (Arizona State University, Software Engineering) with the Psyche Student Collaborations program. Learn about the real mission at [science.nasa.gov/mission/psyche](https://science.nasa.gov/mission/psyche/).

|                         |                                                  |
| ----------------------- | ------------------------------------------------ |
| Engine                  | Unity 6000.3.8f1 (Universal Render Pipeline)     |
| VR                      | OpenXR 1.16.1, XR Interaction Toolkit 3.3.1      |
| Headset                 | Meta Quest 3 (standalone Android APK)            |
| App name on the headset | T-Minus Psyche (`com.missiontopsyche.psyche20d`) |

## How it plays

The game starts in the mission control event room. The visitor squeezes both triggers to start, has 2.5 minutes to assemble the spacecraft, and then the real launch video plays; the room stays open for free play afterwards. Staff reset the room for the next visitor with a six-button hold on the controllers: left grip, trigger and Y with right grip, trigger and thumbstick click, held for 4 seconds.

Each time the app starts it plays like a personal headset: the launch video is followed by free play with no message. The first reset hold after the app starts arms kiosk mode: "Kiosk mode activated" shows once, and from then on every session ends with a card asking the visitor to hand the headset back. It stays armed until the app is closed, so staff arm it again each time they start the app.

## Download

The ready-to-install APK is on this repository's **Releases** page, together with the event team sheet, the visitor guide, the visitor questionnaire and a `release.txt` with install steps. No Unity install is needed to run it on a headset.

## Getting started

You need:

- Unity **6000.3.8f1** exactly, installed through Unity Hub with the Android Build Support module (SDK, NDK and OpenJDK). Another editor version rewrites asset files.
- Git and Git LFS (`git lfs install` once per machine).
- A Meta Quest 3 with Developer Mode on, and `adb` (it comes with Unity's Android SDK).

Then:

1. `git clone https://github.com/MissionToPsyche-Platinum/platinum_20d_vr_game-se.git`
2. `git lfs pull` inside the clone.
3. In Unity Hub choose **Add** and pick the `Psyche VR Experience` folder inside the clone. The first import takes several minutes.
4. Open `Assets/Scenes/Bedroom.unity`.

[SETUP_CHECKLIST.md](SETUP_CHECKLIST.md) has the full checklist for a new team member.

Pressing Play in the editor starts the mode saved in `Assets/Resources/GameModeConfig.asset`. [docs/XR-DEVICE-SIMULATOR.md](docs/XR-DEVICE-SIMULATOR.md) covers playing in the editor without a headset.

## Building the APK

Use the **Tools > Build APK** menu in the editor. Do not use File > Build Settings > Build and Run: it skips the build stamp and the mode setting.

| Menu item                                 | Output                                                                                                                                     |
| ----------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------ |
| Tools > Build APK > Release (Event kiosk) | `Builds/Android/PsycheVR-EventKiosk.apk`, the build on the Releases page: no session log uploads, kiosk mode armed by the staff reset hold |
| Tools > Build APK > Event                 | `Builds/Android/PsycheVR-Event.apk`, with session log uploads when the machine has upload settings                                         |

The menu is `GameModeBuilder` in `Assets/Scripts/Modes/Editor/GameModeBuilder.cs`. Each build:

- writes the mode into `Assets/Resources/GameModeConfig.asset`, builds `Bedroom.unity` as the only scene, and puts the asset back afterwards, so `git status` stays clean;
- stamps the APK with the Git short hash, the UTC build time, the mode and a raised Android version code (the stamp shows up in every session log);
- leaves the editor-only XR Device Simulator out of the APK;
- runs the release checks first (also available as **Tools > Release > Check Build**).

The `Builds/` folder sits at the repository root and is ignored by Git. [docs/BUILDING.md](docs/BUILDING.md) has the command-line build and the fix for an interrupted build.

## Installing on a headset

1. Turn on Developer Mode for the headset in the Meta Horizon phone app.

2. Connect the headset by USB-C and accept the debugging prompt inside the headset. `adb devices` should list it.

3. Install:
   
   ```
   adb install -r Builds/Android/PsycheVR-EventKiosk.apk
   ```

4. In the headset, open Library > Unknown Sources and start **T-Minus Psyche**.

Every build shares one package id, so installing one replaces the other. Set a room-scale boundary of about 2 x 2 m before playing.

## Project layout

```
platinum_20d_vr_game-se/
├── Psyche VR Experience/        the Unity project
│   ├── Assets/
│   │   ├── Scenes/              Bedroom.unity (the game), Bedroom_Sandbox, Test_Snapzone
│   │   ├── Scripts/
│   │   │   ├── Modes/           GameModeManager and the build menu (Editor/)
│   │   │   ├── Kiosk/           Event mode session clock, messages and staff reset
│   │   │   ├── Gameplay/        grab system, books, desk toys, ops console, puzzle, launch video
│   │   │   ├── Data/            session logger and uploader
│   │   │   ├── Audio/  UI/  VR/ sounds, menus and boards, hands and teleport
│   │   │   └── Testing/         stress-test helpers
│   │   ├── Prefabs/             Environment, Kiosk, Props, VR
│   │   ├── Art/  Audio/  Video/ models, textures, book pages, sounds, launch footage
│   │   ├── Resources/           GameModeConfig and other assets loaded at run time
│   │   ├── Editor/              book and puzzle authoring tools
│   │   ├── Tests/               EditMode, PlayMode and SessionUpload tests
│   │   └── ThirdParty/          third-party asset packs (see CREDITS.md)
│   ├── Packages/                manifest and the embedded XR Interaction Toolkit
│   └── ProjectSettings/
├── docs/                        guides (list below)
├── tools/                       Python and Apps Script tools (below)
├── CONTRIBUTING.md              branches, commits and pull requests
├── CREDITS.md                   third-party asset credits
└── SETUP_CHECKLIST.md           new team member checklist
```

## Tools

| Folder                     | What it does                                                                                                                                                                            |
| -------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `tools/session-log-report` | Reads the session logs the game uploads and prints the field metrics: Event Completion Rate, Field Abnormal Exit Rate, worst scene load and frame rate. Writes one CSV row per session. |
| `tools/ovr-metrics-report` | Reads an OVR Metrics Tool CSV capture and prints frame overruns, first and last ten-minute frame rate, and peak battery temperature.                                                    |
| `tools/session-log-upload` | The Google Apps Script web app that receives session logs into Drive and a Sheet (`Code.gs`), plus `verify_upload.py` to check a deployment.                                            |

Each tool folder has its own README or test file with usage. All Python tools use the standard library only.

## Documentation

| File                                                       | Topic                                                                             |
| ---------------------------------------------------------- | --------------------------------------------------------------------------------- |
| [docs/BUILDING.md](docs/BUILDING.md)                       | building the APKs and the command-line build                                      |
| [docs/SESSION_DATA_LOGGER.md](docs/SESSION_DATA_LOGGER.md) | what the session logger records and how uploads work                              |
| [docs/FRAME_RATE.md](docs/FRAME_RATE.md)                   | Event mode frame-rate findings on the Quest 3                                     |
| [docs/event/](docs/event/)                                 | documents for the event team: team sheet, visitor guide and visitor questionnaire |
| [docs/XR-DEVICE-SIMULATOR.md](docs/XR-DEVICE-SIMULATOR.md) | playing in the editor without a headset                                           |
| [docs/QUALITY_RESULTS.md](docs/QUALITY_RESULTS.md)         | Software Quality Plan results template                                            |
| [docs/ASSET_AUDIT.csv](docs/ASSET_AUDIT.csv)               | per-file asset license audit                                                      |

## Contributing

All work is tracked in Taiga, and every branch, commit and pull request carries its Taiga reference. [CONTRIBUTING.md](CONTRIBUTING.md) has the branch names, commit format and pull request process.

## Credits

Every third-party asset in the game is recorded in **[CREDITS.md](CREDITS.md)** with its title, author, source, license and what we changed. That file is this project's credits section: add a row there for every new third-party asset. [docs/ASSET_AUDIT.csv](docs/ASSET_AUDIT.csv) is the file-by-file audit behind it.

Mission credit order: NASA, ASU, JPL-Caltech, Psyche Project. NASA and Psyche mission images and models are courtesy NASA/JPL-Caltech/ASU.

## Team

| Name             | Role                               |
| ---------------- | ---------------------------------- |
| Zachariah Hintze | Git Master / Project Lead          |
| Richard Jaworski | Scrum Master / Front-End Developer |
| Ethan Tomasi     | Back-End Developer                 |

## Acknowledgments

- **Dr. Cassie Bowman**, project sponsor, NASA Psyche mission, Arizona State University
- **Psyche Student Collaborations**, the program this project belongs to
- **Arizona State University**, School of Computing and Augmented Intelligence
