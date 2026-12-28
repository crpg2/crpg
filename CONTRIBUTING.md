# How to contribute to cRPG

Contributors should follow [Google Engineering Practices](https://google.github.io/eng-practices)! For example too large
PRs or PRs with no context might get ignored.

## Report a bug

- **Do not open GitHub issue if the bug is a security vulnerability in cRPG**, and instead follow
  the [security policy](https://github.com/crpg2/crpg/blob/master/SECURITY.md).
- **Ensure the bug was not already reported** by searching on GitHub under [Issues](https://github.com/crpg2/crpg/issues?q=is%3Aissue)
- If you're unable to find an open issue addressing the problem, open a new one. Make sure to include
  a title and a clear description, as much relevant information as possible, and ideally a screenshot
  or a video pointing out the issue

## Add a feature / Fix a bug

- Discuss first with the developers on the [cRPG Discord](https://discord.gg/c-rpg) if
  you're adding a new feature
- Open a new GitHub pull request with the patch
- Ensure the PR description clearly describes the problem and solution. Include the relevant issue
  number if applicable.
- Make sure the changes are correctly unit-tested. Tests can be skipped if the changes are
  on the mod itself since Bannerlord code is tedious to test

## High Level Architecture

![crpg-architecture](https://user-images.githubusercontent.com/9092290/95020344-df71a880-066a-11eb-8439-f21f90cbc9c7.png)

## Run

### VS Code Dev Container

- Install VS Code extension [Dev Containers](https://marketplace.visualstudio.com/items?itemName=ms-vscode-remote.remote-containers)
- Run the `Remote-Containers: Open Folder in Container` command from the Command Palette (F1)

[More info about dev containers](https://code.visualstudio.com/docs/remote/containers).

### Manually

#### Web API (src/WebApi)

- Download [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Download your favorite IDE: [Visual Studio](https://visualstudio.microsoft.com/vs), [Visual Studio Code](https://code.visualstudio.com), [Rider](https://www.jetbrains.com/rider)...
- Open the solution file Crpg.slnx
- Run `dotnet dev-certs https --trust` to be able to launch the API with HTTPS. The authentication creates a cookie
  with `SameSite=None` and recent version of Chrome requires HTTPS to do so
- Build and run (can be done without IDE using [dotnet cli](https://docs.microsoft.com/en-us/dotnet/core/tools/dotnet-run))

By default, the Web API uses an in-memory database so no DBMS need to be downloaded. To keep the data between two runs,
install [PostgreSQL](https://www.postgresql.org/download) with
[PostGIS](https://postgis.net/documentation/getting_started) and use the launch profile `Persistent Database`. It
connects to `localhost` with the user `postgres` and the password `root`, and creates the database.

Some features are disabled by default and require a secret key. To set a secret you can run
`dotnet user-secrets set "MY_SECRET_KEY" "MY_SECRET_VALUE"`. Here is the list of the features
that can be enabled:
- Steam authentication: `Steam:ApiKey` (acquired by [filling out this form](https://steamcommunity.com/dev/apikey))
- Epic Games authentication: `EpicGames:ClientId` + `EpicGames:ClientSecret`
- Xbox authentication: `Microsoft:ClientId` + `Microsoft:ClientSecret`
- Game server statistics: `Datadog:ApiKey` + `Datadog:ApplicationKey`
- Patch notes: `Github:AccessToken`
- Patreon donor synchronization: `Patreon:AccessToken` + `Patreon:CampaignId`

#### Web UI (src/WebUI)

- Download [Node.js 24](https://nodejs.org)
- Go to `src/WebUI`
- Copy `env.distr` to `.env`. It has the URL of the local Web API
- Run `npm install` to install dependencies
- Run `npm run dev` to launch the application on http://localhost:8080
- Use `npm run lint -- --fix` to fix the coding style

The client relies on the server so you have to run both.

#### Mod (src/Module.Client + src/Module.Server)

- Follow TaleWorlds' guide "[Hosting a custom server](https://moddocs.bannerlord.com/multiplayer/hosting_server)"
- Set the environment variable `MB_CLIENT_PATH` to your Bannerlord client installation
  (e.g. C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord)
- Set the environment variable `MB_SERVER_PATH` to your Bannerlord server installation
  (e.g. C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Dedicated Server)
- Build to generate the `Crpg.Module.dll` file in the Modules folder of both the client and the server
- Start the server, then the client, with the launch profiles of the projects. The server has one per game mode, in
  `src/Module.Server/Properties/launchSettings.json`

By default, the game server is not connected to the main cRPG server so you don't get
your characters when joining a server but a character is created with random items and
characteristics. To connect it to a Web API you need to set the environment variables
`CRPG_API_BASE_URL` and `CRPG_API_KEY`. Set the first one in the launch profile: each profile has its own value, beta or
production, which replaces the one of Windows. For a local Web API, they are `https://localhost:8000` and the
`ClientSecret` of `crpg-game-server` in `src/WebApi/appsettings.Development.json`.

Custom cRPG items, maps and sounds are not stored in the git repository. If you need them for development, build the mod
then download the ones of the last patch, several GB, with [Python](https://www.python.org/downloads) 3.12 or later.
From PowerShell:

```powershell
python script/fetch_assets.py client
python script/fetch_assets.py server --client "$env:MB_CLIENT_PATH"
```

## Test

- Web API: `dotnet test test/Application.UTest`, and the same for `Common.UTest`, `Persistence.UTest` and `Sdk.UTest`
- Web UI, from `src/WebUI`: `npm run test:unit`, `npm run lint` and `npm run typecheck`
- Mod: `dotnet test test/Module.UTest`. It needs `MB_SERVER_PATH` and is not run on pull requests

## More documentation

- [AGENTS.md](AGENTS.md): what each project contains
- [Chambers](doc/chambers.md): rules, live settings and log of the chamber blocks
- [Exporter](doc/exporter.md): update `data/items.json` and the item thumbnails after changing the item XMLs
- [Game events](doc/game_events.md): what the game server sends for the quests
- [Update Mod](doc/update-mod.md) and [Deployment](deploy/README.md): release a patch or a beta
