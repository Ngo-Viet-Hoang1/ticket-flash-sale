---
name: benchmark-discipline
description: >-
  Enforce scientific benchmark isolation, realistic full-schema PostgreSQL sizing,
  true multi-node EC2 Equal-Budget allocation, centralized observability, and
  zero-waste local dry-run parity across Stage 2–5 performance and microservice tasks.
---

# Benchmark & Multi-Node Cloud Discipline (Stages 2–5)

Follow these rules whenever designing, implementing, or modifying observability, k6 load tests, seed volumes, Dockerfiles, EC2 infrastructure, or Microservice extraction experiments.

## 1. Scientific Isolation & Measurement Validity

- **Single-Variable Ablation:** Isolate one variable per benchmark step (e.g., keep `Booking:EnablePreTransactionFastFail = false` for both `V0 PessimisticLock` and `V1a AtomicCas`, then toggle `true` in `V1b`; never change concurrency strategy and fast-fail gating in the same comparison).
- **Zero-Noise Tracing:** Set `Observability:Tracing:SamplingRatio = 0.0` during all timed benchmark runs (keep 100% Prometheus metrics) and run one short separate `0.1`/`1.0` run purely to capture Jaeger trace screenshots.
- **Open-Model k6 Rigor:** Use Open Model executors (`constant-arrival-rate`, `ramping-arrival-rate`) for `N/H/S` with strict `dropped_iterations == 0` and `EC2-LoadGen CPU < 75%`. Pre-mint stateless HS256 JWTs in `setup()` — never call `/auth/login` in the hot loop.
- **Clean State Between Runs:** Run warm-up (JIT + pool) before timing, execute 3 runs per configuration and report the **Median**, reset only active `OnSale` rows (`status <> 'Available'`) + run `VACUUM ANALYZE`, and execute the fail-hard SQL Correctness Oracle immediately after each run.
- **No C# Index Toggles:** Never add application flags to enable/disable database indexes. Prove scan bottlenecks with `EXPLAIN (ANALYZE, BUFFERS)` on the full-scale dataset first, then add migrations in `V1b`.

## 2. Realistic Data & Verified Hardware Parity

- **Exceed `shared_buffers`:** Scale the full benchmark dataset (`SEED_SCALE=FULL`) across all module tables so working data + indexes exceed PostgreSQL `shared_buffers` (25% DB RAM), while keeping the exact 40 standard stadium block names (`EventsDataSeeder`) across both `Dev` and `Benchmark` profiles (for 100% FE SVG map parity) and providing a scaled `SEED_SCALE=SMALL` profile for fast local dry-runs.
- **Verified Cloud Sizing:** Use non-burstable `c6i` (`1:2` vCPU:RAM) for API/LoadGen and `m6i` (`1:4` vCPU:RAM) for PostgreSQL + `gp3` EBS. Always check real provider size steps (`large`, `xlarge`, `2xlarge`, `4xlarge`) rather than guessing tiers or RAM ratios.
- **Simple `.env` Config:** Pass runtime and environment settings through `.env` (`env_file`) + tracked `.env.ec2.example`; avoid Secrets Manager / KMS boilerplate unless explicitly requested.

## 3. True Multi-Node Microservices & Centralized Observability

- **Monorepo First:** When extracting Microservices (`exp/microservices`), stay in the single Git repository using thin service host projects and separate Docker images — never split into multiple Git repos.
- **1 EC2 = 1 Service or DB:** Under Equal Resource Budget comparisons, deploy each microservice and each database on its own EC2 instance and dedicated EBS volume (never pack multiple microservices or DBs onto one shared EC2 via multi-container Compose, which hides VPC network hops and causes noisy-neighbor EBS IOPS contention).
- **Single Pane of Glass (`EC2-Obs`):** Aggregate all EC2 nodes into one centralized Prometheus + Grafana (`$service`, `$db` variables) + Jaeger instance using `node_exporter`, `postgres_exporter`, and `K6_PROMETHEUS_RW_SERVER_URL` (`cAdvisor` is unnecessary when each service owns its EC2 host).
- **Edge Gateway & Auth:** Use Microsoft YARP as the thin L7 API Gateway + Load Balancer (keep shared JWT validation + forwarded `Authorization` header), and defer Horizontal Independent Scaling to Future Work unless explicitly approved.

## 4. Zero-Waste Local-to-EC2 Protocol

1. Test the exact production `backend/Dockerfile` locally (`ASPNETCORE_ENVIRONMENT=Benchmark`, `.env`), never `dotnet run` alone.
2. Require a 100% green local full-stack dry-run (`SEED_SCALE=SMALL`, k6 `SMOKE` pushing Prometheus Remote Write, all 3 Grafana dashboards + Jaeger + SQL Oracle = `0`) before launching any EC2 instances.
3. Deploy immutable GHCR `IMAGE_DIGEST` images via `bootstrap-node.sh` (`sysctl`, `ulimit -n 250000`) and pass `scripts/preflight-check.sh` before starting timed runs.
4. Stop EC2 instances immediately after sessions (preserving EBS datasets) and enforce AWS Budgets Alerts.
