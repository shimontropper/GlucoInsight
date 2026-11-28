# PBI-02: Local FHIR server and database via Aspire

| | |
|---|---|
| **Feature** | F1 — FHIR data platform |
| **Status** | Done |
| **Week** | 3 |
| **Estimate / actual** | 1h / ~1.5h (mostly waiting for HAPI FHIR to boot and checking persistence) |
| **Branch** | `pbi-02-fhir-postgres` |

## 1. Summary

This PBI makes the whole local system start with **one command**. Running the Aspire AppHost now also starts a **PostgreSQL** database server and a **HAPI FHIR** server (FHIR R4) in Docker containers, waits until they are healthy, and hands their addresses to our own services (the API and the ingestion worker). The FHIR server is where synthetic patients will live (PBI-03); PostgreSQL holds both the FHIR server's own storage and, later, our analytics tables (PBI-04). Data survives restarts because PostgreSQL keeps its files in a Docker volume.

**User story:** As the developer, I want HAPI FHIR and PostgreSQL to start with one command, so the whole system runs locally.

## 2. Acceptance criteria

| Criterion | Result | Evidence |
|---|---|---|
| `dotnet run --project src/GlucoInsight.AppHost` starts HAPI FHIR and PostgreSQL with persistent volumes | ✅ | Containers `postgres:18.6` and `hapiproject/hapi:v8.12.0-2` start; volume `glucoinsight-postgres-data`. A test `Patient` created in run 1 was found again in run 2 (`total: 1`). |
| Aspire dashboard shows both healthy | ✅ | Dashboard: "All 6 resources are running" — `postgres`, `glucoinsight`, `hapi`, `fhir`, `api`, `ingestion`, all green |
| `GET /fhir/metadata` returns a CapabilityStatement | ✅ | `http://localhost:8090/fhir/metadata` → `"resourceType": "CapabilityStatement"`, `"fhirVersion": "4.0.1"` |
| `dotnet build` / `dotnet test` still pass | ✅ | 0 warnings, 0 errors; 2 tests passed |

Measured start times on the dev machine (8 CPUs, 8 GB for Docker): first start (empty database) ~155 s until `/fhir/metadata` answers; second start ~106 s from `dotnet run` (HAPI itself reports `Started Application in 76.8 seconds`).

## 3. Concepts explained

**FHIR server.** FHIR (Fast Healthcare Interoperability Resources) is the HL7 standard for exchanging health data as JSON "resources" (`Patient`, `Observation`, `Condition`, ...) over a REST API. A FHIR server stores these resources and lets you create, read and search them, e.g. `GET /fhir/Patient?identifier=...`. **HAPI FHIR** is the most widely used open-source FHIR server (Java). We run its official Docker image instead of writing our own server.

**R4 / 4.0.1.** FHIR has versions (DSTU2, STU3, R4, R5). R4 (technical version `4.0.1`) is what most real systems and Synthea use, so we pin the server to R4 with `hapi.fhir.fhir_version=R4`.

**CapabilityStatement (`/metadata`).** Every FHIR server must describe itself at `GET [base]/metadata`: FHIR version, supported resources, search parameters. It is cheap and always available once the server is ready, which makes it a good **health check**.

**Aspire resources.** In the AppHost each thing to run is a *resource*: a container (`AddContainer`), a database server (`AddPostgres`), a database inside it (`AddDatabase`), or a .NET project (`AddDotnetProject`). Resources form a graph:
- `WithReference(x)` injects x's connection information into a service as configuration (for a database: the environment variable `ConnectionStrings__glucoinsight`).
- `WaitFor(x)` delays starting a resource until x is **healthy**, not just started.
- `WithHttpHealthCheck(path)` tells Aspire how to decide a container is healthy (HTTP 200 on that path).

**Generated parameters (the Postgres password).** `AddPostgres` creates a secret parameter `postgres-password`. Aspire generates a random value the first time and saves it in `%USERPROFILE%\.aspire\secrets\<UserSecretsId>\Development.json`, so it is **the same on every run**. That matters: PostgreSQL only sets the password when the volume is first created. If the password changed, the database in the volume would reject the new one.

