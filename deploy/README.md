# Deployment

## Requirements

- Linux or Windows with [WSL](https://docs.microsoft.com/en-us/windows/wsl/install-win10)
- [ansible](https://docs.ansible.com/ansible/latest/installation_guide/intro_installation.html)
- [dotnet](https://dotnet.microsoft.com/download)
- [node.js](https://nodejs.org)
- OPT: `pip install datadog pyyaml packaging`

## Run

- upload your SSH public key to all hosts
- `ansible-galaxy install -r requirements.yml`
- `ANSIBLE_CONFIG=./ansible.cfg ansible-playbook playbook.yml`

This deploys the checked out code to production (c-rpg.eu). To deploy it to beta (namidaka.fr) instead:

`ANSIBLE_CONFIG=./ansible.cfg ANSIBLE_VAULT_PASSWORD_FILE=secret-beta ansible-playbook -i inventories/beta playbook.yml`

This leaves the mod out. Add `-e crpg_publish_mod=true` to also publish it for the Beta checkbox of the launcher. It never
goes to the Steam Workshop.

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
