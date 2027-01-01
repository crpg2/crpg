# Deployment

## Requirements

- Linux or Windows with [WSL](https://docs.microsoft.com/en-us/windows/wsl/install-win10)
- [ansible](https://docs.ansible.com/ansible/latest/installation_guide/intro_installation.html)
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 24](https://nodejs.org)
- git and rsync
- OPT: `pip install datadog pyyaml packaging`

## Set up WSL

`patch.ps1` uses a distro named `crpg`. From Windows, create it and choose a user name and password:

```powershell
wsl --install -d Ubuntu-24.04 --name crpg
```

In the distro, install the tools:

```bash
sudo apt update
sudo apt install -y ansible curl dotnet-sdk-10.0 git rsync
curl -fsSL https://deb.nodesource.com/setup_24.x | sudo -E bash -
sudo apt install -y nodejs
```

Install the Ansible role of Datadog, from the `deploy` folder of your checkout of the repository:

```bash
cd /mnt/c/<path of the repository>/deploy
ansible-galaxy install -r requirements.yml
```

Create an SSH key, or copy yours to `~/.ssh`: the ones of Windows are not used. Once its public key is added to the
`ansible` user of the hosts, connect to each one to accept its host key:

```bash
ssh-keygen -t ed25519
ssh ansible@c-rpg.eu
ssh ansible@namidaka.fr
```

Create the files of the vault passwords in the same `deploy` folder, `secret` for production and `secret-beta` for beta.
Git ignores them. They are not text files but scripts that print the password, with LF line endings:

```bash
#!/bin/bash
echo '<password>'
```

They have to be executable, which the files of the Windows drives always are.

Then check the passwords and the access to production and beta, which changes nothing on them:

```bash
ANSIBLE_CONFIG=./ansible.cfg ansible centralservers -b -m ping
ANSIBLE_CONFIG=./ansible.cfg ansible gameservers_win -m ansible.windows.win_ping
ANSIBLE_CONFIG=./ansible.cfg ANSIBLE_VAULT_PASSWORD_FILE=secret-beta ansible -i inventories/beta centralservers -b -m ping
```

From Windows, `.\script\patch.ps1 -Beta -CheckOnly` checks the rest.

## Release a patch

From Windows, `.\script\bump.ps1 <version>` bumps the version, tags it and pushes. Then `.\script\patch.ps1 -Production`
builds that version of the mod and deploys it to production, or `.\script\patch.ps1 -Beta` to beta. The deployment
runs in [WSL](#set-up-wsl). The other steps are in [Update Mod](../doc/update-mod.md).

To deploy from a new PC:

- set `MB_CLIENT_PATH` and `MB_SERVER_PATH` in Windows to the folders of Bannerlord and its dedicated server
- have a Steam account that can update the Workshop item
- [set up WSL](#set-up-wsl), with the vault passwords and an SSH key
- if the WSL distro has another name than `crpg`, add `-WslDistro <name>`

To run it without typing the passphrase of your SSH key, for example from a script, load the key into an agent in WSL and
leave that window open:

```bash
rm -f ~/.ssh/agent.sock
ssh-agent -a ~/.ssh/agent.sock
SSH_AUTH_SOCK=~/.ssh/agent.sock ssh-add
```

`patch.ps1` and `beta-servers.ps1` use that socket. For another one, pass it in `SSH_AUTH_SOCK`, with `WSLENV` set to
`SSH_AUTH_SOCK`.

`-CheckOnly` does everything except deploying: it exports, builds, gets the missing assets and runs the checks.

## Run

- upload your SSH public key to all hosts
- `ansible-galaxy install -r requirements.yml`
- `ANSIBLE_CONFIG=./ansible.cfg ansible-playbook playbook.yml`

This deploys the checked out code to production (c-rpg.eu). To deploy it to beta (namidaka.fr) instead:

`ANSIBLE_CONFIG=./ansible.cfg ANSIBLE_VAULT_PASSWORD_FILE=secret-beta ansible-playbook -i inventories/beta playbook.yml`

This leaves the mod out. Add `-e crpg_publish_mod=true` to also publish it for the Beta checkbox of the launcher. It never
goes to the Steam Workshop.

`script/deploy.sh` runs the same command with what is not in git, i.e. the item thumbnails, the launcher and the vault
passwords, taken from the Windows checkout. If master has new items since the last export, run the
[exporter](../doc/exporter.md) first to get their thumbnails. To deploy only the website and the API of the latest master
to beta, run it in the clone that `patch.ps1` creates:

```bash
cd ~/crpg-deploy
git fetch origin
git checkout --detach origin/master
CRPG_REPO_PATH=/mnt/c/<path of the repository> bash script/deploy.sh beta playbook.yml
```

To deploy only a part, add the roles to run, e.g. `--tags crpg-web-ui,crpg-web-api`, or the ones to skip, e.g.
`--skip-tags crpg-launcher`. `patch.ps1 -ModOnly` does it for the mod and the game servers. The Steam Workshop upload runs
last. To retry it alone, use `--tags crpg-workshop`.

Publishing the mod needs `MB_CLIENT_PATH` and `MB_SERVER_PATH`, as WSL paths (`/mnt/c/...`), and a clone rather than a
git worktree, that git can't read from WSL.

The asset packages, maps and `ModuleSounds` missing from the cRPG folders of the client and server are taken from
c-rpg.eu, i.e. the last patch. The ones already there are deployed as they are, so delete the outdated ones first. To
remove some from the mod, delete them and add them to `data/removed-assets.txt`.

The maps of the client replace the ones of the server, so change them in the client folder only.

The settings of each environment are in `inventories`, what they have in common is in `group_vars`. Each one has its own
vault password: `secret` for production and `secret-beta` for beta.

## Windows game servers

Publishing the mod also updates the Windows machines of the `gameservers_win` group, over SSH:

1. The new version is downloaded while people play
2. The empty servers close right away. The players of the others are warned, and each server closes at the end of its round. Conquest, siege and team deathmatch finish their
   match, and the duel modes close after a minute. The deployment waits for them
3. The module is replaced, and Bannerlord is updated to its latest version. The previous module is kept in
   `cRPG-previous`, next to `Modules`
4. The servers start again, and the deployment checks that they run the new version

The servers of a machine share the same files, so they are all closed until the last one has finished. The ones that
finish a match are closed first, and the others stay open meanwhile.

The servers of each machine are listed in its `inventories/<environment>/host_vars` file. The next deployment starts the
ones that were added. The ones that were removed close the same way and don't start again.

If it is interrupted, the servers that closed stay closed. To resume it, or to retry it alone, run this in the clone:

```bash
CRPG_REPO_PATH=/mnt/c/<path of the repository> bash script/deploy.sh production playbook.yml --tags crpg-game-server-update
```

The servers run in the session of the Windows user `crpg`, that the deployment creates and that logs on by itself when
Windows starts. Scheduled tasks start them then, and they are restarted if they stop. Nobody has to stay connected. The first
time, the deployment restarts Windows to open this session, only if no other game server is running.

The website gets the number of players from Datadog: each server sends its own to the Datadog agent of its machine, that the
deployment installs if it is missing. This needs `datadog_api_key`, that is only set in production.

To restart a server without interrupting its round, run this on the machine through SSH as `ansible`, or in PowerShell as an
administrator, for example for the battle of the beta of `crpg01`:

```powershell
powershell -ExecutionPolicy Bypass -File C:\crpg-beta\Invoke-GameServer.ps1 -ServerPath C:\bannerlord-beta -InstancePrefix crpg01_beta -Names a -Command crpg_restart
```

A battle server can have a `boost` in its settings: a day and hours, in the time zone of `crpg_happy_hours`, when it runs as
a boosted battle with another experience multiplier. It restarts at the end of the round to change its name in the list.
The multipliers and the happy hours only apply to the experience, not to the gold.

The API key, the token and the configurations come from this folder and are installed by the deployment. The changes made on
the machine are lost. If the mod is the same, the servers are not restarted, and use the new settings the next time they
start, for example with `crpg_restart`.

### Turn the beta servers on or off

The beta servers are off by default. This switches them on all the beta machines at once. From Windows, with the key of the
distro unlocked or its passphrase:

```powershell
.\script\beta-servers.ps1                  # shows them
.\script\beta-servers.ps1 -On -Only a, g   # battle and captain
.\script\beta-servers.ps1 -Off
```

Turned off, a server closes at the end of its round and stays off, also after a restart of Windows or a deployment.
`patch.ps1 -Beta` updates the servers that are off without starting them.

### Add a machine

The deployment installs everything else, including Bannerlord, so the machine only needs Windows 11 or Windows Server and
SSH. Copy `script/setup-game-server.ps1` to it and run it in PowerShell as an administrator:

```powershell
powershell -ExecutionPolicy Bypass -File .\setup-game-server.ps1
```

It asks for the SSH public key of the WSL distro, shown by `cat ~/.ssh/*.pub`. It installs the SSH server, creates the
`ansible` user and only allows SSH keys. Then connect to the machine from the distro once to accept its host key.

If scripts already run servers on the ports of the new ones, the first deployment stops these scripts, then replaces their
servers. It can't wait for the end of their rounds. Their old installation isn't used any more and can be deleted.

Then add the machine to `gameservers_win` in `inventories/<environment>/hosts`, and its servers in
`inventories/<environment>/host_vars/<host>.yml`. The website gets the game mode of a server from the last letter of its
instance, so `a` is always battle, `b` conquest, `c` duel or training ground, `e` DTV, `f` team deathmatch and `g`
captain. The
configurations are in `roles/crpg-game-server-linux/templates`, one for each `game_type`.

A machine can have both production and beta servers: they use separate folders, names and ports.

Ansible officially supports Windows over SSH from version 2.18. The one of Ubuntu 24.04 is older, a newer one is in
`ppa:ansible/ansible`.

### Token of the servers

Bannerlord needs a token to list a server. It belongs to a Bannerlord account and expires, so it has to be replaced from
time to time:

1. In the multiplayer lobby of the game, open the console with `ALT` + `~` and type `customserver.gettoken`. The token is
   saved in `Documents\Mount and Blade II Bannerlord\Tokens\DedicatedCustomServerAuthToken.txt`
2. Encrypt it, with `secret-beta` instead of `secret` for beta:
   `ansible-vault encrypt_string --vault-password-file ./secret --stdin-name bannerlord_token < <path of the token>`
3. Put the result in `inventories/<environment>/group_vars/gameservers_win.yml`
4. Deploy with `--tags crpg-game-server-update`, then restart the servers with `crpg_restart`

## Encrypt/Decrypt secret

`ansible-vault encrypt_string --vault-password-file ./secret`

`ANSIBLE_CONFIG=./ansible.cfg ansible all -m debug -a 'var=my_secret'`