**Docker volume.** A named folder managed by Docker that outlives containers. Aspire deletes and re-creates containers on every run, but the volume `glucoinsight-postgres-data` (mounted at PostgreSQL's data directory) keeps all databases.

**Container-to-container networking.** HAPI runs inside Docker and must reach PostgreSQL inside Docker. Aspire puts containers on a shared network; the `postgres` endpoint's `Host`/`Port` properties, used inside a container's environment, resolve to the in-network name and port (not `localhost`), so the JDBC URL works from inside the HAPI container.

**Spring Boot settings as environment variables.** HAPI is a Spring Boot app. Any setting in its `application.yaml` can be overridden with an environment variable of the same name, e.g. `spring.datasource.url`. That is how we switch it from its built-in H2 database to PostgreSQL without a custom config file.

## 4. Design

### 4.1 Component diagram

What the AppHost starts and how the parts connect. Dashed arrows are wired now but **not used by the code yet** (planned in PBI-04/PBI-05).

```mermaid
flowchart LR
    Dev([Developer]) -->|dotnet run| AppHost["GlucoInsight.AppHost<br/>(Aspire)"]
    Dev -->|browser| Dash["Aspire dashboard<br/>https://localhost:17298"]
    AppHost --> Dash

    subgraph Docker
        subgraph PG["postgres (postgres:18.6)"]
            DbA[("glucoinsight<br/>analytics DB")]
            DbH[("hapi<br/>FHIR storage")]
        end
        Vol[["volume<br/>glucoinsight-postgres-data"]]
        Fhir["fhir<br/>HAPI FHIR R4<br/>hapiproject/hapi:v8.12.0-2"]
    end

    subgraph DotNet[".NET projects"]
        Api["api<br/>GlucoInsight.Api"]
        Ing["ingestion<br/>GlucoInsight.Ingestion"]
    end

    AppHost -->|starts| PG
    AppHost -->|starts| Fhir
    AppHost -->|starts| Api
    AppHost -->|starts| Ing
    PG --- Vol
    Fhir -->|JDBC| DbH
    Dev -->|"http://localhost:8090/fhir"| Fhir

    Api -.->|"ConnectionStrings__glucoinsight<br/>(planned use: PBI-04)"| DbA
    Ing -.->|"ConnectionStrings__glucoinsight<br/>(planned use: PBI-05)"| DbA
    Ing -.->|"Fhir__BaseUrl<br/>(planned use: PBI-05)"| Fhir
```

### 4.2 Resource model (class diagram)

The AppHost has no new classes of its own; it builds a graph of Aspire resource objects. This diagram shows those objects (the resource names are what you see in the dashboard) and the relationships created in `AppHost.cs`.

```mermaid
classDiagram
    direction LR
    class postgres {
        <<PostgresServerResource>>
        image postgres:18.6
        PasswordParameter postgres-password
        DataVolume glucoinsight-postgres-data
    }
    class glucoinsight {
        <<PostgresDatabaseResource>>
        analytics database
    }
    class hapi {
        <<PostgresDatabaseResource>>
        HAPI FHIR storage
    }
    class fhir {
        <<ContainerResource>>
        image hapiproject/hapi:v8.12.0-2
        endpoint http 8090 to 8080
        env hapi.fhir.fhir_version = R4
        env spring.datasource.url / username / password
        env spring.jpa...dialect = HapiFhirPostgresDialect
        healthcheck GET /fhir/metadata
    }
    class api {
        <<ProjectResource>>
        GlucoInsight.Api
        env ConnectionStrings__glucoinsight
    }
    class ingestion {
        <<ProjectResource>>
        GlucoInsight.Ingestion
        env ConnectionStrings__glucoinsight
        env Fhir__BaseUrl
    }

    postgres *-- glucoinsight : AddDatabase
    postgres *-- hapi : AddDatabase
    fhir ..> hapi : WaitFor + JDBC env
    fhir ..> postgres : endpoint host/port, password
    api ..> glucoinsight : WithReference + WaitFor
    ingestion ..> glucoinsight : WithReference + WaitFor
    ingestion ..> fhir : Fhir__BaseUrl + WaitFor
```

### 4.3 Sequence diagram — startup and health checks

```mermaid
sequenceDiagram
    actor Dev as Developer
    participant AH as AppHost (Aspire)
    participant PG as postgres container
    participant F as fhir container (HAPI)
    participant Api as api
    participant Ing as ingestion

    Dev->>AH: dotnet run --project src/GlucoInsight.AppHost
    AH->>AH: load postgres-password from ~/.aspire/secrets
    AH->>PG: start postgres:18.6 (mount volume)
    loop until healthy
        AH->>PG: health check (connect)
    end
    AH->>PG: create databases glucoinsight, hapi (if missing)
    Note over AH: glucoinsight + hapi healthy → waiters released
    par
        AH->>Api: start with ConnectionStrings__glucoinsight
    and
        AH->>F: start with spring.datasource.* (hapi DB)
        F->>PG: JDBC connect, create/upgrade HFJ_* tables
        loop every few seconds (~75–155 s)
            AH->>F: GET /fhir/metadata
            F-->>AH: connection refused / not ready
        end
        AH->>F: GET /fhir/metadata
        F-->>AH: 200 CapabilityStatement (fhirVersion 4.0.1)
    end
    Note over AH: fhir healthy → ingestion released
    AH->>Ing: start with ConnectionStrings__glucoinsight + Fhir__BaseUrl
    Dev->>F: GET http://localhost:8090/fhir/metadata
    F-->>Dev: CapabilityStatement
```

### 4.4 State diagram — lifecycle of a resource in the dashboard

Every resource goes through these states. `fhir` stays in **Running / Unhealthy** for a long time on start; `ingestion` stays in **Waiting** until `fhir` is healthy.

```mermaid
stateDiagram-v2
    [*] --> Waiting : has WaitFor dependencies
    [*] --> Starting : no dependencies
    Waiting --> Starting : all dependencies healthy
    Starting --> RunningUnhealthy : process / container started
    RunningUnhealthy --> RunningHealthy : health check passes
    RunningHealthy --> RunningUnhealthy : health check fails
    Starting --> FailedToStart : image pull / launch error
    RunningUnhealthy --> Exited : process crashes
    RunningHealthy --> Exited : Ctrl+C or crash
    Exited --> [*]
    FailedToStart --> [*]
```

## 5. What was done

| Task | Files | Notes |
|---|---|---|
| 2.1 HAPI FHIR container (R4) with port | `src/GlucoInsight.AppHost/AppHost.cs` | `AddContainer("fhir", "hapiproject/hapi", "v8.12.0-2")`, fixed host port 8090 → 8080, R4, stored in PostgreSQL (so the PostgreSQL volume persists FHIR data too) |
| 2.2 PostgreSQL + `glucoinsight` database with volume | `AppHost.cs`, `GlucoInsight.AppHost.csproj` | Package `Aspire.Hosting.PostgreSQL` 17.0.0; `AddPostgres("postgres").WithDataVolume("glucoinsight-postgres-data")`; databases `glucoinsight` and `hapi` |
| 2.3 Health checks and wiring | `AppHost.cs` | `WithHttpHealthCheck("/fhir/metadata")` on `fhir`; `WaitFor` chain; `WithReference(analyticsDb)` for `api` and `ingestion`; `Fhir__BaseUrl` for `ingestion` |
| 2.4 Startup docs | `README.md` | "Run the whole system (Aspire)": command, URLs, start delay, HTTPS note, stop/reset |
| Docs | `docs/pbi/PBI-02-fhir-postgres.md`, `docs/README.md` | This document |

## 6. Decisions and trade-offs

| Decision | Alternatives considered | Why |
|---|---|---|
| HAPI stores data in **PostgreSQL** (own `hapi` database) | HAPI's default embedded **H2** database with its own volume | One database engine and one volume for everything; PostgreSQL is what HAPI recommends for real use and is closer to production. H2 inside the container is file-based and was not designed for this. Cost: a few extra environment variables and HAPI's dialect class. |
| Separate `hapi` and `glucoinsight` databases on one server | One shared database; two PostgreSQL servers | HAPI owns its ~100 `HFJ_*` tables; our analytics schema must not mix with them. One server is enough locally and saves memory. |
| Pin `hapiproject/hapi:v8.12.0-2` | `latest`; the newest `v9.0.0-1` | Pinning makes runs repeatable. v9.0.0-1 was only 2 days old at the time (major version, untested). We can upgrade deliberately later. |
| Fixed host port **8090** for FHIR | Random port chosen by Aspire | A stable URL for `docs/fhir-queries.http`, the loader (PBI-03) and the browser. 8080 is often taken. PostgreSQL keeps a random port: only Aspire-wired services connect to it. |
| Health check on `/fhir/metadata` | No health check (container "running" = ready) | HAPI accepts the container start in seconds but is not ready for 1–2.5 minutes. Without the check, `ingestion` would start and fail against a server that is not listening. |
| Default **HTTPS** launch profile | `http` profile with `ASPIRE_ALLOW_UNSECURED_TRANSPORT=true` | Aspire 17 requires HTTPS by default; secure-by-default is the right habit for health software. The dev certificate is a one-time trust step. |
| No persistent container lifetime | `WithLifetime(ContainerLifetime.Persistent)` on `fhir` (keeps it running between AppHost runs, so restarts are instant) | Simpler to reason about: stop the AppHost and everything stops. Worth revisiting if the ~1.5 min restart slows development. |

## 7. Tests

- Automated: none added. The AppHost is configuration; the existing tests (`LoincCodesTests`, `ApiInfoEndpointTests`) still pass.
- Manual (done, see section 2): FHIR `/metadata`, dashboard health, persistence of a created `Patient` across a restart, password stability (stored in `~/.aspire/secrets`).
- Deliberately not yet: an Aspire integration test (`Aspire.Hosting.Testing`) that starts the AppHost and calls `/fhir/metadata`. It would take 2+ minutes per run because of HAPI; better added with CI in F3.

## 8. How to verify

1. Start Docker Desktop, then:
   ```powershell
   dotnet run --project src/GlucoInsight.AppHost
   ```
2. Open the `Dashboard: https://localhost:17298/login?t=...` link printed in the console. Expect `postgres`, `glucoinsight`, `hapi` and `api` green quickly; `fhir` turns green after ~1.5–2.5 minutes, then `ingestion` starts.
3. Check the FHIR server:
   ```powershell
   (Invoke-RestMethod http://localhost:8090/fhir/metadata -Headers @{Accept='application/fhir+json'}).fhirVersion
   ```
   Expected: `4.0.1`.
4. Persistence: create a resource, restart the AppHost (Ctrl+C, run again), and search for it:
   ```powershell
   $body = '{"resourceType":"Patient","identifier":[{"system":"urn:glucoinsight:smoke","value":"persist-check"}]}'
   Invoke-RestMethod -Method Post http://localhost:8090/fhir/Patient -ContentType 'application/fhir+json' -Body $body
   # restart the AppHost, wait for fhir to be healthy, then:
   (Invoke-RestMethod 'http://localhost:8090/fhir/Patient?identifier=urn:glucoinsight:smoke|persist-check').total
   ```
   Expected: `1` (or more if you ran it several times).
5. `dotnet build` and `dotnet test` → 0 warnings, all tests pass.

## 9. Open items and next steps

- [ ] PBI-03: generate a synthetic diabetic cohort with Synthea and load it into `http://localhost:8090/fhir`.
- [ ] PBI-04: EF Core schema in the `glucoinsight` database (`api` starts reading `ConnectionStrings__glucoinsight`).
- [ ] PBI-05: ingestion worker reads `Fhir__BaseUrl` and copies FHIR data into analytics tables.
- [ ] Consider `ContainerLifetime.Persistent` for `fhir` if restarts become a bottleneck.
- [ ] Upgrade HAPI to v9 deliberately once it has a patch release.
