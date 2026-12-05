# HexChess

*Gliński's 91-cell Hexagonal Chess — offline-capable Blazor WebAssembly PWA, in-browser AI, and real-time Azure App Service multiplayer.*

[![Live App](https://img.shields.io/badge/Live-app--hexchess--mjcfeq.azurewebsites.net-2EA043)](https://app-hexchess-mjcfeq.azurewebsites.net)
[![CI](https://github.com/temvarin/hexchess/actions/workflows/ci.yml/badge.svg)](https://github.com/temvarin/hexchess/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Blazor WASM](https://img.shields.io/badge/Blazor-WebAssembly%20PWA-512BD4)
![Azure App Service](https://img.shields.io/badge/Azure-App%20Service%20F1-0078D4)

**HexChess** implements **Władysław Gliński's Hexagonal Chess** in one clean .NET 10 modular monolith:

- **Play vs. AI (in-browser WebAssembly):** Negamax + alpha-beta + quiescence search + Zobrist transposition table (*Casual*, *Club*, *Tactical*).
- **Local Pass & Play (offline PWA):** Instant client-side rule validation with undo, flip, promotion modal, and automatic `localStorage` persistence.
- **Real-Time Online Multiplayer:** Zero-login 6-character invite links (`HEX7K4`), server-authoritative move validation via SignalR, and Azure Blob Storage persistence surviving disconnects and scale-to-zero cold starts.
- **Interactive Rules Guide:** Live 91-hex piece sandbox covering 3-color bishops, oblique forward-edge pawn captures, double-step regain on capture, no castling, and official **¾–¼ stalemate** scoring.
- **Themes, Vector Skins & Multilanguage:** Switchable **Editorial Warm** and **1936 Warsaw Constructivist** themes (Light & Dark), **Staunton** and **Geometric 1936** SVG piece skins, and full **EN / DE / RU** localization with figurine algebraic notation.

| Desktop · Editorial Warm · Staunton SVG | Mobile (375px) · 1936 Constructivist · Geometric SVG |
|:---:|:---:|
| <img src="docs/screenshots/desktop-editorial.png" width="460" alt="HexChess desktop view in Editorial Warm light theme with 91-hex board and Staunton vector pieces"> | <img src="docs/screenshots/mobile-constructivist.png" width="210" alt="HexChess mobile 375px view in 1936 Constructivist theme with Geometric vector pieces"> |

---

## Orthodox 8×8 vs. Gliński 91-Hex

```mermaid
xychart-beta
    title "Orthodox Chess vs. Gliński's Hexagonal Chess"
    x-axis ["Cells", "Pieces / Side", "Opening Moves", "Queen Rays", "Knight Leaps"]
    y-axis "Count" 0 --> 100
    bar [64, 16, 20, 8, 8]
    bar [91, 18, 51, 12, 12]
```

*(Series 1: Orthodox 8×8 · Series 2: Gliński 91-Hex — three alternating cell shades require three bishops per player.)*

---

## System Architecture & Azure Topology

One .NET 10 modular monolith deployed live to **https://app-hexchess-mjcfeq.azurewebsites.net** in `norwayeast` (~$0.01/month on Azure for Students):

```mermaid
flowchart LR
    Browser["Browser / PWA<br/>(HexChess.App — Blazor WASM)"]
    subgraph AppSvc["Azure App Service Linux (norwayeast · F1 Free)"]
        Server["HexChess.Server<br/>ASP.NET Core 10 + SignalR GameHub"]
    end
    Blob[("Azure Blob Storage<br/>Standard_LRS · Managed Identity<br/>rooms/{code}.json · ETag CAS · 7d TTL")]
    Obs["Log Analytics + App Insights<br/>(0.1 GB/day cap)"]

    Browser -- "Local & AI: 100% in-browser<br/>(HexChess.Domain + HexChess.Engine)" --> Browser
    Browser -- "Static PWA + SignalR<br/>(expectedPly + clientMoveId)" --> Server
    Server -- "If-None-Match / If-Match ETag CAS" --> Blob
    Server -- "Telemetry" --> Obs
```

### Cold-Start, Disconnect & Recovery Flow

Server RAM holds **zero durable truth** — only ephemeral SignalR presence. Every move persists to Blob Storage via HTTP ETag compare-and-set (`If-Match`) and carries `(ExpectedPly, ClientMoveId)` for idempotent retries:

```mermaid
sequenceDiagram
    actor White as Player A (White)
    actor Black as Player B (Black)
    participant Hub as HexChess.Server (App Service F1)
    participant Blob as Azure Blob Storage (ETag CAS)

    Note over White,Blob: Both players disconnect -> idle worker recycles (RAM wiped, Blob preserved)
    White->>Hub: Reopens /play/{code} with saved seatSecret
    Hub->>Blob: GET rooms/{code}.json + ETag
    Hub-->>White: RoomSnapshot (replayed history + Black offline)
    White->>Hub: SubmitMove(expectedPly=12, clientMoveId, move)
    Hub->>Blob: PUT If-Match: <ETag> (ply=13)
    Hub-->>White: RoomSnapshot (ply=13)
    Black->>Hub: Reconnects later with saved seatSecret
    Hub->>Blob: GET rooms/{code}.json
    Hub-->>Black: RoomSnapshot (synced to ply=13)
    Hub-->>White: RoomUpdated (Black online)
```

---

## Module Boundaries & Verification

Project dependencies are enforced at compile time and verified by `NetArchTest` (`ArchitectureTests`):

```mermaid
flowchart TD
    Domain["HexChess.Domain<br/>91-hex geometry, Gliński rules, Zobrist (0 refs)"]
    Contracts["HexChess.Contracts<br/>Trimming-safe DTOs & JSON context (0 refs)"]
    Engine["HexChess.Engine<br/>WASM Negamax + Alpha-Beta AI"]
    App["HexChess.App<br/>Blazor WASM PWA · IJSRuntime in Infrastructure/ only"]
    Server["HexChess.Server<br/>ASP.NET Core + SignalR + Blob/File CAS"]

    Engine --> Domain
    App --> Domain
    App --> Engine
    App --> Contracts
    Server --> Domain
    Server --> Contracts
    Server --> App
```

### Key Engineering Decisions

| Decision | Principle | Implementation |
|---|---|---|
| **Modular Monolith** | FOSA ch11/19 · DDIA ch01 | Single deployable hosts Blazor WASM + SignalR with zero CORS and shared domain rules. |
| **Zero-RAM-Truth Blob CAS** | DDIA ch08/09 | `rooms/{code}.json` written with `If-None-Match: *` / `If-Match: <ETag>` + monotonic ply fencing. |
| **Idempotent Move Retries** | DDIA ch05/12 | `SubmitMoveRequest` deduplicates `(ExpectedPly, ClientMoveId)` across dropped ACKs. |
| **Deep Domain + CRP Split** | APOSD · Clean Code ch20 | `Hex` & `GameState` hide axial math and `InlineArray(91)` legality checks; `Server` excludes `Engine`. |
| **Deterministic Clock & RNG** | Clean Code ch14 · FOSA ch06 | `TimeProvider` & `Random` injected everywhere, enforced via `BannedSymbols.txt` (`RS0030`). |

```mermaid
pie title Automated Verification Suite (34 Passing Tests)
    "Domain & WASM Engine (15)" : 15
    "Server, SignalR, CAS & Architecture (10)" : 10
    "Blazor App bUnit & Localization (9)" : 9
```

---

## Repository Layout

```text
src/
  HexChess.Domain/      Pure Gliński geometry, rules, Zobrist hashing, notation
  HexChess.Engine/      WASM Negamax/Alpha-Beta/Quiescence search AI
  HexChess.Contracts/   Source-generated JSON wire contracts
  HexChess.App/         Blazor WebAssembly PWA (Board/, Appearance/, Localization/, Infrastructure/, Features/)
  HexChess.Server/      ASP.NET Core 10 host + SignalR GameHub + Blob/File/Memory CAS store
tests/
  HexChess.Domain.Tests/   xUnit: 91-hex geometry, Gliński rules, AI tactics
  HexChess.App.Tests/      bUnit: HexBoard SVG, skin switching, EN/DE/RU catalogs, Play & Rules pages
  HexChess.Server.Tests/   SignalR integration, cold-start restart recovery, disconnect catch-up, CAS, NetArchTest
infra/
  main.bicep            Declarative Azure IaC (App Service Linux F1, Blob Storage 7d TTL, Managed Identity, Log Analytics)
```

---

## Development

Requires the **.NET 10 SDK** (`global.json`) and the `wasm-tools` workload:

```powershell
dotnet run --project src/HexChess.Server    # http://localhost:8095 (PWA + SignalR + .dev-data/rooms/)
dotnet format HexChess.slnx --verify-no-changes
dotnet test HexChess.slnx -c Release
az bicep build --file infra/main.bicep --stdout > $null
az bicep lint --file infra/main.bicep
```

In `Development`, `HexChess.Server` persists online rooms locally in `.dev-data/rooms/` via `FileRoomStore` with zero Azure dependencies.

## Azure Deployment (`norwayeast`, ~$0.01/month)

Live at **https://app-hexchess-mjcfeq.azurewebsites.net** (`rg-hexchess`). `infra/main.bicep` provisions:
- **Azure App Service Linux (`F1` Free, `DOTNETCORE|10.0`):** hosts `HexChess.Server` + static PWA over HTTPS-only (`ftpsState: Disabled`, FTP/SCM basic auth disabled).
- **Storage Account (`Standard_LRS`, `allowSharedKeyAccess: false`):** `rooms` container accessed via User-Assigned Managed Identity (`Storage Blob Data Contributor`), with a 7-day lifecycle rule cleaning up abandoned rooms.
- **Log Analytics + Application Insights:** capped at `0.1 GB/day` inside the free tier, plus a `$3` budget alarm.

See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for attributions.
