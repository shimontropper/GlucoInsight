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
