# Mini-PLM & BOM Manager (C# / .NET 8)

A fresher-friendly, enterprise-aligned **Product Lifecycle Management (PLM)** & **Bill of Materials (BOM)** management system built with **ASP.NET Core 8 Web API**, **Entity Framework Core (SQLite)**, **xUnit**, and an interactive **Web Dashboard**.

Designed specifically to demonstrate strong fundamentals for **C#/.NET Product Development** roles — combining **real-world PLM domain modeling**, **DSA graph algorithms**, **OOP design patterns**, and **relational database design**.

---

## Key Features

- **Parts & Lifecycle Governance (State Pattern):** Manage Assemblies (`ASM-`), Components (`CMP-`), and Raw Materials (`RAW-`) through strict lifecycle transitions: `InDesign → InReview → Released → Obsolete`. Direct edits and deletes are blocked on `Released` parts.
- **Multi-Level BOM Tree & Cost Roll-up (Memoized DFS / DP):** Recursively calculates total cost, total weight, unique component count, and max depth across arbitrarily deep hierarchies — handling shared sub-assemblies (**Diamond DAGs**) in $O(V + E)$ time.
- **Cycle Detection Guard (3-Color DFS):** Blocks self-loops and indirect circular dependencies (e.g., `ASM-1002 → ASM-1001`) while permitting valid shared components (e.g., `CMP-2006 M8 Bolt` used in both Battery Pack & Drive Unit).
- **Where-Used Traceability & Change Impact Risk Score:** Shows every ancestor assembly affected by a part change using **both**:
  - C# Reverse-Adjacency **BFS** + memoized path quantity summation
  - Parameterized **SQL Recursive CTE** (`WITH RECURSIVE WhereUsedCte`)
  - Weighted **Risk Score (0–100)** (`Low / Medium / High / Critical`) based on affected assemblies, released-state count, and cost exposure.
- **Engineering Change Requests (ECR) Workflow:** Atomic database transaction approves an ECR, applies proposed changes, bumps revision (`v1.0 → v1.1`), writes an immutable `PartRevision` snapshot, and appends a `Digital Thread` audit log entry.
- **Built-in Web Dashboard + Swagger UI:** Pre-seeded with a realistic **EV Powertrain System** assembly so you can demo every feature in 60 seconds.

---

## Architecture Overview

```mermaid
flowchart LR
    UI["Web Dashboard (wwwroot)"] --> API["ASP.NET Core 8 Controllers"]
    SW["Swagger / OpenAPI"] --> API
    API --> MW["GlobalExceptionMiddleware"]
    API --> SVC["Services Layer (Part, Bom, ECR)"]
    SVC --> DOM["Domain Layer (Entities, State & Factory Patterns)"]
    SVC --> DSA["BomGraphEngine (3-Color DFS, Memoized DP, BFS)"]
    SVC --> REPO["Repository Pattern (IPlmRepository)"]
    REPO --> DB[("SQLite / EF Core (plm.db)")]
```

---

## Entity-Relationship (ER) Diagram

```mermaid
erDiagram
    Parts ||--o{ PartRevisions : "has immutable history"
    Parts ||--o{ BomEdges : "parent of"
    Parts ||--o{ BomEdges : "child of"
    Parts ||--o{ ChangeRequests : "governed by"

    Parts {
        int Id PK
        string PartNumber UK
        string Name
        string Type
        string CurrentRevision
        string Status
        decimal UnitCost
        decimal WeightKg
    }
    PartRevisions {
        int Id PK
        int PartId FK
        string RevisionCode
        decimal UnitCostSnapshot
        decimal WeightKgSnapshot
        string ChangeSummary
        string Author
    }
    BomEdges {
        int Id PK
        int ParentPartId FK
        int ChildPartId FK
        int Quantity
        string ReferenceNote
    }
    ChangeRequests {
        int Id PK
        string EcrNumber UK
        int PartId FK
        string Priority
        string Status
        decimal ProposedUnitCost
        string ResultingRevision
    }
    AuditLogs {
        int Id PK
        string EntityType
        string EntityCode
        string Action
        string Details
        string PerformedBy
        datetime TimestampUtc
    }
```

---

## Mapping to Engineering Skills

