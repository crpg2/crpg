# Update Mod

## Generate Asset Package

`cRPG/AssetPackages/pack0.tpac` contains the cRPG sprite sheets (map images and stuff).
Here is the step to step guide to update that file:

1. Build the client to generate some needed files
2. Put all asset sources in `%MB_CLIENT_PATH%/Modules/cRPG/AssetSources`
3. Create an empty folder `%MB_CLIENT_PATH%/Modules/cRPG/Assets`
4. Copy `%MB_CLIENT_PATH%/Modules/cRPG/bin/Win64_Shipping_Client` to `%MB_CLIENT_PATH%/Modules/cRPG/bin/Win64_Shipping_wEditor`
5. In `%MB_CLIENT_PATH%/Modules/cRPG/SubModule.xml` replace `<ModuleCategory value="Multiplayer"/>` by `<ModuleCategory value="SinglePlayer"/>`
6. Remove `%MB_CLIENT_PATH%/Modules/cRPG/GUI/*SpriteData.xml`
7. Launch `Mount & Blade II: Bannerlord - Modding Kit` and make sure to tick `cRPG` in the Singleplayer mods
8. Run the editor
9. Do `Window` / `Show Resource Browser`
10. Go to `Modules/cRPG/Assets`
11. Right click in the folder and `Import new asset`
12. Select all assets in `%MB_CLIENT_PATH%/Modules/cRPG/AssetSources/*`
13. In the editor do `File` / `Publish Module`
14. Select the `cRPG` Module
15. Tick `Packing Type` `Client`
16. Click `Publish` and select a random location such as `Desktop`
17. In the generated files, you'll get the `AssetPackages/pack0.tpac`. All the rest can be trashed

## Release a Patch

A regular patch goes to all the players, through c-rpg.eu and the Steam Workshop. A beta only goes to namidaka.fr, for the
Beta checkbox of the launcher. They are two separate processes: a regular patch doesn't need a beta first.

Both are run from the main checkout, with Steam running. The PC needs what is listed in
[Deployment](../deploy/README.md).

### Before Any Patch

Put the new or changed assets in `Modules/cRPG`:

| Assets                       | Folder            | Where                                          |
| ---------------------------- | ----------------- | ---------------------------------------------- |
| Client packages, from Meow   | `AssetPackages`   | `%MB_CLIENT_PATH%`                             |
| Server packages, from Meow   | `DsAssetPackages` | `%MB_SERVER_PATH%`                             |
| Maps                         | `SceneObj`        | `%MB_CLIENT_PATH%`, copied to the server later |
| Module sounds                | `ModuleSounds`    | `%MB_CLIENT_PATH%`                             |

- The deployment gets the missing packages and maps from the last regular patch, also for a beta. It deploys the ones
  already there as they are, so replace the outdated ones
- It only gets `ModuleSounds` if the whole folder is missing, so add new sounds to the existing folder
- The assets of a beta stay in these folders. Before a regular patch that must not include them, delete them from the
  client and the server: the live version of the packages and maps is downloaded again

These changes have to be on master before the version is bumped:

- `data/items.json`, updated with the [exporter](exporter.md) in the same pull request as the item XMLs. `patch.ps1` stops
  if it was forgotten
- `src/Module.Server/ModuleData/module_sounds.xml`, with an entry for each new module sound
- `data/removed-assets.txt`, with the packages and maps to remove from the mod. Delete them from the cRPG folders of the
  client and server too
- `src/Launcher/LauncherVersion.txt`, bumped if the launcher changed. Otherwise `patch.ps1` doesn't publish it

The API is deployed before the game servers, which keep running with the previous version of the mod until the end of their
round or match. A change of the endpoints they use has to work with both versions, or the players lose these rewards.

### Regular Patch

1. Optionally, get the latest master and run `.\script\patch.ps1 -Production -CheckOnly`. It exports, builds and checks
   everything without deploying, and doesn't need the version to be bumped
2. Run `.\script\bump.ps1 W.X.Y.Z`, where `W.X.Y` is the Bannerlord version and `Z` is the cRPG version. It gets the latest
   master, updates `src/Directory.Build.props`, `src/Module.Server/SubModule.xml` and `src/Module.Editor/SubModule.xml`,
   commits, tags `vZ` and pushes both. Master is protected, so only admins can push it
3. Run `.\script\patch.ps1 -Production`. It exports the items and thumbnails, builds that version in Release and deploys
   the website, the API, the mod and, if it changed, the launcher to c-rpg.eu, then updates the
   [game servers](../deploy/README.md#windows-game-servers) at the end of their round, and uploads the mod to the Steam
   Workshop. It can take the time of a match. If master moved on since the bump, run `git checkout vZ` first
4. Write the patch notes by [drafting a new release](https://github.com/crpg2/crpg/releases/new) and choosing the tag
   `vZ`. The website shows them

### Beta

1. Get the latest master and run `.\script\patch.ps1 -Beta`. It does the same as for a regular patch, but deploys to
   namidaka.fr and never to the Steam Workshop. No new version is needed. If only the binaries changed since the last beta,
   bump the version anyway: the launcher doesn't see that change otherwise. Add `-ModOnly` if the items, the API and the
   website didn't change: it only updates the mod and the game servers
2. Turn on the servers to test with `.\script\beta-servers.ps1 -On`, see
   [Deployment](../deploy/README.md#turn-the-beta-servers-on-or-off)
3. Test it with the Beta checkbox of the launcher. To fix something, start again from step 1. The launcher only offers its
   production version, so the one of a beta has to be downloaded from https://namidaka.fr/LauncherV3.exe
4. Turn the servers off with `.\script\beta-servers.ps1 -Off`

To deploy only the website and the API to beta, no version is needed: see [Deployment](../deploy/README.md#run).
