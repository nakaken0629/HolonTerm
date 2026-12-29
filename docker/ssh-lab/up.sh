#!/bin/sh
# Create a throwaway key and ssh config, then start the five containers
set -eu
cd "$(dirname "$0")"
mkdir -p keys
[ -f keys/id_ed25519 ] || ssh-keygen -q -t ed25519 -N '' -C holonterm-ssh-lab -f keys/id_ed25519

{
  for n in 1 2 3 4 5; do
    printf 'Host container-%s\n  Port 220%s\n' $n $n
  done
  printf 'Host container-*\n  HostName 127.0.0.1\n  User holo\n  IdentityFile "%s/keys/id_ed25519"\n  IdentitiesOnly yes\n' "$PWD"
  printf '  StrictHostKeyChecking no\n  UserKnownHostsFile /dev/null\n  LogLevel ERROR\n'
} > ssh_config

docker compose up -d --build "$@"
echo "Connect: ssh -F '$PWD/ssh_config' container-1"
