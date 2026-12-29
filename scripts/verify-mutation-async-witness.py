"""Reject an async mutation run unless the pre-cancelled-token witness is killed."""
import json
import pathlib
import sys

out = pathlib.Path(sys.argv[1])
reports = list(out.rglob("mutation-report.json"))
if len(reports) != 1:
    raise SystemExit("Expected exactly one mutation report.")
data = json.loads(reports[0].read_text(encoding="utf-8-sig"))
files = [v for k, v in data["files"].items() if k.replace("\\", "/").endswith("/Result.cs")]
if len(files) != 1:
    raise SystemExit("Expected a single Result.cs in report.")
source = files[0]["source"].splitlines()
candidates = []
for m in files[0]["mutants"]:
    loc = m["location"]["start"]["line"]
    # This first guard is exercised by TryAsync_WithCancelledToken_ShouldThrowWithoutRunningTheDelegate.
    if loc == 262 and "cancellationToken.ThrowIfCancellationRequested();" in source[loc - 1] and m.get("replacement") == ";":
        candidates.append(m)
if len(candidates) != 1 or candidates[0]["status"] != "Killed":
    raise SystemExit(f"Pre-cancellation witness not verified: {[(m['id'], m['status']) for m in candidates]}")
print(f"Verified killed pre-cancellation witness: {candidates[0]['id']}")
