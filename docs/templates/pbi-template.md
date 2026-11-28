# PBI-NN: <Title>

| | |
|---|---|
| **Feature** | FN — <feature name> |
| **Status** | Planned / In progress / Done |
| **Week** | N |
| **Estimate / actual** | Xh / Yh |
| **Branch** | `pbi-NN-short-name` |

## 1. Summary
One paragraph in plain language: what this PBI adds and why it matters for the product.

**User story:** As a <role>, I want <capability>, so that <benefit>.

## 2. Acceptance criteria
| Criterion | Result | Evidence |
|---|---|---|
| ... | ✅ / ❌ | test name, command output, screenshot |

## 3. Concepts explained
Short explanations of the ideas a reader needs (e.g. "What is FHIR paging?", "Why idempotent upserts?"). Link to official docs.

## 4. Design

### 4.1 Component diagram
How the parts of the system involved in this PBI connect.

```mermaid
flowchart LR
    A[Component A] --> B[Component B]
    B -.->|planned| C[Component C]
```

### 4.2 Class diagram
Main types added or changed, with key members and relationships.

```mermaid
classDiagram
    class Example {
        +string Name
        +DoWorkAsync() Task
    }
```

### 4.3 Sequence diagram
The main runtime flow, step by step.

```mermaid
sequenceDiagram
    actor User
    participant Api
    User->>Api: Request
    Api-->>User: Response
```

### 4.4 State / activity diagram (when relevant)

## 5. What was done
Task-by-task list with the files touched and what changed.

| Task | Files | Notes |
|---|---|---|
| N.1 ... | `src/...` | ... |

## 6. Decisions and trade-offs
| Decision | Alternatives considered | Why |
|---|---|---|

## 7. Tests
What is tested, where, and what is deliberately not tested yet.

## 8. How to verify
Exact commands, expected output.

## 9. Open items and next steps
- [ ] ...
