#!/usr/bin/env bash
set -euo pipefail

ROLE=""
while [[ $# -gt 0 ]]; do
  case "$1" in
    --role) ROLE="${2:-}"; shift 2 ;;
    *) echo "Usage: $0 --role <api|db|obs|loadgen>" >&2; exit 1 ;;
  esac
done

case "$ROLE" in
  api|db|obs|loadgen) ;;
  *) echo "Invalid --role. Expected: api, db, obs, loadgen" >&2; exit 1 ;;
esac

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
ENV_FILE="$SCRIPT_DIR/.env"

if [[ -f "$ENV_FILE" ]]; then
  set -a
  # shellcheck disable=SC1090
  source "$ENV_FILE"
  set +a
fi

if ! command -v curl >/dev/null 2>&1 || ! command -v jq >/dev/null 2>&1 || ! command -v envsubst >/dev/null 2>&1 || ! command -v psql >/dev/null 2>&1; then
  echo "[bootstrap] Installing base utilities..."
  sudo apt-get update
  sudo apt-get install -y --no-install-recommends ca-certificates curl gnupg jq gettext-base postgresql-client
fi

DOCKER_JUST_INSTALLED=0
if ! command -v docker >/dev/null 2>&1; then
  echo "[bootstrap] Installing Docker Engine & Compose plugin..."
  sudo install -m 0755 -d /etc/apt/keyrings
  curl -fsSL https://download.docker.com/linux/ubuntu/gpg | sudo gpg --dearmor -o /etc/apt/keyrings/docker.gpg
  sudo chmod a+r /etc/apt/keyrings/docker.gpg
  # shellcheck disable=SC1091
  . /etc/os-release
  echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.gpg] https://download.docker.com/linux/ubuntu ${VERSION_CODENAME} stable" \
    | sudo tee /etc/apt/sources.list.d/docker.list >/dev/null
  sudo apt-get update
  sudo apt-get install -y --no-install-recommends docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
  DOCKER_JUST_INSTALLED=1
fi

[[ -n "${SUDO_USER:-}" ]] && sudo usermod -aG docker "$SUDO_USER" || true
[[ -z "${SUDO_USER:-}" && "$(id -u)" -ne 0 ]] && sudo usermod -aG docker "$USER" || true

if [[ "$ROLE" == "loadgen" ]] && ! command -v k6 >/dev/null 2>&1; then
  echo "[bootstrap] Installing k6 via official HTTPS repository..."
  sudo install -m 0755 -d /usr/share/keyrings
  curl -fsSL https://dl.k6.io/key.gpg | sudo gpg --dearmor -o /usr/share/keyrings/k6-archive-keyring.gpg
  sudo chmod a+r /usr/share/keyrings/k6-archive-keyring.gpg
  echo "deb [signed-by=/usr/share/keyrings/k6-archive-keyring.gpg] https://dl.k6.io/deb stable main" \
    | sudo tee /etc/apt/sources.list.d/k6.list >/dev/null
  sudo apt-get update
  sudo apt-get install -y k6
fi

echo "[bootstrap] Applying kernel & nofile limits for role: $ROLE..."
{
  echo "net.ipv4.ip_local_port_range = 1024 65535"
  echo "net.ipv4.tcp_tw_reuse = 1"
  echo "net.core.somaxconn = 65535"
  echo "net.core.netdev_max_backlog = 65535"
  echo "fs.file-max = 500000"
  [[ "$ROLE" == "db" ]] && echo "vm.swappiness = 1"
} | sudo tee /etc/sysctl.d/99-tfs-benchmark.conf >/dev/null
sudo sysctl --system

sudo tee /etc/security/limits.d/99-tfs-benchmark.conf >/dev/null <<'EOF'
* soft nofile 250000
* hard nofile 250000
root soft nofile 250000
root hard nofile 250000
EOF

if [[ "$ROLE" == "db" ]]; then
  PG_DIR="${PG_DATA_DIR:-/var/lib/tfs-postgres}"
  sudo mkdir -p "$PG_DIR"
  sudo chmod 700 "$PG_DIR"
fi

if [[ "$ROLE" == "obs" ]]; then
  if [[ ! -f "$ENV_FILE" ]]; then
    echo "ERROR: Missing $ENV_FILE. Copy infra/ec2/.env.ec2.example to infra/ec2/.env and fill in the 4 private VPC IPs first." >&2
    exit 1
  fi

  for var in API_PRIVATE_IP DB_PRIVATE_IP LOADGEN_PRIVATE_IP OBS_PRIVATE_IP; do
    if [[ -z "${!var:-}" ]]; then
      echo "ERROR: Required variable '$var' is empty in $ENV_FILE." >&2
      exit 1
    fi
  done

  envsubst '${API_PRIVATE_IP} ${DB_PRIVATE_IP} ${LOADGEN_PRIVATE_IP} ${OBS_PRIVATE_IP}' \
    < "$REPO_ROOT/infra/observability/prometheus/prometheus.ec2.yml.tmpl" \
    > "$REPO_ROOT/infra/observability/prometheus/prometheus.ec2.yml"
  echo "[bootstrap] Rendered infra/observability/prometheus/prometheus.ec2.yml."
fi

echo "[bootstrap] Done ($ROLE)."
if [[ ! -f "$ENV_FILE" ]]; then
  echo "[next] Create env file: cp infra/ec2/.env.ec2.example infra/ec2/.env  (and fill in VPC IPs & secrets)"
fi
if [[ "$DOCKER_JUST_INSTALLED" -eq 1 ]]; then
  echo "[next] Activate docker group: newgrp docker  (or log out and back in)"
fi
echo "[next] Start node services: cd infra/ec2 && docker compose --env-file .env -f docker-compose.${ROLE}.yml up -d"
