Status: ready-for-agent

# Billing Portal MCP Server (POC)

## Problem Statement

The team wants to demo how an MCP server can expose telecommunications billing-portal features to AI clients (Codex, VS Code + Copilot, MCP Inspector), using the official `ModelContextProtocol` C# SDK over streamable HTTP. There's no working example in this repo yet showing: (a) a real MCP tool server built on ASP.NET Core, (b) tool/parameter descriptions that are loaded dynamically from an external file rather than hardcoded, and (c) believable telecom billing logic (bill comparison, spend projection, call-level drill-down) a customer-facing billing assistant would plausibly need.

## Solution

Build a single-project ASP.NET Core MCP server, using static JSON data standing in for a future database, exposing three tools against one hardcoded business `Customer`'s billing history:

1. Compare the `Current Bill` to the previous *x* bills.
2. Project the next *x* months of billing total using linear regression over the trailing 6 months.
3. Return the most expensive `CallCharge` on the `Current Bill`.

Tool and parameter descriptions are not hardcoded as the "real" text shown to clients: each tool carries a deliberately bare-bones fallback `[Description]`, and the actual descriptions are loaded at request time from a JSON metadata file via a `ListToolsFilter`, so the override is visibly obvious when inspecting `tools/list` output before and after.

## User Stories

1. As a demo presenter, I want to start the server with one command and connect to it from MCP Inspector, so that I can show the tools working live without extra setup.
2. As a demo presenter, I want to connect to the server from Codex CLI, so that I can demo the same tools from a second MCP client.
3. As a demo presenter, I want to connect to the server from VS Code with GitHub Copilot, so that I can demo the same tools from a third MCP client.
4. As a demo presenter, I want the server to require no authentication, so that the demo has no setup friction.
5. As a demo presenter, I want to inspect `tools/list` and see each tool's real description come from an external JSON file rather than from source code, so that I can prove the dynamic-description-loading feature works.
6. As a demo presenter, I want the fixed, compiled-in `[Description]` text to look obviously generic/placeholder, so that the contrast with the JSON-loaded description is unmistakable in the demo.
7. As a billing-portal user, I want to compare my current bill to my last several bills, so that I can tell whether my spending is trending up or down.
8. As a billing-portal user, I want to control how many previous bills I'm compared against, so that I can look at a short-term or longer-term window.
9. As a billing-portal user, when I ask for more prior bills than exist in the data, I want the system to use as much history as it has and tell me it did so, rather than fail outright.
10. As a billing-portal user, I want the comparison to show each prior bill's total individually (not just an average), so that I can see the shape of the trend, not just a single number.
11. As a billing-portal user, I want the comparison to also show how my current total compares to the average of the prior bills I selected, so that I get a quick directional signal.
12. As a billing-portal user, I want a projection of my likely spend for the next few months, so that I can plan my budget.
13. As a billing-portal user, I want to control how many future months are projected, so that I can see a short or slightly longer outlook.
14. As a billing-portal user, I want the projection capped at a sensible number of months, so that I'm not shown an extrapolation so far out it's no longer credible.
15. As a billing-portal user, I want to see the historical monthly totals the projection was based on, alongside the projected months, so that I can sanity-check the trend myself instead of trusting an opaque number.
16. As a billing-portal user, I want to know the single most expensive call on this month's bill, so that I can investigate an unexpected cost.
17. As a billing-portal user, I want the most-expensive-call answer to include when the call happened, which of my company's lines made it, what number was dialled, how long it lasted, and what it cost, so that I have enough detail to act on it (e.g. follow up with the employee who made it).
18. As a billing-portal administrator (future), I want the data model to already distinguish recurring charges from call charges the way our real billing database does, so that moving from static JSON to a real database later doesn't require remodeling the domain.
19. As a billing-portal administrator (future), I want call charges to carry caller name/number directly on the call record, so that a business account with multiple deskphones and mobile lines can be represented without needing a separate lines registry in this POC.
20. As a developer extending this demo later, I want the tool-description JSON file and the billing-data JSON file to be separate concerns, so that editing demo billing data never risks breaking tool metadata and vice versa.
21. As a developer extending this demo later, I want the static billing data loaded once into memory at startup, so that tool calls are fast and the demo doesn't depend on repeated file I/O.
22. As a developer extending this demo later, I want the "current bill" concept defined as "the most recent bill present in the dataset," so that the demo keeps working correctly even as real-world time moves past the seeded data's date range.

## Implementation Decisions

**Hosting & transport**
- Single ASP.NET Core project, target framework `net10.0`.
- `ModelContextProtocol.AspNetCore` package: `AddMcpServer().WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless).WithToolsFromAssembly()`, mapped via `MapMcp()`.
- No authentication/authorization.
- Tool outputs use structured content (`UseStructuredContent = true`) — each tool returns a typed object, not a formatted string.

