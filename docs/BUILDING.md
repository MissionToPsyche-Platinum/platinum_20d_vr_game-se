# Building the two APK flavors

The game ships as one Android APK per game mode. Both are built from the same project;
the only difference is the mode the app boots into.

| Flavor | Boots into | Output file |
| --- | --- | --- |
| Event | the kiosk experience (mission-control event room) | `Builds/Android/PsycheVR-Event.apk` |
| Story | the narrative experience (bedroom desk) | `Builds/Android/PsycheVR-Story.apk` |

The `Builds/` folder sits at the repository root, next to `Psyche VR Experience/`, and is
ignored by git.

## From the editor

Tools > Build APK > **Event**, **Story**, or **Both**.

Tools > Build APK > **Release (Event kiosk)** builds `Builds/Android/PsycheVR-EventKiosk.apk`,
the Event build published for the Psyche team under the repository's GitHub Releases: Event
only, version 1.2.0 with a version code of at least 82, no session log uploads (the upload
settings are left out of the APK), and the hand-over message held back until staff do the
reset hold once after the app starts, which arms kiosk mode until the app is closed. It also
writes those two switches into `GameModeConfig.asset` and the version into the player
settings for the length of the build, and puts them back afterwards.

Each build writes the flavor's mode into `Assets/Resources/GameModeConfig.asset`, builds
`Assets/Scenes/Bedroom.unity` as the only scene, and then puts the asset back the way it
was. After a build, `git status` should not show `GameModeConfig.asset` as modified. If it
does (for example after the editor crashed mid-build), run
`git checkout -- "Psyche VR Experience/Assets/Resources/GameModeConfig.asset"`.

The Build Settings scene list is not used by these menu items, so its order does not
matter for the APKs.

## From the command line

Close the editor first. Replace the editor path with your install location.

```
"<Unity install>/Editor/Unity" -batchmode -nographics -quit \
  -buildTarget Android \
  -projectPath "<repo>/Psyche VR Experience" \
  -executeMethod PsycheVR.Modes.Editor.GameModeBuilder.BuildBoth \
  -logFile build.log
```

Use `BuildEvent` or `BuildStory` instead of `BuildBoth` for one flavor, or
`BuildKioskRelease` for the Event kiosk release. The process exits
non-zero when a build fails; the reason is in `build.log`.

## Install on a headset

```
adb install -r Builds/Android/PsycheVR-Event.apk
```

The first log line from the game says which mode it booted into:
`[GameModeManager] Booting in Event mode.`

## Changing which mode the editor plays in

Press Play uses the mode saved in `GameModeConfig.asset` (currently Event). To switch at
runtime without touching the asset, open the pause menu and hold the admin combo: both
grips and both thumbstick clicks together for 4 seconds. A small ring in the top-right
corner of the menu starts filling after the first second. When it completes, an ADMIN
section appears with Story Mode and Event Mode buttons (the current one restarts) and, in
Story mode only, Debug Teleport. In the editor, hold **F8** instead of the controller
combo. Closing the menu hides the section again.
