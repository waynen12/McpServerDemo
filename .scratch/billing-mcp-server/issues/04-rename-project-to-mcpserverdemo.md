# 04: Rename the project/solution from BillingMcpServer to McpServerDemo

**What to build:** No behavior change — the server still runs the same way and all three tools still work identically. The project, solution, test project, and any internal namespaces currently named `BillingMcpServer` are renamed to `McpServerDemo` so the code matches the repo's actual name instead of a name chosen before the repo's identity was settled.

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [ ] `BillingMcpServer.slnx` renamed to `McpServerDemo.slnx` (and updated to reference the renamed project paths).
- [ ] `src/BillingMcpServer/` directory and `BillingMcpServer.csproj` renamed to `src/McpServerDemo/` and `McpServerDemo.csproj`.
- [ ] `tests/BillingMcpServer.Tests/` directory and `BillingMcpServer.Tests.csproj` renamed to `tests/McpServerDemo.Tests/` and `McpServerDemo.Tests.csproj`, including its project reference to the renamed main project.
- [ ] Any `BillingMcpServer` namespace declarations/usings in source and test files updated to `McpServerDemo`.
- [ ] `launchSettings.json` and any assembly-name/root-namespace properties in the `.csproj` files updated to match, if they hardcode the old name.
- [ ] Solution builds and the full existing test suite passes after the rename, with no behavioral changes.