**Dynamic tool/parameter descriptions**
- Each tool method carries a `[McpServerTool]` + bare-bones placeholder `[Description]` (e.g. "Tool 1 description") as a compiled-in fallback only.
- A JSON metadata file (name/description per tool, plus per-parameter id/description) is loaded by a `ListToolsFilter` registered via `.WithRequestFilters(f => f.AddListToolsFilter(...))`.
- The filter rewrites `Tool.Description` and the `description` field of each matching property in `Tool.InputSchema` for every tool found in the metadata file, after calling `next(...)` to get the base `ListToolsResult` — mirroring the reference sample's approach (`agent-framework-samples/RemoteMcpServer.DynamicTexts`).
- This metadata file is a separate file from the billing dataset (different concerns, independently editable).

**Domain model** (see `GLOSSARY.md`; shape mirrors ADR-0001's intent to track the target `tBill`/`tBillDetails` schema)
- `Customer`: single hardcoded business account with multiple internal lines (deskphones + sales-rep mobiles). No account-switching parameter on any tool.
- `Bill`: `{ Month, Total, LineItems[] }`, one per calendar month.
- `BillLineItem`: two kinds —
  - `RecurringCharge`: a flat Plan Fee, identical amount every month.
  - `CallCharge`: `{ Timestamp, CallerName, CallerNumber, DialledNumber, DurationSeconds, Cost }`. `CallerName`/`CallerNumber` identify which of the Customer's lines placed the call and are carried directly on the row (no separate lines/roster entity in this POC).
- `Current Bill`: the `Bill` with the most recent `Month` present in the dataset — not tied to the real-world current date.
- Static dataset: 12 months of `Bill` data, November 2026 back through December 2025, seeded as a single JSON file. Loaded once into an in-memory singleton repository at startup (no re-reading from disk per request).

**Tool 1 — compare current bill to last *x* bills**
- Input: integer parameter `x`, default `3`.
- If `x` exceeds available prior history (max 11, since there are 12 months total), clamp to the available count and report that clamping happened in the response.
- Output: current bill's grand `Total`; a list of the previous `x` bills' grand `Total`s (each tagged with its `Month`); the delta (absolute and percentage) between the current `Total` and the average of those `x` prior totals. No Recurring/Call breakdown — grand totals only.

**Tool 2 — project next *x* months**
- Always regresses over the trailing 6 months of `Bill.Total` using ordinary least-squares linear regression; the 6-month window is fixed, not parameterized.
- Input: integer parameter `x` (months to project forward), default `3`, hard cap at `6`.
- Output: the 6 historical months used as regression input (`Month` + `Total` each), plus `x` projected future months (`Month` + projected `Total` each).

**Tool 3 — most expensive call this month**
- No input parameters; always operates against the `Current Bill`.
- Output: the single `CallCharge` with the highest `Cost` among the `Current Bill`'s line items, including all its fields (`Timestamp`, `CallerName`, `CallerNumber`, `DialledNumber`, `DurationSeconds`, `Cost`).
- Tie-break on equal max cost: first match encountered: an implementation detail, not a user-facing contract.

## Testing Decisions

- Good tests here call the server the same way a real MCP client would and assert on the MCP protocol response — not on internal C# method return values — since the feature under test includes the transport and filter wiring, not just business logic.
- Single seam: one in-process ASP.NET Core test host (`WebApplicationFactory`/`TestServer` built from the same `Program` configuration the real app uses), driven by the official C# MCP client library issuing real `tools/list` and `tools/call` requests over the in-memory streamable-HTTP transport. No lower seam (e.g. invoking tool methods as plain C#) is used — that would bypass the `ListToolsFilter` and miss the dynamic-description behavior entirely, which is the actual feature being proven out.
- Modules exercised through this seam: tool registration/discovery (`tools/list` shape and descriptions), all three tools' `tools/call` behavior (including the clamp/cap edge cases), and the dynamic-description override end-to-end.
- No prior art for MCP-server tests exists in this repo (greenfield project) — this seam is the new convention going forward for this project, not an existing one being reused.

## Out of Scope

- Authentication/authorization of any kind.
- Multi-customer or customer-switching support (single hardcoded `Customer` only).
- A real database backing the data — static JSON only, though the domain model is deliberately shaped to ease that migration later (ADR-0001).
- A managed "lines" registry/entity separate from `CallCharge.CallerName`/`CallerNumber`.
- Per-category (Recurring vs. Call) breakdown in Tool 1's comparison output.
- Any regression target other than Bill `Total` in Tool 2 (no per-category projection).
- Any client-specific integration code for Codex, VS Code/Copilot, or MCP Inspector — the server is plain streamable HTTP; those clients connect using their own standard MCP configuration, not server-side special-casing.

## Further Notes

- Reference implementation for the dynamic-description mechanism: `agent-framework-samples/RemoteMcpServer.DynamicTexts` (`Program.cs`'s `ListToolsFilter`, `Tools.cs`'s placeholder attributes, `dynamicTexts.json`'s override shape) — confirmed against current `ModelContextProtocol.AspNetCore` docs as still-current API, not deprecated. Note the sample repo's `net11.0` csproj target is a sample-repo artifact, not a real supported target — this project uses `net10.0`.
- Domain vocabulary is authoritative in `GLOSSARY.md`; `docs/adr/0001-mirror-target-billing-schema.md` records why `BillLineItem` has two kinds instead of a generic shape.
- This spec assumes the engineering-skills config written by `/setup-matt-pocock-skills` (local-markdown issue tracker, default triage labels, single-context domain docs).
