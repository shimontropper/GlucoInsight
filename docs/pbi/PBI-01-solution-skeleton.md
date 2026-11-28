# PBI-01: Solution skeleton and repository

| | |
|---|---|
| **Feature** | [F0 — Repository and dev environment](../features/F0-repository-and-dev-environment.md) |
| **Status** | Done — committed `2a43033`, pushed to [GitHub](https://github.com/shimontropper/GlucoInsight) |
| **Week** | 3 |
| **Estimate / actual** | 1.5h / ~1.5h (plus .NET SDK install) |
| **Branch** | `main` (first commit of the repo) |

## 1. Summary

This PBI creates the empty-but-runnable shape of GlucoInsight: a git repository, a .NET 10 solution with an Aspire orchestrator, an API, a background worker, domain and infrastructure libraries, test projects, and a Python workspace for statistics. It also sets the **rules** (build settings, code style, `CLAUDE.md`) that every later PBI follows. Nothing medical happens yet; the value is that every future feature has a correct place to live, and quality checks run from day one.

**User story:** As the developer, I want a clean solution structure with conventions, so every later PBI has a home and Claude follows consistent rules.

## 2. Acceptance criteria

| Criterion | Result | Evidence |
|---|---|---|
| Repo with README (purpose + disclaimer), LICENSE, `.gitignore` (incl. `data/raw/`), `CLAUDE.md` | ✅ | Public repo: https://github.com/shimontropper/GlucoInsight |
| `dotnet build` passes | ✅ | 0 warnings, 0 errors (warnings are errors) |
| `dotnet test` passes | ✅ | 2 tests passed (`LoincCodesTests`, `ApiInfoEndpointTests`) |
| Python env installs; `pytest` and `ruff` run | ✅ | 8 tests passed; `ruff check .` → "All checks passed!" |

## 3. Concepts explained

**.NET Aspire (AppHost).** A code-first orchestrator for local development. Instead of many terminals and docker commands, one project (`GlucoInsight.AppHost`) describes which services and containers make up the system, starts them together, wires connection strings, and shows logs, traces and health in a dashboard. In this PBI it starts the API and the worker; PBI-02 adds the FHIR server and PostgreSQL.

**ServiceDefaults.** A shared library every service calls once (`builder.AddServiceDefaults()`). It turns on OpenTelemetry (logs, metrics, traces), health-check endpoints (`/health`, `/alive`), service discovery and HTTP resilience (retries, timeouts). Writing it once means every service behaves the same way in production.

**Minimal APIs.** ASP.NET Core endpoints declared with `app.MapGet(...)` instead of controllers. Less ceremony; grouped by feature folder (`Features/Info/`).

**Worker service.** A `BackgroundService` hosted process with no HTTP surface, for long-running jobs. Here it will pull data from the FHIR server (PBI-05).

**ProblemDetails.** A standard JSON error format (RFC 9457). `AddProblemDetails()` + `UseExceptionHandler()` make all errors consistent and machine-readable.

**Warnings as errors + analyzers.** The build fails on any compiler or analyzer warning. It feels strict, but it stops small issues (nullability, naming, missing namespaces) from piling up, which matters in software that handles health data.

**WebApplicationFactory.** Runs the real API in memory for tests, with real routing and middleware but no network port. That's why `Program` is declared `public partial class`.

**Editable Python install.** `pip install -e .` makes the `glucoinsight` package importable from notebooks and tests while you edit its source.

## 4. Design

### 4.1 Component diagram — projects and dependencies

Arrows point from a project to what it depends on. Dashed parts are planned in later PBIs.

```mermaid
flowchart TB
    subgraph Orchestration
        AppHost["GlucoInsight.AppHost<br/>(Aspire orchestrator)"]
    end

    subgraph Services
        Api["GlucoInsight.Api<br/>(minimal API)"]
        Ingestion["GlucoInsight.Ingestion<br/>(worker service)"]
    end

    subgraph Libraries
        Defaults["GlucoInsight.ServiceDefaults<br/>(telemetry, health, resilience)"]
        Infra["GlucoInsight.Infrastructure<br/>(EF Core, clients)"]
        Domain["GlucoInsight.Domain<br/>(entities, codes)"]
    end

    subgraph Tests
        ApiTests["GlucoInsight.Api.Tests"]
        DomainTests["GlucoInsight.Domain.Tests"]
    end

    subgraph Planned["Planned (PBI-02)"]
        Fhir[("HAPI FHIR server")]
        Pg[("PostgreSQL")]
    end

    AppHost -->|runs| Api
    AppHost -->|runs| Ingestion
    AppHost -.->|PBI-02| Fhir
    AppHost -.->|PBI-02| Pg

    Api --> Defaults
    Api --> Infra
    Api --> Domain
    Ingestion --> Defaults
    Ingestion --> Infra
    Ingestion --> Domain
    Infra --> Domain

    ApiTests --> Api
    DomainTests --> Domain
```

**Rule:** dependencies point inward. `Domain` depends on nothing, so business logic can be tested without databases or HTTP.

### 4.2 Class diagram — types added in this PBI

```mermaid
classDiagram
    direction LR

    class Program {
        <<entry point, public partial>>
        +Main(args)
    }

    class ApiInfo {
        <<record>>
        +string Name
        +string Version
        +string Disclaimer
    }

    class BackgroundService {
        <<abstract, Microsoft.Extensions.Hosting>>
        #ExecuteAsync(CancellationToken) Task
    }

    class Worker {
        <<sealed partial>>
        -ILogger~Worker~ logger
        #ExecuteAsync(CancellationToken) Task
        -LogStarted(ILogger)$ void
    }

    class LoincCodes {
        <<static>>
        +string System$
        +string HbA1c$
        +string Glucose$
    }

    class ApiInfoEndpointTests {
        +Get_api_info_returns_name_and_disclaimer() Task
    }

    class LoincCodesTests {
        +HbA1c_code_matches_loinc() void
    }

    BackgroundService <|-- Worker
    Program ..> ApiInfo : GET /api/info returns
    ApiInfoEndpointTests ..> Program : WebApplicationFactory~Program~
    ApiInfoEndpointTests ..> ApiInfo : deserializes
    LoincCodesTests ..> LoincCodes : verifies
```

- `LoincCodes` holds the lab codes the platform analyzes: HbA1c `4548-4` and glucose `2339-0` (system `http://loinc.org`). They're used from PBI-03 on.
- `Worker` logs with a source-generated `[LoggerMessage]` method (fast, analyzer-friendly) and waits for shutdown. It's a placeholder for PBI-05.

### 4.3 Sequence diagram — the API integration test

What happens when `dotnet test` runs `ApiInfoEndpointTests`:

```mermaid
sequenceDiagram
    autonumber
    participant Test as ApiInfoEndpointTests
    participant Factory as WebApplicationFactory (of Program)
    participant Host as In-memory API host
    participant MW as Middleware pipeline
    participant Ep as GET /api/info endpoint

    Test->>Factory: CreateClient()
    Factory->>Host: Build and start Program (ServiceDefaults, OpenAPI, ProblemDetails)
    Factory-->>Test: HttpClient (no real network)
    Test->>Host: GET /api/info
    Host->>MW: ExceptionHandler → HttpsRedirection → Routing
    MW->>Ep: Invoke handler
    Ep-->>MW: ApiInfo { Name, Version, Disclaimer }
    MW-->>Test: 200 OK + JSON
    Test->>Test: Assert status 200, Name = "GlucoInsight", disclaimer present
```

### 4.4 Sequence diagram — starting the system with Aspire

```mermaid
sequenceDiagram
    autonumber
    actor Dev as Developer
    participant AppHost as AppHost
    participant Dash as Aspire dashboard
    participant Api as api
    participant Ing as ingestion

    Dev->>AppHost: dotnet run --project src/GlucoInsight.AppHost
    AppHost->>Dash: Start dashboard (logs, traces, metrics)
    AppHost->>Api: Start GlucoInsight.Api (AddDotnetProject)
    AppHost->>Ing: Start GlucoInsight.Ingestion (AddDotnetProject)
    Api-->>Dash: OpenTelemetry (OTLP)
    Ing-->>Dash: OpenTelemetry (OTLP): "Ingestion worker started"
    Dev->>Dash: Open browser, watch resources and health
```

*This flow is defined in code but hasn't been run yet; it will be verified in PBI-02.*

### 4.5 Activity diagram — the quality gate every change goes through

```mermaid
flowchart TD
    Start([Code change]) --> Build["dotnet build<br/>analyzers + code style"]
    Build -->|warning or error| Fix[Fix the issue] --> Build
    Build -->|clean| Test[dotnet test]
    Test -->|failure| Fix
    Test -->|pass| Py["pytest + ruff check"]
    Py -->|failure| Fix
    Py -->|pass| Doc["Write/update docs/pbi doc"]
    Doc --> Commit([Commit])
```

## 5. What was done

| Task | Files | Notes |
|---|---|---|
| Install tooling | — | .NET 10 SDK 10.0.404 via winget; Aspire templates via `dotnet new install` |
| 1.1 Repository files | `README.md`, `LICENSE`, `.gitignore`, `.gitattributes` | Disclaimer in README. `.gitignore` excludes build output, **raw/generated data, model binaries and secrets**. MIT licence under "GlucoInsight contributors" (replace with your name if you like) |
| 1.2 .NET solution | `GlucoInsight.slnx`, `src/*`, `tests/*` | 6 projects + 2 test projects; template samples removed; `/api/info` endpoint and placeholder worker added |
| 1.3 Build conventions | `Directory.Build.props`, `.editorconfig` | .NET 10, nullable, warnings as errors, `latest-recommended` analyzers, file-scoped namespaces, `_camelCase` fields |
| 1.4 Claude rules | `CLAUDE.md` | Layout, conventions, commands, workflow, documentation rules |
| 1.5 Python workspace | `analysis/pyproject.toml`, `requirements*.txt`, `glucoinsight/`, `tests/`, `notebooks/` | venv in `analysis/.venv` (git-ignored) |
| Docs | `docs/pbi/`, `docs/features/`, `docs/templates/`, `docs/adr/` | This document, feature doc, templates |

## 6. Decisions and trade-offs

| Decision | Alternatives considered | Why |
|---|---|---|
| Aspire for local orchestration | Docker Compose only | Code-first, built-in dashboard with telemetry, first-class .NET support. Docker Compose stays possible later for CI |
| `AddDotnetProject(name, path)` in AppHost | `AddProject<Projects.X>()` | The generic form is **obsolete in Aspire 17.0** (installed version) and the generated `Projects` types weren't available |
| Separate `Domain` and `Infrastructure` libraries | Single project | Keeps domain logic testable without databases; standard layering interviewers recognize |
| Warnings as errors from day one | Enable later | Much cheaper to start strict than to clean up hundreds of warnings later |
| `ApiInfo` in `Features/Info/` | Keep in `Program.cs` | Analyzer CA1050 requires namespaces; also matches the vertical-slice layout |
| `.slnx` solution format | Classic `.sln` | Default in .NET 10; simpler XML, fewer merge conflicts |
| Python 3.14 in a venv | Conda | Lighter, standard tooling; all needed packages install from PyPI |

**Added dependency:** `Microsoft.AspNetCore.Mvc.Testing` 10.0.x (test project only).

## 7. Tests

| Test | Project | What it proves |
|---|---|---|
| `LoincCodesTests.HbA1c_code_matches_loinc` | Domain.Tests | Domain library builds, is referenced, and holds the correct LOINC code |
| `ApiInfoEndpointTests.Get_api_info_returns_name_and_disclaimer` | Api.Tests | The API starts with ServiceDefaults, routing works, JSON contract and disclaimer are correct |
| `test_package_has_version` | analysis/tests | The `glucoinsight` package is installed (editable) |
| `test_scientific_stack_imports` (×7) | analysis/tests | numpy, pandas, scipy, scikit-learn, statsmodels, lifelines and matplotlib install and import |

**Not tested yet:** AppHost startup (PBI-02), the worker's behavior (it does nothing yet).

## 8. How to verify

Open a **new** terminal (so PATH includes `dotnet`):

```powershell
cd C:\Carrier\Projects\GlucoInsight
dotnet build
dotnet test
```

Expected: `Build succeeded. 0 Warning(s) 0 Error(s)` and two `Passed!` lines.

```powershell
cd C:\Carrier\Projects\GlucoInsight\analysis
.\.venv\Scripts\Activate.ps1
pytest
ruff check .
```

Expected: `8 passed` and `All checks passed!`.

## 9. Open items and next steps

- [x] First commit on `main` (`2a43033`).
- [x] Public GitHub repo created and pushed: https://github.com/shimontropper/GlucoInsight
- [x] Docker Desktop upgraded 4.26.1 → 4.100.1 (engine 29.9.3); the old version crashed because its WSL engine distros were missing. `hello-world` runs.
- [ ] Run the AppHost dashboard once (part of PBI-02).

**Next:** PBI-02 — add the HAPI FHIR server and PostgreSQL to the AppHost.
