# Exporter

`script/exporter.ps1` copies the item XMLs to the game, starts it and syncs the files both ways while it runs.

## Requirements

- Windows with Bannerlord installed, Steam running and `MB_CLIENT_PATH` set to the game folder
- The client mod, by building `src/Module.Client`
- For thumbnails, the `AssetPackages` folder of the cRPG Steam Workshop item copied to `%MB_CLIENT_PATH%/Modules/cRPG`,
  and the .NET 10 SDK

## Export without any input

```
.\script\exporter.ps1 -Export items,thumbnails
```

The game opens, runs the exports and closes by itself. It is also the VS Code task `cRPG: Export Items and Thumbnails`.

- `items` updates `data/items.json`
- `thumbnails` renders every base item at 2048x960 and converts them to 512x240 WebP in `src/WebUI/public/items`

The graphics are set to the best quality during the export and `engine_config.txt` is restored at the end.

## Run commands from the console

```
.\script\exporter.ps1
```

Open the console with ALT + ~. The commands are `crpg.export_items`, `crpg.export_item_thumbnails`,
`crpg.compute_auto_stats`, `crpg.refund`, `crpg.scale` and `crpg.scale_weapon`. Thumbnails are converted when the game is
closed.
