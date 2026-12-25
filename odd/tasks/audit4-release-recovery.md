# Release batch recovery (#195)

The first batch ran on main commit ddb0be3e9b7834633e1201eaa3b6ed57d8d49fbc,
workflow run 51797900994 attempt 1. Packing and public publication succeeded; public
verification jobs failed at setup due to a truncated checkout action commit pin.

Correct the pin and guard every remote workflow/action reference with a 40-hex
check. Add an explicitly opted-in, read-only recovery gate for a fully successful
original publication. It validates exact immutable run/candidate/receipt metadata,
hashes and all Created receipts, reuses original commit verification logic, and
requires original exact package and selected prerequisite proofs before GitHub mirror
and finalization. Recovery must not be able to publish to NuGet.org, grant OIDC,
repack, move tags, or implicitly run after ordinary merges.

Validation: actionlint, checked action pins, malformed-pin negative test, offline
receipt/digest/dependency fixtures, and the original candidate 17853925672 and
receipt 17853333874 ZIPs (matching GitHub SHA256; all ten validated). Actual public
verification and finalization are only after a separately reviewed recovery manifest.
