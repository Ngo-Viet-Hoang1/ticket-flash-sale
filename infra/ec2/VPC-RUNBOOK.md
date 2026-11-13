# TicketFlashSale — 4-Node EC2 Equal-Budget Benchmark Runbook

## 1. Equal-Budget 4-Node Topology (`ap-southeast-1a`)

All nodes run Ubuntu 24.04 LTS in the same VPC subnet / placement AZ (`ap-southeast-1a`) to minimize network RTT jitter.

| Node | Instance Type | Pricing | vCPU / RAM | Storage | Role |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **EC2-API** | `c6i.2xlarge` | On-Demand / Spot | 8 vCPU / 16 GiB | 30 GB gp3 | `TicketFlashSale.API` + `node_exporter` |
| **EC2-DB** | `m6i.xlarge` | On-Demand | 4 vCPU / 16 GiB | 80 GB gp3 (3000 IOPS) | PostgreSQL 17 + `postgres_exporter` + `node_exporter` |
| **EC2-Obs** | `m6i.large` | Spot | 2 vCPU / 8 GiB | 40 GB gp3 | Prometheus (remote-write) + Grafana + `node_exporter` |
| **EC2-LoadGen** | `c6i.2xlarge` | Spot | 8 vCPU / 16 GiB | 20 GB gp3 | `k6` + `node_exporter` (must stay `< 75%` CPU) |

---

## 2. Security Group Matrix (No `0.0.0.0/0` Exposure)

Use VPC Security Group references (`sg-*`) or the VPC CIDR (`10.0.0.0/16`) only. **Never open `5432`, `8080`, `9090`, `3001`, `9100`, or `9187` to `0.0.0.0/0`.**

| Target SG | Inbound Port | Source | Purpose |
| :--- | :--- | :--- | :--- |
| `sg-db` | `5432` | `sg-api`, `sg-loadgen` (during `psql` seed only) | PostgreSQL 17 |
| `sg-db` | `9187`, `9100` | `sg-obs` | `postgres_exporter`, `node_exporter` |
| `sg-api` | `8080` | `sg-loadgen`, `sg-obs` | Benchmark HTTP API & `/metrics` |
| `sg-api` | `9100` | `sg-obs` | `node_exporter` |
| `sg-obs` | `9090` | `sg-loadgen` | k6 Prometheus remote-write (`POST /api/v1/write`) |
| `sg-obs` | `9100` | `sg-obs` | `node_exporter` (localhost scrape) |
| `sg-loadgen` | `9100` | `sg-obs` | `node_exporter` |
| All SGs | `22` (optional) | Operator IP `/32` only (or prefer **AWS SSM Session Manager** with zero inbound SSH) | Admin / Port-Forward |

> Grafana on `EC2-Obs` binds strictly to `127.0.0.1:3001` and is accessed only via tunnel.

---

## 3. Bootstrap & Launch Order

Clone the repository and **first** copy `infra/ec2/.env.ec2.example` to `infra/ec2/.env` on each node, filling in the 4 private VPC IPs and secrets (`bootstrap-node.sh --role obs` validates these IPs before rendering `prometheus.ec2.yml`).

### Step 1 — Bootstrap Every Node
```bash
# On EC2-DB:
bash infra/ec2/bootstrap-node.sh --role db

# On EC2-API:
bash infra/ec2/bootstrap-node.sh --role api

# On EC2-Obs (requires infra/ec2/.env with all 4 private IPs):
bash infra/ec2/bootstrap-node.sh --role obs

# On EC2-LoadGen:
bash infra/ec2/bootstrap-node.sh --role loadgen
```
*(After the very first bootstrap when Docker is newly installed, run `newgrp docker` or re-login once so `docker` works without `sudo`.)*

### Step 2 — Launch `EC2-DB`
```bash
cd infra/ec2
docker compose --env-file .env -f docker-compose.db.yml up -d
```
Verify `pg_isready` passes and `postgres_exporter` is listening on `:9187`.

### Step 3 — Launch `EC2-API` (Runs EF Core Migrations + Benchmark C# Seed)
```bash
cd infra/ec2
# If GHCR package is private: echo "$GHCR_PAT" | docker login ghcr.io -u <user> --password-stdin
docker compose --env-file .env -f docker-compose.api.yml pull
docker compose --env-file .env -f docker-compose.api.yml up -d
curl -fsS http://127.0.0.1:8080/healthz/ready
```
Wait until `/healthz/ready` returns `200 OK` (confirms all 4 schemas are migrated and Benchmark `OnSale` events are seeded).

### Step 4 — Run Full-Schema Historical SQL Seed (From `EC2-DB` or `EC2-LoadGen`)
```bash
export PGPASSWORD='<POSTGRES_PASSWORD>'
psql -h "$DB_PRIVATE_IP" -U postgres -d ticket_flash_sale_db \
  -v ON_ERROR_STOP=1 -v seed_scale=FULL \
  -f infra/ec2/seed-historical-volume.sql
```
*(Use `-v seed_scale=SMALL` for quick local/staging smoke tests.)*

### Step 5 — Launch `EC2-Obs`
Ensure `infra/observability/prometheus/prometheus.ec2.yml` was rendered by `bootstrap-node.sh --role obs`:
```bash
cd infra/ec2
docker compose --env-file .env -f docker-compose.obs.yml up -d
```

### Step 6 — Run Load Tests on `EC2-LoadGen`
```bash
cd infra/ec2
docker compose --env-file .env -f docker-compose.loadgen.yml up -d node_exporter
# Run k6 scenarios via profile `k6` (e.g. docker compose --env-file .env -f docker-compose.loadgen.yml run --rm k6 run ...)
```

---

## 4. Accessing Grafana Securely (Tunnel Only)

### Option A — AWS SSM Session Manager Port Forwarding (Recommended, No Port 22 Needed)
```bash
aws ssm start-session \
  --target <EC2_OBS_INSTANCE_ID> \
  --document-name AWS-StartPortForwardingSession \
  --parameters '{"portNumber":["3001"],"localPortNumber":["3001"]}'
```
Open `http://127.0.0.1:3001` locally.

### Option B — SSH Tunnel
```bash
ssh -N -L 3001:127.0.0.1:3001 ubuntu@<EC2_OBS_PUBLIC_IP>
```
Open `http://127.0.0.1:3001` locally.

---

## 5. Cost Protection & Teardown

1. **Stop Idle On-Demand Instances Immediately After Runs:**
   - Stop (do not terminate) `EC2-DB` and `EC2-API` between benchmark days so the ~6 GB seeded PostgreSQL EBS volume (`/var/lib/tfs-postgres` on `80 GB gp3`) is preserved without compute charges (`~$0.27/day` EBS only).
   - Terminate Spot nodes (`EC2-Obs`, `EC2-LoadGen`) when idle, or stop them if you want to retain Prometheus TSDB (`obs_prom_data`).
2. **AWS Budgets Alerts:**
   - Configure monthly AWS Budget email alerts at **\$25** (50% warning), **\$50** (soft cap), and **\$80** (hard stop notification).
3. **Pre-Run Hygiene:**
   - Reset `OnSale` event inventories via `POST http://$API_PRIVATE_IP:8080/api/test/events/reset-all-inventory` between strategy runs (`PessimisticLock` vs `AtomicCas` vs `FastFail`).
