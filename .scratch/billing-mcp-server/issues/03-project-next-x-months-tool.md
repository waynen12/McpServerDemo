# 03: "Project next x months" tool

**What to build:** A third tool, reachable the same way as the others, that projects likely billing totals for the next several months using a simple linear-regression trend fitted over the trailing 6 months of actual data. The response shows both the historical months the projection is based on and the projected future months, so a caller can sanity-check the trend rather than trust an opaque number.

**Blocked by:** 01

**Status:** ready-for-agent

- [x] Tool accepts one integer parameter `x` (number of future months to project), default `3` when omitted, hard capped at `6`.
- [x] Regression always fits over exactly the trailing 6 months of `Bill.Total` — this window is fixed, not parameterized.
- [x] Response includes: the 6 historical months used as regression input (`Month` + `Total` each); the `x` projected future months (`Month` + projected `Total` each).
- [x] Tool's compiled-in `[Description]` (and the `x` parameter's compiled-in description) are deliberately generic placeholders; the real tool-level and parameter-level descriptions are added as a new entry in the existing JSON metadata file from ticket 01, loaded through the same `ListToolsFilter`.
- [x] Test-seam coverage (same in-process host + MCP client from ticket 01): `tools/call` with default `x`, with an explicit `x` within range, and with `x` above the cap (asserting it's capped at 6); `tools/list` asserting this tool's description and its `x` parameter's description are the JSON-sourced ones, not the placeholders.
