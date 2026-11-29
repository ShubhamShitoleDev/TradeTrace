# TradeTrace
### AI-Powered Trading Incident Investigation Copilot

TradeTrace is a local-first AI-powered trading incident investigation system designed to analyze FIX protocol logs, reconstruct order lifecycles, detect anomalies, and generate evidence-backed root cause explanations.

The project combines deterministic .NET backend processing with Python-based Retrieval-Augmented Generation (RAG) and a locally hosted Large Language Model (LLM).

> **Project Status:** In Development 🚧

---

## Problem Statement

Trading systems generate large volumes of FIX messages and order execution events. Investigating failed orders, rejected transactions, and unexpected order state transitions can be time-consuming.

TradeTrace aims to simplify this investigation process by:

- Parsing and validating FIX protocol messages.
- Reconstructing order lifecycles from execution events.
- Detecting duplicate events and invalid state transitions.
- Replaying historical order events.
- Retrieving relevant knowledge from runbooks and reject-code documentation.
- Generating evidence-backed explanations using a local LLM.

## Architecture

```mermaid
flowchart TD
    A[Synthetic FIX Logs] --> B[.NET FIX Parser]
    B --> C[FIX Validation]
    C --> D[FIX to Domain Event Mapping]
    D --> E[Order State Machine]
    E --> F[Order Lifecycle]
    F --> G[Duplicate Event Detection]
    G --> H[Event History]
    H --> I[Event Replay]
    I --> J[Order State and Anomalies]

    J --> K[ASP.NET Core API]
    K --> L[Next.js Dashboard]

    J --> M[Python AI Pipeline]
    N[Runbooks and Reject Code KB] --> O[RAG Retrieval]
    M --> O
    O --> P[FAISS Vector Search]
    P --> Q[Ollama Local LLM]
    J --> Q
    Q --> R[Evidence-backed Explanation]
    R --> L
```

## Technology Stack

| Layer | Technology |
|---|---|
| Backend | C# / .NET 10 |
| FIX Processing | Custom FIX.4.4 Parser |
| Domain Logic | Order State Machine |
| Testing | xUnit |
| AI Pipeline | Python |
| RAG | FAISS |
| LLM Runtime | Ollama |
| Frontend | Next.js |
| Version Control | Git / GitHub |

*AI, API, and frontend integrations are planned development components.*

## Current Implementation

### Completed

- [x] .NET solution and project structure
- [x] Core domain models
- [x] FIX.4.4 parser foundation
- [x] FIX message validation
- [x] Order state machine
- [x] Order lifecycle processor
- [x] Duplicate event detection
- [x] Event history tracking
- [x] Event replay foundation
- [x] Unit tests for parser, state machine, lifecycle, and replay

### Upcoming

- [ ] FIX Execution Report to domain event mapping
- [ ] Synthetic FIX log generator
- [ ] Advanced anomaly detection
- [ ] ASP.NET Core REST API
- [ ] Python RAG pipeline
- [ ] FAISS vector search
- [ ] Ollama LLM integration
- [ ] Evidence-backed root cause analysis
- [ ] Next.js investigation dashboard
- [ ] Docker setup
- [ ] Evaluation using synthetic incident datasets

## Project Structure

```text
TradeTrace/
│
├── src/
│   ├── dotnet/
│   │   ├── TradeTrace.Core/
│   │   ├── TradeTrace.Infrastructure/
│   │   └── TradeTrace.Tests/
│   │
│   ├── python/
│   │   └── tradetrace_ai/
│   │
│   └── frontend/
│
├── simulator/
│   ├── fix-generator/
│   ├── scenarios/
│   └── output/
│
├── knowledge-base/
│   ├── reject-codes/
│   └── runbooks/
│
├── datasets/
│   └── synthetic/
│
├── docs/
│
├── docker/
│
├── TradeTrace.slnx
└── README.md
```

## Getting Started

### Prerequisites

- .NET 10 SDK
- Git
- Python 3.14 (for the planned AI pipeline)
- Ollama (for planned local LLM integration)

### Clone the Repository

```bash
git clone https://github.com/ShubhamShitoleDev/TradeTrace.git

cd TradeTrace
```

### Build the .NET Solution

```bash
dotnet build
```

### Run Tests

```bash
dotnet test
```

## Testing

The current implementation has **21 passing automated tests**.

| Component | Test Coverage |
|---|---|
| FIX Parser | Parsing and validation |
| Order State Machine | Valid and invalid transitions |
| Order Lifecycle | Event processing and duplicate detection |
| Event Replay | Valid replay and failure handling |

Run the tests locally using:

```bash
dotnet test
```

## Key Design Principles

**1. Deterministic First**

The .NET engine is the authoritative source for order states and anomaly detection.

**2. Evidence-backed AI**

The LLM explains facts produced by deterministic processing. It must not invent trading events or unsupported root causes.

**3. Local-first Architecture**

The planned AI pipeline uses local model inference through Ollama.

**4. Separation of Concerns**

Protocol-specific parsing, domain logic, AI retrieval, and presentation remain separate components.

**5. Synthetic Data**

The project uses synthetic trading data for development and testing, avoiding proprietary trading logs.

## Roadmap

| Phase | Focus |
|---|---|
| Phase 1 | .NET Core and FIX processing |
| Phase 2 | Order lifecycle and anomaly detection |
| Phase 3 | REST API and Python RAG |
| Phase 4 | Local LLM integration |
| Phase 5 | Dashboard, evaluation, and Docker |

## Project Goals

TradeTrace is being developed as a portfolio project demonstrating:

- Backend engineering with C# and .NET
- Event-driven system design
- FIX protocol processing
- Order lifecycle management
- AI engineering and RAG
- Local LLM integration
- Evidence-based incident investigation

## Author

**Shubham Shitole**

GitHub: [@ShubhamShitoleDev](https://github.com/ShubhamShitoleDev)

---

*TradeTrace is an educational and portfolio project. It is not intended for production trading or financial decision-making.*