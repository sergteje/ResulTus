"""Summarize a real Stryker JSON pilot without inventing a package-wide score."""
import collections
import json
import pathlib
import sys


def summarize(output: pathlib.Path) -> dict:
    reports = list(output.rglob("mutation-report.json"))
    html = list(output.rglob("mutation-report.html"))
    if len(reports) != 1 or len(html) != 1:
        raise ValueError("Expected exactly one JSON report and one HTML report.")
    report = json.loads(reports[0].read_text(encoding="utf-8-sig"))
    files = report["files"]
    if not files:
        raise ValueError("No source files in report.")
    statuses = collections.Counter()
    killed = []
    for path, data in files.items():
        for mutant in data["mutants"]:
            status = mutant["status"]
            statuses[status] += 1
            if status == "Killed":
                killed.append({"file": path, "id": mutant["id"], "mutator": mutant.get("mutatorName"),
                               "replacement": mutant.get("replacement"), "location": mutant.get("location")})
    if not statuses or not killed:
        raise ValueError("Pilot must observe at least one mutation killed by its tests.")
    # Do not silently score timeouts/compile errors as ordinary kills; preserve all raw categories.
    return {"scope": "ResulTus:Error.cs only", "statusCounts": dict(sorted(statuses.items())),
            "killedExample": killed[0], "jsonReport": str(reports[0].relative_to(output)),
            "htmlReport": str(html[0].relative_to(output))}


if __name__ == "__main__":
    try:
        output = pathlib.Path(sys.argv[1])
        summary = summarize(output)
        rendered = json.dumps(summary, indent=2)
        (output / "pilot-summary.json").write_text(rendered + "\n", encoding="utf-8")
        print(rendered)
    except (IndexError, KeyError, TypeError, ValueError, OSError) as exc:
        sys.exit(f"Invalid mutation evidence: {exc}")
