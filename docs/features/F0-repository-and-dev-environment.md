# F0: Repository and dev environment

| | |
|---|---|
| **Status** | Done — public repo: https://github.com/shimontropper/GlucoInsight |
| **Weeks** | 3 |
| **PBIs** | PBI-01 |

## 1. Goal

Give GlucoInsight a professional foundation before any feature work: a repository, a layered .NET solution, a Python workspace for statistics, strict quality checks, and written rules for how work (including work with Claude) is done. A hiring manager opening the repo should immediately see a well-organized, production-minded project.

## 2. PBIs in this feature

| PBI | Title | Status | Doc |
|---|---|---|---|
| PBI-01 | Solution skeleton and repository | Done | [PBI-01](../pbi/PBI-01-solution-skeleton.md) |

## 3. Concepts explained

**Layered (clean) architecture.** Code is split by responsibility: `Domain` (business concepts, no technical dependencies), `Infrastructure` (databases, external services), and entry points (`Api`, `Ingestion`). Dependencies point inward, so the core can be tested and changed without touching databases or HTTP.

**Polyglot repository.** .NET for production services, Python for statistics and ML, in one repo. The bridge between them comes later: models trained in Python are exported to ONNX and served from .NET (Feature F5).

**Orchestration with Aspire.** One C# project defines the whole local system and starts it with one command, with logs, traces and health in a dashboard.

**Quality gate.** Every change must pass build (with analyzers, warnings as errors), .NET tests, Python tests and linting before it's committed. In Feature F3 the same gate runs automatically in GitHub Actions.

**Docs as part of done.** Every PBI and feature ends with an explanatory document and UML diagrams (Mermaid), so the project explains itself.

## 4. Architecture

### 4.1 Architecture overview — today and planned

Solid = exists now. Dashed = planned, with the feature that adds it.

```mermaid
flowchart LR
    subgraph Dev["Developer machine"]
        subgraph Aspire["Aspire AppHost"]
            Api["Api<br/>(minimal API)"]
            Ing["Ingestion<br/>(worker)"]
            Fhir[("HAPI FHIR")]
            Pg[("PostgreSQL")]
        end
        Py["analysis/<br/>Python + notebooks"]
        Dash["Aspire dashboard"]
    end

    Api --> Dash
    Ing --> Dash

    Ing -.->|"F1: read FHIR"| Fhir
    Ing -.->|"F1: write analytics"| Pg
    Api -.->|"F2: query"| Pg
    Py -.->|"F2/F4: analyze"| Pg
    Py -.->|"F4: ONNX model"| Api

    subgraph Cloud["Azure (F3)"]
        Aca["Container Apps"]
        Kv["Key Vault"]
    end
    Api -.->|"F3: deploy"| Aca
    Aca -.-> Kv
```

### 4.2 Repository structure (package diagram)

```mermaid
flowchart TB
    Root["GlucoInsight/"]
    Root --> Src["src/<br/>production .NET code"]
    Root --> Tests["tests/<br/>.NET tests"]
    Root --> Analysis["analysis/<br/>Python package, notebooks, tests"]
    Root --> Docs["docs/<br/>pbi, features, adr, templates"]
    Root --> Tools["tools/<br/>helper scripts (Synthea, loaders)"]
    Root --> Data["data/<br/>local data (raw is git-ignored)"]
    Root --> Cfg["CLAUDE.md · Directory.Build.props<br/>.editorconfig · .gitignore"]

    Src --> AppHost[AppHost]
    Src --> Defaults[ServiceDefaults]
    Src --> Api[Api]
    Src --> Ing[Ingestion]
    Src --> Domain[Domain]
    Src --> Infra[Infrastructure]
```

### 4.3 Development workflow (activity diagram)

How each PBI is built with Claude, as defined in `CLAUDE.md`.

```mermaid
flowchart TD
    A([Pick next PBI from backlog]) --> B["Create branch<br/>pbi-NN-short-name"]
    B --> C[Give Claude the PBI: story, criteria, tasks]
    C --> D[Claude proposes a plan]
    D --> E{Plan approved?}
    E -->|no| C
    E -->|yes| F[Implement one task]
    F --> G["Build + tests + ruff"]
    G -->|fail| F
    G -->|pass| H{More tasks?}
    H -->|yes| F
    H -->|no| I["Write docs/pbi/PBI-NN.md<br/>with UML diagrams"]
    I --> J[Commit and merge to main]
    J --> K{Last PBI of feature?}
    K -->|yes| L["Write docs/features/FN.md"]
    K -->|no| A
    L --> A
```

### 4.4 PBI lifecycle (state diagram)

```mermaid
stateDiagram-v2
    [*] --> Planned
    Planned --> InProgress: branch created
    InProgress --> InReview: tasks done, quality gate green
    InReview --> InProgress: changes needed
    InReview --> Documented: PBI doc written
    Documented --> Done: committed and merged
    Done --> [*]
```

### 4.5 Toolchain (deployment view of the dev machine)

```mermaid
flowchart LR
    subgraph Machine["Windows 11 developer machine"]
        Net[".NET 10 SDK 10.0.404<br/>+ Aspire 17 templates"]
        PyRt["Python 3.14<br/>analysis/.venv"]
        Docker["Docker Desktop 4.100.1<br/>(engine 29.9.3)"]
        Git["Git 2.45 + GitHub CLI 2.53"]
        Claude["Claude Code<br/>(reads CLAUDE.md)"]
    end
    Git -->|push| GH[("GitHub<br/>shimontropper/GlucoInsight")]
```

## 5. Key decisions

No ADRs yet; the main decisions are recorded in [PBI-01 §6](../pbi/PBI-01-solution-skeleton.md#6-decisions-and-trade-offs):
- Aspire for orchestration; `AddDotnetProject` because `AddProject<T>` is obsolete in Aspire 17.
- Layered solution (Domain / Infrastructure / services).
- Warnings as errors from day one.
- `.slnx` solution format.

Candidates for the first ADRs: "Use Aspire for local orchestration" and "Python for modeling, .NET for serving".

## 6. Quality

- **Build:** analyzers at `latest-recommended`, code style enforced, warnings fail the build.
- **Tests:** 2 .NET tests, 8 Python tests, all passing.
- **Privacy by default:** `.gitignore` blocks raw/generated data, model binaries and secrets; README states synthetic data only; `CLAUDE.md` forbids logging patient-like fields.

## 7. What I learned

- How a modern .NET 10 solution is organized with Aspire and ServiceDefaults.
- How strict analyzers catch problems early (CA1050 moved `ApiInfo` into a feature namespace).
- How to test an API in memory with `WebApplicationFactory`.
- Aspire 17 replaced `AddProject<T>` with `AddDotnetProject(name, path)` — tooling changes fast; read the compiler messages.

## 8. Known limitations and next steps

- AppHost dashboard not launched yet (PBI-02).
- No CI yet; the quality gate runs locally until Feature F3 adds GitHub Actions.

**Next feature:** F1 — FHIR data platform (PBI-02 to PBI-05).
