# 01: Scaffold, domain model, dynamic-description plumbing, and the "most expensive call" tool

**What to build:** A running MCP server that a client (MCP Inspector, Codex, or VS Code + Copilot) can connect to over streamable HTTP with no authentication, list tools on, and call. Exactly one working tool exists today — "most expensive call this month" — which returns the single costliest `CallCharge` on the `Current Bill` for the hardcoded `Customer`, as structured content. Inspecting `tools/list` shows this tool's real description coming from an external JSON file, not from the compiled-in placeholder text in source — proving the dynamic-description mechanism this whole demo exists to showcase.

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [ ] ASP.NET Core project targeting `net10.0`, using `ModelContextProtocol.AspNetCore`, configured with `AddMcpServer().WithHttpTransport(... SessionMode = HttpServerSessionMode.Stateless).WithToolsFromAssembly()` and `MapMcp()`. No authentication.
- [ ] Domain model types exist per `GLOSSARY.md`: `Customer`, `Bill` (`Month`, `Total`, `LineItems`), `BillLineItem` with two kinds `RecurringCharge` and `CallCharge` (`Timestamp`, `CallerName`, `CallerNumber`, `DialledNumber`, `DurationSeconds`, `Cost`).
- [ ] Static JSON dataset seeded for the single hardcoded `Customer`: 12 months of `Bill` data, November 2026 back through December 2025, including a flat monthly `RecurringCharge` (Plan Fee, same amount every month) and a plausible spread of `CallCharge`s per month across multiple caller names/numbers (deskphones + mobiles).
- [ ] Dataset is loaded once into an in-memory singleton repository at application startup — no per-request file re-reads.
- [ ] `Current Bill` is defined as the `Bill` with the most recent `Month` in the dataset (not tied to the real-world system clock).
- [ ] "Most expensive call this month" tool: no input parameters, returns the `Current Bill`'s highest-`Cost` `CallCharge` with all its fields, as structured content (`UseStructuredContent = true`).
- [ ] This tool's compiled-in `[Description]` attribute is a deliberately generic/placeholder string, visibly different from its real description.
- [ ] A JSON metadata file (separate from the billing dataset) holds this tool's real description, wired in via a `ListToolsFilter` (`WithRequestFilters(f => f.AddListToolsFilter(...))`) that rewrites `Tool.Description` on the `ListToolsResult` after calling `next(...)`.
- [ ] A single in-process test host (`WebApplicationFactory`/`TestServer` built from the app's real `Program` configuration), driven by the official MCP C# client library, exists as the project's one test seam. It is used to: (a) call `tools/list` and assert the returned description for this tool is the JSON-sourced one, not the placeholder; (b) call `tools/call` for this tool and assert the correct `CallCharge` is returned.
