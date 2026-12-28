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
ANSIBLE_CONFIG=./ansible.cfg ansible all -b -m ping
ANSIBLE_CONFIG=./ansible.cfg ANSIBLE_VAULT_PASSWORD_FILE=secret-beta ansible -i inventories/beta all -b -m ping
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
pass its socket:

```powershell
$env:SSH_AUTH_SOCK = "/home/<user>/.ssh/agent.sock"
$env:WSLENV = "SSH_AUTH_SOCK"
.\script\patch.ps1 -Beta
```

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
`--skip-tags crpg-launcher`. The Steam Workshop upload runs last. To retry it alone, use `--tags crpg-workshop`.

Publishing the mod needs `MB_CLIENT_PATH` and `MB_SERVER_PATH`, as WSL paths (`/mnt/c/...`), and a clone rather than a
git worktree, that git can't read from WSL.

The asset packages, maps and `ModuleSounds` missing from the cRPG folders of the client and server are taken from
c-rpg.eu, i.e. the last patch. The ones already there are deployed as they are, so delete the outdated ones first. To
remove some from the mod, delete them and add them to `data/removed-assets.txt`.

The maps of the client replace the ones of the server, so change them in the client folder only.

The settings of each environment are in `inventories`, what they have in common is in `group_vars`. Each one has its own
vault password: `secret` for production and `secret-beta` for beta.

## Encrypt/Decrypt secret

`ansible-vault encrypt_string --vault-password-file ./secret`

`ANSIBLE_CONFIG=./ansible.cfg ansible all -m debug -a 'var=my_secret'`
