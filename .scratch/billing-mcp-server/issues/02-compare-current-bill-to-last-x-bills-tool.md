# 02: "Compare current bill to last x bills" tool

**What to build:** A second tool, reachable the same way as the first, that lets a client ask how the `Current Bill` compares to however many prior bills they specify. It returns the current bill's grand `Total`, each of the requested prior bills' grand `Total`s individually (tagged by `Month`), and the delta between the current total and the average of those prior totals — so a caller can see both the trend shape and a quick directional signal. Asking for more history than exists doesn't fail; it uses everything available and says so.

**Blocked by:** 01

**Status:** ready-for-agent

- [x] Tool accepts one integer parameter `x` (number of prior bills to compare against), default `3` when omitted.
- [x] If `x` exceeds available prior history (max 11, given 12 months of total data), the tool clamps to the available count and the response indicates that clamping occurred.
- [x] Response includes: the `Current Bill`'s grand `Total`; a list of the previous `x` bills' grand `Total`s, each tagged with its `Month`; the delta (both absolute and percentage) between the current `Total` and the average of those prior totals.
- [x] Response does not break totals down by `RecurringCharge` vs `CallCharge` — grand totals only, per spec.
- [x] Tool's compiled-in `[Description]` (and the `x` parameter's compiled-in description) are deliberately generic placeholders; the real tool-level and parameter-level descriptions are added as a new entry in the existing JSON metadata file from ticket 01, loaded through the same `ListToolsFilter`.
- [x] Test-seam coverage (same in-process host + MCP client from ticket 01): `tools/call` with default `x`, with an explicit `x` within range, and with `x` exceeding available history (asserting the clamp and its note in the response); `tools/list` asserting this tool's description and its `x` parameter's description are the JSON-sourced ones, not the placeholders.
