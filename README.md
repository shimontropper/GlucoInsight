# GlucoInsight

An educational diabetes care analytics platform: FHIR data ingestion, population statistics, a readmission risk model served from .NET, real-time glucose alerts, and an AI assistant with evaluations.

> **Disclaimer:** This project is for learning and demonstration only. It uses **synthetic or public de-identified data only** and is **not a medical device or clinical tool**. Do not use it for diagnosis, treatment or any clinical decision.

## Status

Work in progress. Progress, design and UML diagrams for every feature and PBI are in [docs/](docs/README.md).

## Stack

- .NET 10, ASP.NET Core minimal APIs, .NET Aspire, EF Core + PostgreSQL, Firely SDK (FHIR R4), ONNX Runtime, OpenTelemetry
- Python 3 in `analysis/`: pandas, scikit-learn, statsmodels, lifelines, pytest, ruff
- Azure (Container Apps, Key Vault), GitHub Actions, Bicep

## Repository layout

```
src/        .NET projects (AppHost, ServiceDefaults, Api, Ingestion, Domain, Infrastructure)
tests/      .NET test projects
analysis/   Python statistics and ML code, notebooks and tests
docs/       Documentation, ADRs, figures
tools/      Helper tools and scripts (data generation, loaders)
data/       Local data (raw data is git-ignored)
```

## Getting started

### .NET

```powershell
dotnet build
dotnet test
```

### Run the whole system (Aspire)

Prerequisites: .NET 10 SDK and Docker Desktop (running).

```powershell
dotnet run --project src/GlucoInsight.AppHost
```

This one command starts:

| Resource | What it is | Where |
|---|---|---|
| `postgres` | PostgreSQL 18 with databases `glucoinsight` (analytics) and `hapi` (FHIR storage); data kept in the Docker volume `glucoinsight-postgres-data` | port chosen by Aspire (see dashboard) |
| `fhir` | HAPI FHIR server (R4), `hapiproject/hapi:v8.12.0-2`, stored in PostgreSQL | http://localhost:8090/fhir |
| `api` | GlucoInsight API | see dashboard |
| `ingestion` | FHIR → analytics worker | — |

- **Dashboard:** the console prints a line like `Dashboard: https://localhost:17298/login?t=...`. Open that exact link (the token logs you in).
- **FHIR server:** `GET http://localhost:8090/fhir/metadata` returns a `CapabilityStatement` with `fhirVersion` `4.0.1`.
- **Be patient on start:** HAPI FHIR is a large Java app. The **first** start takes about **2.5 minutes** (it creates its database tables); later starts take about **1.5 minutes**. Until then the dashboard shows `fhir` as *Unhealthy* / starting and `ingestion` as *Waiting* — that is expected.
- **HTTPS:** use the default launch profile (as above). The `http` profile (`--launch-profile http`) fails unless you set `ASPIRE_ALLOW_UNSECURED_TRANSPORT=true`. If the browser warns about the certificate, run `dotnet dev-certs https --trust` once.
- **Stop** with `Ctrl+C`; Aspire removes the containers, the data volume stays. If the AppHost is killed hard, old `fhir-*` / `postgres-*` containers can be left behind; remove them with `docker rm -f <name>`.
- **Reset all data:** stop the AppHost, then `docker volume rm glucoinsight-postgres-data`.

### Load synthetic patients (Synthea)

Prerequisites: Java 17+ and the system running (see above). All data is **synthetic**.

```powershell
# 1. Generate patients with type 2 diabetes (downloads Synthea v4.0.0 once, ~200 MB)
.\tools\synthea\Generate-Cohort.ps1

# 2. Load them into the FHIR server and print counts
dotnet run --project tools/FhirLoader -- --input data/synthea/dev/fhir
```

- Output goes to `data/synthea/<name>/fhir` (git-ignored). Same parameters + same seed = same patients.
- Loading is safe to repeat: patients are written with `PUT`, so a second run updates instead of duplicating.
- Size and time (measured): ~3 MB of FHIR JSON per patient; 100 kept patients take ~6 min to generate and ~20 min to load. See [PBI-03](docs/pbi/PBI-03-synthetic-cohort.md) before generating thousands.
- Example queries: [docs/fhir-queries.http](docs/fhir-queries.http).

### Python

```powershell
cd analysis
py -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r requirements-dev.txt
pytest
ruff check .
```

## License

MIT. See [LICENSE](LICENSE).
