#!/usr/bin/env bash
# Runs a playbook of this clone. patch.ps1 calls it with the paths in the environment, and any other argument goes to
# ansible-playbook.
set -euo pipefail

target=$1
playbook=$2
shift 2

cd "$(dirname "$0")/.."

# Not in git, so they come from the Windows checkout.
mkdir -p src/WebUI/public/items
rsync -a --delete "$CRPG_REPO_PATH/src/WebUI/public/items/" src/WebUI/public/items/
launcher=src/Launcher/bin/Release/net10.0-windows/win-x64/publish/Launcher.exe
if [ -f "$CRPG_REPO_PATH/$launcher" ]; then
  mkdir -p "$(dirname "$launcher")"
  cp "$CRPG_REPO_PATH/$launcher" "$launcher"
fi

export SSH_AUTH_SOCK="${SSH_AUTH_SOCK:-$HOME/.ssh/agent.sock}"
if [ "$playbook" = playbook.yml ] && ! ssh-add -l > /dev/null 2>&1; then
  eval "$(ssh-agent -s)" > /dev/null
  trap 'ssh-agent -k > /dev/null' EXIT
  ssh-add
fi

# The default congestion control slows down at each lost packet, which makes the uploads two to four times slower. This one is
# kept until WSL restarts.
enable_bbr="modprobe tcp_bbr && sysctl -qw net.ipv4.tcp_congestion_control=bbr"
sudo -n sh -c "$enable_bbr" 2> /dev/null || true
if [ "$(cat /proc/sys/net/ipv4/tcp_congestion_control)" != bbr ]; then
  echo "The uploads will be slower. To speed them up until WSL restarts, run: sudo sh -c '$enable_bbr'"
fi

export ANSIBLE_CONFIG=./ansible.cfg
export ANSIBLE_VAULT_PASSWORD_FILE="$CRPG_REPO_PATH/deploy/secret"
if [ "$target" = beta ]; then
  ANSIBLE_VAULT_PASSWORD_FILE+=-beta
fi

cd deploy
ansible-playbook -i "inventories/$target" "$playbook" "$@"
