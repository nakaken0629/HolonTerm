#!/bin/sh
set -eu
ssh-keygen -A >/dev/null

# Install the shared throwaway key. Containers connect to each other with it too
home=/home/holo
install -d -m 700 -o holo -g holo "$home/.ssh"
install -m 600 -o holo -g holo /keys/id_ed25519 "$home/.ssh/id_ed25519"
install -m 600 -o holo -g holo /keys/id_ed25519.pub "$home/.ssh/authorized_keys"
# Host keys change on every rebuild, so do not verify them (a setting for this test environment only)
printf 'Host container-*\n  StrictHostKeyChecking no\n  UserKnownHostsFile /dev/null\n  LogLevel ERROR\n' > "$home/.ssh/config"
chown holo:holo "$home/.ssh/config"

exec /usr/sbin/sshd -D -e
