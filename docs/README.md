# GlucoInsight documentation

Every PBI and feature has an explanatory document with UML diagrams (Mermaid). Diagrams render on GitHub and in VS Code (with a Mermaid preview extension).

## Features

| Feature | Status | Doc |
|---|---|---|
| F0 — Repository and dev environment | Done | [F0](features/F0-repository-and-dev-environment.md) |
| F1 — FHIR data platform | In progress | — |
| F2 — Population analytics | Planned | — |
| F3 — Cloud, security and CI/CD | Planned | — |
| F4 — Readmission risk model | Planned | — |
| F5 — Model serving in .NET | Planned | — |
| F6 — Glucose monitoring stream | Planned | — |
| F7 — Clinical assistant (AI) | Planned | — |
| F8 — Outcomes analysis | Planned | — |
| F9 — Portfolio and quality | Planned | — |

## PBIs

| PBI | Feature | Status | Doc |
|---|---|---|---|
| PBI-01 — Solution skeleton and repository | F0 | Done | [PBI-01](pbi/PBI-01-solution-skeleton.md) |
| PBI-02 — Local FHIR server and database via Aspire | F1 | Done | [PBI-02](pbi/PBI-02-fhir-postgres.md) |
| PBI-03 — Generate and load a synthetic diabetic cohort | F1 | Done | [PBI-03](pbi/PBI-03-synthetic-cohort.md) |

## Other

- [Example FHIR queries](fhir-queries.http) — 5 searches against the loaded cohort
- [Templates](templates/) — `pbi-template.md`, `feature-template.md`
- [Architecture decision records](adr/)
