# Repository root

- `ProjectSettings/ProjectVersion.txt` records the editor version. `Packages/manifest.json` lists dependencies.
- Inspect `Assets/Scenes/DominoTableScene.unity` for the active Canvas, game controller and API client.
- `.github/workflows/deploy.yml` runs both mobile builds on version tags such as `v1.2.3` for Google Play internal drafts and TestFlight. Manual builds allow optional uploads. Both platforms use the production HTTPS origin from Assets/Resources/ApiEndpoints.json without workflow overrides.
- `.github/workflows/android-production.yml` builds a signed Unity Android App Bundle (`.aab`) and manually submits it to Google Play (`com.tundastudios.dominoscutthroat`).
- `.github/workflows/ios-production.yml` uses the Domino environment for both jobs, builds the Unity iOS Xcode project, archives a signed `.ipa` on macOS, and manually uploads it to TestFlight / App Store Connect.
