# Code Map

A file-by-file guide to every source file in this repo: what each class/module is responsible for, and how the pieces fit together. Domain vocabulary (`Bill`, `BillLineItem`, `RecurringCharge`, `CallCharge`, `Current Bill`, `Customer`) is defined in [`GLOSSARY.md`](../GLOSSARY.md); the two-kind `BillLineItem` shape is explained in [`docs/adr/0001-mirror-target-billing-schema.md`](adr/0001-mirror-target-billing-schema.md).

## How it fits together

```
Program.cs                  — wires everything up, hosts the MCP server
├── Data/                   — loads the static billing dataset into the domain model
│   ├── BillingRepository.cs
│   └── BillingDatasetDto.cs
├── Domain/                 — the billing vocabulary itself (Bill, BillLineItem, Customer)
│   ├── Bill.cs
│   ├── BillLineItem.cs
│   └── Customer.cs
├── ToolMetadata/            — the dynamic-description mechanism
│   ├── ToolMetadataRepository.cs
│   └── tool-metadata.json
└── Tools/                   — the three MCP tools and their result shapes
    ├── BillingTools.cs
    ├── BillComparisonResult.cs
    └── BillingProjection.cs

tests/McpServerDemo.Tests/
└── BillingToolsEndToEndTests.cs   — the project's single test seam
```

Two singletons are registered in `Program.cs` and injected into tool methods as parameters (the MCP SDK resolves tool method parameters from DI): `BillingRepository` (the billing data) and `ToolMetadataRepository` (the tool/parameter descriptions). Both are loaded once from embedded JSON resources at startup — never re-read from disk per request.

---

## `src/McpServerDemo/Program.cs`

The application entry point and composition root. Responsibilities:

- Registers `BillingRepository` and `ToolMetadataRepository` as singletons, each built via its `LoadFromEmbeddedResource()` factory.
- Configures the MCP server: `AddMcpServer().WithHttpTransport(...)` in `HttpServerSessionMode.Stateless` (no session tracking, no auth), `.WithToolsFromAssembly()` (discovers `[McpServerToolType]` classes — i.e. `BillingTools`), and `MapMcp()` to expose the streamable-HTTP endpoint.
- Implements the dynamic-description mechanism's runtime half: a `ListToolsFilter` registered via `.WithRequestFilters(...)` that runs on every `tools/list` call. It calls `next(...)` to get the SDK's normal result (descriptions still showing each tool's compiled-in placeholder at this point), then for each tool looks it up in the injected `ToolMetadataRepository` and overwrites `tool.Description` and, via the local `ApplyParameterDescriptions` helper, the `description` field of each named parameter inside `tool.InputSchema`'s raw JSON Schema.
- Declares `public partial class Program;` at the bottom — the hook `WebApplicationFactory<Program>` in the test project needs to spin up an in-process copy of this exact app for testing.

## `src/McpServerDemo/Domain/Bill.cs`

Defines `Bill`: one monthly billing statement — `Month` (first day of that billing month), `Total`, and the list of `BillLineItem`s that make it up. `Total` is never set directly; the `Bill.Create(month, lineItems)` factory computes it by summing every line item's `Cost`, so a `Bill`'s total can never drift out of sync with its line items.

## `src/McpServerDemo/Domain/BillLineItem.cs`

Defines the two-kind `BillLineItem` hierarchy that ADR-0001 deliberately mirrors from the target `tBillDetails` schema:

- `BillLineItem` (abstract): just carries `Cost`, the one thing every line item shares.
- `RecurringCharge`: a flat, non-call charge (`Description` + `Cost`) — in this dataset, always the monthly Plan Fee.
- `CallCharge`: a single billed phone call — `Timestamp`, `CallerName`, `CallerNumber`, `DialledNumber`, `DurationSeconds`, `Cost`. `CallerName`/`CallerNumber` identify which of the `Customer`'s internal lines (a deskphone or a sales rep's mobile) placed the call; there's no separate lines registry, so this is carried directly on the row.

