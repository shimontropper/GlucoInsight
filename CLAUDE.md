# GlucoInsight

Educational diabetes analytics platform. **Synthetic or public de-identified data ONLY. Not a clinical tool.**
The backlog (features, PBIs, tasks) is in `../backlog.md`; the learning plan is in `../learning-plan.md`.

## Stack
- .NET 10, ASP.NET Core minimal APIs, .NET Aspire, EF Core + PostgreSQL, Firely SDK (FHIR R4), ONNX Runtime, OpenTelemetry
- Python 3 in `analysis/`: pandas, scikit-learn, statsmodels, lifelines, pytest, ruff
- Azure (Container Apps, Key Vault), GitHub Actions, Bicep

## Layout
- `src/GlucoInsight.AppHost` — Aspire orchestration (FHIR server, PostgreSQL, services)
- `src/GlucoInsight.ServiceDefaults` — OpenTelemetry, health checks, resilience defaults
- `src/GlucoInsight.Api` — HTTP API, vertical slices in `Features/<Feature>/`
- `src/GlucoInsight.Ingestion` — FHIR → analytics database worker
- `src/GlucoInsight.Domain` — entities and domain logic, no infrastructure dependencies
- `src/GlucoInsight.Infrastructure` — EF Core, external clients
- `tests/*` — xUnit test projects mirroring `src/`
- `analysis/glucoinsight/` — reusable Python code; notebooks only call it; tests in `analysis/tests/`

## Conventions
- Settings in `Directory.Build.props` and `.editorconfig`: nullable on, warnings are errors, file-scoped namespaces.
- Aspire 17: register services in the AppHost with `AddDotnetProject(name, path)`; the generic `AddProject<T>` is obsolete.
- Records for DTOs. Minimal APIs grouped per feature.
- Every endpoint: input validation, ProblemDetails errors, OpenAPI metadata, tests.
- Patient-level endpoints MUST write to the audit log.
- Never log PHI-like fields (names, addresses, birth dates), even though the data is synthetic.
- Database tests use Testcontainers (real PostgreSQL), not in-memory fakes.
- Python: functions with type hints, pytest tests, `ruff` clean.

## Commands
- Run everything: `dotnet run --project src/GlucoInsight.AppHost`
- .NET tests: `dotnet test`
- Python (from `analysis/`): `.\.venv\Scripts\Activate.ps1`, then `pytest` and `ruff check .`

## Documentation (required for every PBI and feature)
- Finishing a PBI includes writing `docs/pbi/PBI-NN-<short-name>.md` from `docs/templates/pbi-template.md`.
- Finishing the last PBI of a feature includes writing `docs/features/FN-<short-name>.md` from `docs/templates/feature-template.md`.
- Docs must explain **what** was built, **why** (decisions, trade-offs), the **concepts** a reader needs, and **how to verify**.
- Include UML diagrams in Mermaid (renders on GitHub and in VS Code). Minimum per PBI: a component diagram (flowchart), a class diagram of the main types, and a sequence diagram of the main flow. Add state or activity diagrams when behavior has states or steps. Features add an architecture overview and the end-to-end flow.
- Diagrams must match the code as it is, not as planned. Mark planned parts as "planned" (dashed lines).
- Update `docs/README.md` (index) with each new document.

## Workflow
- One branch per PBI: `pbi-NN-short-name`.
- Propose a plan before large changes and wait for approval.
- Work one task at a time; build and test after each; small commits.
- Ask before adding new NuGet or pip dependencies.
- For statistics work, explain the method and how to interpret results, not only the code.
