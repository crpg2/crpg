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

The settings of each environment are in `inventories`, what they have in common is in `group_vars`. Each one has its own
vault password: `secret` for production and `secret-beta` for beta.

## Encrypt/Decrypt secret

`ansible-vault encrypt_string --vault-password-file ./secret`

`ANSIBLE_CONFIG=./ansible.cfg ansible all -m debug -a 'var=my_secret'`
