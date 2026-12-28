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

## Update Client/Server Mod

1. Put the new or changed `AssetPackages` (client) and `DsAssetPackages` (server) from Meow in the cRPG folders. The
   deployment gets the missing ones from the last patch
2. Put the new or changed maps in the `SceneObj` folder of the client. The deployment copies them to the server
3. Bump the version in `src/Directory.Build.props`, `src/Module.Server/SubModule.xml` and
   `src/Module.Editor/SubModule.xml`. If Bannerlord was updated, also change `DependentVersion`
4. Run `git commit -am 'mod: bump version vW.X.Y.Z' && git push && git tag vZ && git push --tags`
   where `W.X.Y` is the Bannerlord version and `Z` is the cRPG version
5. With Steam running, run `.\script\patch.ps1 -Beta`. It exports the thumbnails if the items or asset packages changed,
   builds that version in Release and [deploys](../deploy/README.md) it to beta
6. Test it with the Beta checkbox of the launcher. To fix something, start again from step 3 with a new version
7. With Steam running, run `.\script\patch.ps1 -Production`. It deploys the same version, also to the Steam Workshop. If
   master moved on since, run `git checkout vZ` first
8. Update Bannerlord on the game servers if needed:
   `steamcmd +force_install_dir bannerlord +login anonymous +app_update 1863440 +exit`
9. Write the patch notes by [drafting a new release](https://github.com/crpg2/crpg/releases/new) and choosing the tag
   `vZ`. The website shows them

`data/items.json` is updated with the [exporter](exporter.md) in the same pull request as the item XMLs. The script stops
if it was forgotten.

If the launcher changed, `src/Launcher/LauncherVersion.txt` has to be bumped for the script to publish it.