## `src/McpServerDemo/Domain/Customer.cs`

Defines `Customer`: just `Name` and `AccountNumber`. The whole demo operates against exactly one hardcoded `Customer` — there's no multi-customer or account-switching concept anywhere in this codebase.

## `src/McpServerDemo/Data/BillingDatasetDto.cs`

The on-disk JSON shape for `Data/billing-data.json`, kept deliberately separate from the `Domain` types so the file format can evolve without touching the domain model. `internal` — nothing outside `Data/` should see these.

- `BillingDatasetDto` / `CustomerDto` / `BillDto`: straightforward mirrors of the JSON structure.
- `BillLineItemDto`: an abstract record using `System.Text.Json`'s polymorphic serialization (`[JsonPolymorphic]` + `[JsonDerivedType]`) keyed on a `"kind"` discriminator (`"recurringCharge"` / `"callCharge"`) in the JSON, so the loader can deserialize a single `LineItems` array into the correct DTO subtype per entry.
- `RecurringChargeDto` / `CallChargeDto`: the two concrete shapes, field-for-field matches of their `Domain` counterparts.

## `src/McpServerDemo/Data/BillingRepository.cs`

The in-memory billing data store and the only thing in the codebase that bridges DTOs to domain types. Responsibilities:

- `LoadFromEmbeddedResource()`: reads `billing-data.json` from the assembly's embedded resources (see the `<EmbeddedResource>` entries in the `.csproj`), deserializes it into `BillingDatasetDto`, then maps every DTO into its `Domain` equivalent (`ToBill`, `ToLineItem`) — this is where `RecurringChargeDto`/`CallChargeDto` become `RecurringCharge`/`CallCharge` via a type switch.
- Exposes the result as `Customer`, `Bills` (all of them), and `CurrentBill` — computed once in the constructor as `bills.MaxBy(bill => bill.Month)`, which is the codebase's one definition of "Current Bill": the most recent month present in the data, regardless of the real-world date.
- Registered as a DI singleton (in `Program.cs`) specifically so this load-and-map work happens exactly once per process, not on every tool call.

## `src/McpServerDemo/Data/billing-data.json`

Not code — the static dataset itself. One `Customer` and 12 months of `Bill`s (December 2025 through November 2026), each with a flat recurring Plan Fee line item plus a handful of `CallCharge` line items spread across different caller names/numbers (deskphones and mobiles), standing in for a future real database per ADR-0001.

## `src/McpServerDemo/ToolMetadata/ToolMetadataRepository.cs`

The data side of the dynamic-description mechanism — the counterpart to `BillingRepository`, but for tool metadata instead of billing data. Responsibilities:

- `LoadFromEmbeddedResource()`: reads `tool-metadata.json` from its own embedded resource (deliberately separate from `billing-data.json` — editing demo billing data should never risk breaking tool descriptions, or vice versa), and builds two lookup dictionaries: tool name → description, and tool name → (parameter name → description).
- `TryGetDescription` / `TryGetParameterDescriptions`: the read API `Program.cs`'s `ListToolsFilter` calls for every tool on every `tools/list` request.
- The private `ToolMetadataFileDto` / `ToolMetadataEntryDto` records are this file's own on-disk JSON shape — kept local to this file since nothing else needs them.

## `src/McpServerDemo/ToolMetadata/tool-metadata.json`

Not code — the external file that holds each tool's *real* description and each parameter's *real* description, keyed by tool name. This is what `ListToolsFilter` reads to override the deliberately bare-bones placeholders compiled into `BillingTools.cs` (e.g. `"Tool 1 description"` → the actual polished text here). Editing this file changes what MCP clients see in `tools/list` without touching any C# source.

## `src/McpServerDemo/Tools/BillComparisonResult.cs`

