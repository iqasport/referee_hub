#!/bin/sh
# Lightsail/cloud-init may invoke user data through /bin/sh even when a Bash
# shebang is present. Re-exec under Bash before parsing the Bash-specific body.
if [ -z "${BASH_VERSION:-}" ]; then
  exec /bin/bash "$0" "$@"
fi

set -Eeuo pipefail

# Lightsail Ubuntu 24.04 LTS user data bootstrap for the Coolify host.
# Create the Cloudflare Tunnel and configure its token after the instance starts.

if [[ "${EUID}" -ne 0 ]]; then
  echo "Run this script as root (Lightsail user data does this automatically)." >&2
  exit 1
fi

if [[ ! -r /etc/os-release ]]; then
  echo "Cannot identify operating system: /etc/os-release is missing." >&2
  exit 1
fi

# shellcheck disable=SC1091
source /etc/os-release
if [[ "${ID:-}" != "ubuntu" || "${VERSION_ID:-}" != "24.04" ]]; then
  echo "This bootstrap is intended for Ubuntu 24.04 LTS; found ${PRETTY_NAME:-unknown}." >&2
  exit 1
fi

export DEBIAN_FRONTEND=noninteractive
apt-get update
apt-get install --yes ca-certificates curl

# Install Docker Engine and the Compose plugin from Docker's official APT repo.
install -m 0755 -d /etc/apt/keyrings
curl --fail --silent --show-error --location \
  https://download.docker.com/linux/ubuntu/gpg \
  --output /etc/apt/keyrings/docker.asc
chmod a+r /etc/apt/keyrings/docker.asc

source /etc/os-release
ubuntu_codename="${UBUNTU_CODENAME:-${VERSION_CODENAME}}"
printf 'deb [arch=%s signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu %s stable\n' \
  "$(dpkg --print-architecture)" "${ubuntu_codename}" \
  > /etc/apt/sources.list.d/docker.list

# Install cloudflared from Cloudflare's official APT repo.
install -m 0755 -d /usr/share/keyrings
curl --fail --silent --show-error --location \
  https://pkg.cloudflare.com/cloudflare-main.gpg \
  --output /usr/share/keyrings/cloudflare-main.gpg
chmod a+r /usr/share/keyrings/cloudflare-main.gpg
printf 'deb [signed-by=/usr/share/keyrings/cloudflare-main.gpg] https://pkg.cloudflare.com/cloudflared any main\n' \
  > /etc/apt/sources.list.d/cloudflared.list

apt-get update
apt-get install --yes docker-ce docker-ce-cli containerd.io \
  docker-buildx-plugin docker-compose-plugin cloudflared
systemctl enable --now docker

# Coolify's official installer runs as root and detects the existing Docker Engine.
curl --fail --silent --show-error --location \
  https://cdn.coollabs.io/coolify/install.sh \
  --output /root/coolify-install.sh
bash /root/coolify-install.sh

echo "Bootstrap complete. Finish Coolify's first-run setup over SSH." 
echo "cloudflared is installed but not connected; configure its tunnel after creating it in Cloudflare."