| Skill | Where Implemented |
|---|---|
| **C# / .NET 8** | ASP.NET Core Web API, DTO records, async/await, LINQ, Dependency Injection, Swagger XML docs |
| **DSA** | `src/MiniPlm.Api/Algorithms/BomGraphEngine.cs` — 3-Color DFS Cycle Detection, Memoized DFS Roll-up, Reverse-BFS Where-Used |
| **OOP & Design Patterns** | **State Pattern** (`IPartLifecycleState`), **Factory Pattern** (`PartFactory`), **Repository Pattern** (`IPlmRepository`), **SOLID** layering |
| **Relational DB & SQL** | Normalized EF Core schema with unique indexes, `Restrict` FKs, ACID transactions on ECR approval, and raw **SQL Recursive CTE** |
| **Testing & Quality** | `tests/MiniPlm.Tests/` — xUnit tests covering cycles, diamond DAGs, State transitions, and end-to-end ECR revision bumps |

---

## How to Run

### Option 1: GitHub Codespaces (Recommended — Zero Local Setup)
1. Push this repository to GitHub (or upload the folder via **Add file → Upload files**).
2. Click **Code → Codespaces → Create codespace on main**.
3. Wait for the `.NET 8` container to finish restoring packages, then run:
   ```bash
   ./run.sh
   ```
   This automatically runs all **xUnit tests** and starts the API on port `5180`. Codespaces will auto-forward port `5180` and open the live **Web Dashboard** in your browser (append `/swagger` to open Swagger API docs).

### Option 2: One-Click (Windows)
Double-click **`run.bat`** in the project root. It starts the API and opens the dashboard automatically.

### Option 3: Local CLI
```bash
dotnet restore
dotnet test
cd src/MiniPlm.Api
dotnet run --urls "http://localhost:5180"
```
- **Web Dashboard:** `http://localhost:5180`
- **Swagger API Docs:** `http://localhost:5180/swagger`

---

## Key API Endpoints

| Method | Endpoint | Purpose |
|---|---|---|
| `GET` | `/api/parts` | List/filter parts with direct & rolled-up cost/weight |
| `POST` | `/api/parts` | Create a new part (Factory pattern numbering) |
| `POST` | `/api/parts/{id}/transition` | Transition lifecycle state (State Pattern guard) |
| `GET` | `/api/parts/{id}/impact` | Reverse-BFS Where-Used & Change Impact Risk Score |
| `GET` | `/api/parts/{id}/where-used-sql` | Parameterized SQL Recursive CTE Where-Used query |
| `GET` | `/api/bom/tree/{rootPartId}` | Multi-level BOM tree explosion |
| `GET` | `/api/bom/rollup/{rootPartId}` | Memoized cost & weight roll-up |
| `POST` | `/api/bom/edges` | Add parent → child link (3-Color DFS cycle check) |
| `POST` | `/api/changerequests` | Submit a new Engineering Change Request |
| `POST` | `/api/changerequests/{id}/approve` | Atomically approve ECR & bump revision (`v1.0 → v1.1`) |
| `GET` | `/api/auditlogs` | View Digital Thread audit trail |

---

## 2-Minute Interview Demo Script

1. **Parts & Lifecycle Tab:** Point out `ASM-1001` (`EV Powertrain System`) is `Released` and locked against direct edits (State Pattern). Click it to show its immutable revision history.
2. **BOM Tree Explorer:** Show the multi-level tree and rolled-up cost/weight computed via Memoized DFS. Then try adding `ASM-1002 → ASM-1001` to trigger the live **3-Color DFS cycle detection error** displaying the exact cycle path!
3. **Where-Used & Risk:** Select `CMP-2006 (M8 High-Tensile Bolt)` — explain how it forms a **Diamond DAG** (used in both Battery Pack & Drive Unit), show the Risk Score, and compare **C# Reverse-BFS** against the **SQL Recursive CTE**.
4. **Change Requests (ECR):** Click **Approve & Bump Rev** on `ECR-2026-001`. Watch `CMP-2006` jump to `v1.1`, rolled-up cost update across the entire EV Powertrain, and the event appear in the **Audit Trail**.
5. **Unit Tests:** Mention running `dotnet test` — all cycle detection, diamond DAG math, State transition, and ECR transaction tests pass.
