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
    outside_scope = collections.Counter()
    for path, data in files.items():
        for mutant in data["mutants"]:
            status = mutant["status"]
            if pathlib.PurePosixPath(path.replace("\\", "/")).name != "Result.cs":
                outside_scope[status] += 1
                continue
            statuses[status] += 1
            if status == "Killed":
                killed.append({"file": path, "id": mutant["id"], "mutator": mutant.get("mutatorName"),
                               "replacement": mutant.get("replacement"), "location": mutant.get("location")})
    if not statuses:
        raise ValueError("No scoped Result.cs mutations in the report.")
    # Do not silently score timeouts/compile errors as ordinary kills; preserve all raw categories.
    return {"scope": "ResulTus:Result.cs only; ResultTests.cs; xUnit 2.9.3", "statusCounts": dict(sorted(statuses.items())),
            "outsideScopeStatusCounts": dict(sorted(outside_scope.items())),
            "killedExample": killed[0] if killed else None, "jsonReport": str(reports[0].relative_to(output)),
            "htmlReport": str(html[0].relative_to(output))}


if __name__ == "__main__":
    try:
        output = pathlib.Path(sys.argv[1])
        summary = summarize(output)
        rendered = json.dumps(summary, indent=2)
        (output / "pilot-summary.json").write_text(rendered + "\n", encoding="utf-8")
        print(rendered)
        if not summary["killedExample"]:
            raise ValueError("Unit Result pilot must observe at least one scoped mutation killed by its tests.")
    except (IndexError, KeyError, TypeError, ValueError, OSError) as exc:
        sys.exit(f"Invalid mutation evidence: {exc}")
