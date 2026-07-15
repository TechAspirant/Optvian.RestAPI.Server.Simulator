# Optvian REST API Server Simulator

A single-file, self-contained REST API that generates **realistic, always-fresh
Industrial + Shop-floor automation telemetry** — OEE, production and alarm data —
for building and demoing dashboards without a real PLC/SCADA/MES connection.

- Every request returns **different, logically-consistent values** (simulate real-time).
- Date/time is **always the current clock**; historic ranges are `now − 24h`, `now − 7d`, etc.
- Data is coherent: OEE = Availability × Performance × Quality, good = actual − NG, alarms scale with downtime.
- Ships as **one executable** for Ubuntu — no runtime install required.

## Build the Ubuntu single-file exe

From Windows (PowerShell) or Ubuntu (bash) with the .NET 8 SDK installed:

```bash
./build-linux.sh          # bash
# or
powershell ./build-linux.ps1   # Windows
```

Output: `publish/linux-x64/optvian-simulator` (≈48 MB, self-contained).

Copy that single file to Ubuntu and run:

```bash
chmod +x optvian-simulator
./optvian-simulator --port 8080
```

No `dotnet` runtime, no ICU, no extra files needed (globalization-invariant, self-extracting).

## Run for local development

```bash
dotnet run --port 8080
```

## Configuration

| Setting | How | Default |
|---------|-----|---------|
| Port    | `--port 9000`, or `PORT=9000` env var | `8080` |
| Bind    | Always `0.0.0.0` (all interfaces) | — |

## Endpoints

Interactive docs (Swagger UI) at `http://<host>:<port>/swagger`.

| Method & path | Returns |
|---|---|
| `GET /api/oee`                 | Plant OEE summary + Available/Operating/Down time |
| `GET /api/oee/machines`        | Per-machine OEE (bar chart) |
| `GET /api/oee/trend`           | Historic OEE time series |
| `GET /api/production`          | Line production report header (actual/good/NG cans, recipe) |
| `GET /api/production/machines` | Per-machine can production + total/accept/reject |
| `GET /api/production/trend`    | Historic production time series |
| `GET /api/alarms`              | Alarm priority breakdown (high/medium/low/total) |
| `GET /api/alarms/machines`     | Per-machine alarms, most-frequent alarm, downtime |
| `GET /api/machines`            | Static machine roster |
| `GET /health`                  | Liveness + server time |

### Machine-monitoring dashboard

Per-machine view (running orders, shift, OEE gauges, output trends). All accept
`?machine=<id>` (default `MCN0001`); trend cards accept `?count=<n>`.

| Method & path | Card |
|---|---|
| `GET /api/monitor/orders`          | Running orders (OK pcs vs target + progress) |
| `GET /api/monitor/shift`           | Shift (start, elapsed, operators, OK/NOK, NOK%) |
| `GET /api/monitor/characteristics` | Shift characteristics — OEE / EA / PE / QR gauges |
| `GET /api/monitor/performance`     | Machine performance — Target/Total/OK/NOK per hour (`?range=`) |
| `GET /api/monitor/output/hourly`   | OK per hour (`?count`, default 24) |
| `GET /api/monitor/output/daily`    | OK per day (`?count`, default 7) |
| `GET /api/monitor/output/weekly`   | OK per week — KW labels (`?count`, default 15) |

### CNC / spindle-utilization dashboard

| Method & path | Card |
|---|---|
| `GET /api/cnc/spindle-utilization`       | Overall spindle utilization % gauge |
| `GET /api/cnc/spindle-utilization/trend` | Spindle utilization trend (Jan–Dec) |
| `GET /api/cnc/downtime`                  | Downtime donut — Runtime / Downtime / Shift Change |
| `GET /api/cnc/machines`                  | Machine-wise spindle utilization (sorted) |
| `GET /api/cnc/money-makers`              | Top-N by utilization (`?top`, default 5) |
| `GET /api/cnc/money-drainers`            | Bottom-N by utilization (`?bottom`, default 5) |
| `GET /api/cnc/production`                | Planned/Produced/Accepted/Rejected KPIs + per-machine bars |
| `GET /api/cnc/utilization/pie`           | Small V1/H1/C1/D1 utilization pie |

### `?range=` (real-time vs historic)

All data endpoints accept a `range` query parameter:

| Value | Window | Notes |
|-------|--------|-------|
| `live` (default) | last 8h | current-shift snapshot |
| `1h` / `8h` | last N hours | |
| `24h` / `1d` | last 24 hours | trend = hourly points |
| `7d` / `1w` | last 7 days | trend = 6-hourly points |
| `48h`, `3d`, … | custom `Nh` / `Nd` | |

Examples:

```bash
curl http://localhost:8080/api/oee
curl http://localhost:8080/api/oee/machines?range=24h
curl "http://localhost:8080/api/production/trend?range=7d"
curl http://localhost:8080/api/alarms?range=8h
```

## Notes

- CORS is open (`*`) so browser dashboards can call it directly.
- OEE / Availability / Performance / Quality are returned as **percentages** (e.g. `81.6`).
- Times in `timeSummary` are in **minutes**; alarm downtime is in **hours**.
