# ShowQL — Visual SQL & Schema Designer

A browser-based database modeling tool built with **Blazor WebAssembly (.NET 10)** and **Tailwind CSS v4** where developers design tables visually, define relationships, generate multi-dialect SQL DDL, compute incremental migrations, and share diagrams via compressed URLs with zero backend storage.

**Live Demo:** https://trealcoseba.github.io/ShowQL/

## Core Features
- **Interactive Node Canvas:** Pan and zoom infinite CSS dot-grid with draggable table cards, C#-calculated cubic Bezier SVG relationship lines (`1:1`, `1:N`, `N:M`), crow's-foot markers, and drag-to-connect column ports.
- **Inline Column & Constraint Editor:** Configure data types (with dialect autocomplete), `PK`, `NOT NULL`, `UNIQUE`, `AUTO_INCREMENT`, and `DEFAULT` values directly inside each card, backed by 50-step Undo/Redo history (`Ctrl+Z` / `Ctrl+Y`).
- **Multi-Dialect DDL Compiler:** Compiles the schema graph in real time into `CREATE TABLE` and `ALTER TABLE` scripts for **PostgreSQL**, **SQL Server**, **MySQL**, and **SQLite**, including automatic `N:M` junction table expansion.
- **Schema Diff & Migration Generator:** Parses uploaded or pasted `.sql` baselines, diffs tables/columns/constraints against the current canvas, and emits ordered incremental migration SQL.
- **Zero-Backend Shareable URLs:** Serializes schemas into compact short-key JSON, compresses via `System.IO.Compression.DeflateStream` (chosen over `BrotliStream` for native browser WebAssembly compatibility), and encodes into URL-safe Base64 `#hash` fragments.

## Architecture
- `src/ShowQL.Core` — Pure C# domain models, Undo/Redo state history, SVG Bezier geometry calculator, SQL compilers, DDL parser & diff engine, and URL serializer.
- `src/ShowQL.Client` — Blazor WebAssembly UI, Tailwind CSS v4 styling, reactive services, and minimal pointer/clipboard/hash JS interop.
- `tests/ShowQL.Core.Tests` — Automated xUnit suite covering graph mutations, SVG geometry, 4-dialect DDL compilation, SQL diffing, and URL round-trip compression.

## Local Development
```bash
cd src/ShowQL.Client
npm install
cd ../..
dotnet test
dotnet run --project src/ShowQL.Client