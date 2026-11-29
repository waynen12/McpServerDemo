# 05: Fix compare-bills tool crash when x is zero or negative

**What to build:** The "compare current bill to last x bills" tool currently crashes with an unhandled `InvalidOperationException` if a client passes `x=0` (or a negative value) — the upper-bound clamp against available history never triggers in that case, so `priorBillTotals` ends up empty and `.Average()` throws. The tool should behave consistently at both ends of the range: just as `x` greater than available history clamps down and reports it, `x` less than 1 should clamp up to 1 and report it, so the tool never crashes on client-supplied input and always returns a valid comparison.

**Blocked by:** None (can start immediately)

**Status:** ready-for-agent

- [x] `x` is clamped to the range `[1, availableHistoryCount]` (currently only the upper bound is enforced).
- [x] When `x` is clamped at either end (too low or too high), the response reports that clamping occurred, reusing the existing clamp-note mechanism rather than introducing a second one.
- [x] Calling the tool with `x=0` or a negative `x` no longer throws; it returns a valid comparison against at least 1 prior bill.
- [x] Test-seam coverage (same in-process host + MCP client used by the existing tests): `tools/call` with `x=0` and with a negative `x`, asserting no exception is thrown, the result compares against the clamped-up count, and the response notes the clamp.