The structured-content result type for the "compare" tool: `CurrentBillTotal`, the list of `PriorBillTotal`s actually used, `AveragePriorTotal`, the delta against that average (`DeltaAbsolute` + `DeltaPercentage`), and `WasClamped`/`ClampNote` to report when the requested `x` had to be adjusted (either because it exceeded available history or because it was below the minimum of 1). `PriorBillTotal` is a small companion record: one prior `Bill`'s `Total`, tagged by its `Month`.

## `src/McpServerDemo/Tools/BillingProjection.cs`

The structured-content result type for the "project" tool: `HistoricalMonths` (the trailing-6-month window the regression was fitted on) and `ProjectedMonths` (the future months it predicts) — both lists of the same small `MonthlyTotal(Month, Total)` record, so a caller can plot history and projection side by side.

## `src/McpServerDemo/Tools/BillingTools.cs`

The `[McpServerToolType]` class holding all three MCP tools. Each tool method takes `BillingRepository` as a DI-injected parameter (the SDK resolves it from the service container per call) and returns structured content (`UseStructuredContent = true`). Every method's compiled-in `[Description]` is a deliberate placeholder (e.g. `"Tool 1 description"`) — the real text clients see comes from `tool-metadata.json` via the filter in `Program.cs`, not from these attributes.

- **`MostExpensiveCallThisMonth`**: no parameters. Takes the `CurrentBill`'s `CallCharge` line items and returns the one with the highest `Cost` (`MaxBy`); throws if the current bill has no calls at all (shouldn't happen with this dataset).
- **`CompareCurrentBillToLastXBills(x = 3)`**: builds the list of all bills other than the current one, sorted newest-first; clamps the requested `x` into `[1, priorBillsAvailable.Count]` via `Math.Clamp` (the fix for the ticket-05 crash — previously only the upper bound was enforced, so `x = 0` produced an empty list and `.Average()` threw); takes that many, computes the average, the absolute/percentage delta vs. the current total, and sets `WasClamped`/`ClampNote` when the requested and effective `x` differ, distinguishing the "too high" and "too low" cases in the note text.
- **`ProjectNextXMonths(x = 3)`**: clamps `x` into `[0, 6]`; takes the trailing 6 months of `Bill`s; fits a line through them via the private `FitLinearTrend` helper; projects `x` months forward from the last historical month by evaluating that line at each future month index.
- **`FitLinearTrend`** (private): ordinary least squares over the 6 historical points, using month index (`0..5`) as the x-axis and `Bill.Total` as y. Returns `(slope, intercept)` as `double`s; callers convert back to `decimal` when producing a projected total. This is the only non-trivial math in the codebase and is intentionally kept as a small private helper rather than a separate class, since nothing else uses it.

## `tests/McpServerDemo.Tests/BillingToolsEndToEndTests.cs`

The project's single test seam (per the spec's explicit testing decision: one in-process seam, no lower-level unit tests of the tool methods directly, because that would bypass the `ListToolsFilter` and miss the dynamic-description behavior entirely). Mechanics:

- Spins up a `WebApplicationFactory<Program>` — an in-process copy of the real app, same `Program` configuration — and connects to it with the official MCP C# client (`McpClient`) over an `HttpClientTransport` in streamable-HTTP mode. The client is created lazily once per test instance (`Lazy<Task<McpClient>>`) and disposed in `DisposeAsync` along with the factory.
- Asserts entirely on MCP protocol responses (`tools/list` results, `tools/call` structured content deserialized back into the `Tools/` result records) — never on internal method return values — because the behavior under test includes the transport and filter wiring, not just the business logic.
- Covers, per tool: that `tools/list` returns the JSON-sourced description (and, for the two parameterized tools, the JSON-sourced parameter description) rather than the compiled-in placeholder; and `tools/call` for the default case, an explicit in-range `x`, and each tool's edge case (`x` exceeding history, `x = 0`, negative `x` for compare; `x` above the cap for project). The expected numeric assertions (e.g. the regression's exact projected totals) were independently verified against the raw dataset, not just copied from a first run.
