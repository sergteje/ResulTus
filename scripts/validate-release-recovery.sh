#!/usr/bin/env bash
# Validate immutable original batch files and receipt labels before any recovery writes.
# No network, credentials, or publication; stdout is the one GitHub matrix output.
set -euo pipefail

candidate="$1"
receipts="$2"
test -d "$candidate"
test -f "$receipts"
test ! -L "$receipts"
receipts="$(realpath "$receipts")"
cd "$candidate"

test -z "$(find . -type l -print -quit)"
sha256sum --strict --check SHA256SUMS >&2
# The original batch-pack step wrote the complete canonical file digest list.
# Reject additional unpacked files and ensure none in the list are missing.
diff -u SHA256SUMS <(find . -type f ! -name SHA256SUMS -print0 | sort -z | xargs -0 sha256sum) >&2
test -f plan.tsv
test -f batch-dependencies.tsv
test -f prerequisites.tsv

awk -F '\t' '
  NF != 3 || $1 !~ /^ResulTus(\.[A-Za-z0-9]+)*$/ ||
    $2 !~ /^[0-9]+\.[0-9]+\.[0-9]+(-[A-Za-z0-9.-]+)?$/ ||
    ($3 != "wait" && $3 != "none") || seen[tolower($1)]++ { exit 1 }
  END { if (NR < 1 || NR > 25) exit 1 }
' plan.tsv

while IFS=$'\t' read -r package version barrier; do
  test -s "$package/$package.$version.nupkg"
  test -s "$package/release-notes.md"
done < plan.tsv

# Exact order and one successful new Created receipt per member. No missing,
# duplicate, already-present, unknown, or failed-symbol receipt can pass.
diff -u <(
  printf 'package\tversion\treceipt\toutcome\n'
  awk -F '\t' 'BEGIN { OFS="\t" } { print $1,$2,"created","success" }' plan.tsv
) "$receipts" >&2

# The candidate's transitive prerequisite proof rows must refer to earlier
# members with exactly their planned version. Reject malformed or repeated rows.
awk -F '\t' '
  NR == FNR { pos[$1] = NR; version[$1] = $2; next }
  NF != 3 || !($1 in pos) || !($2 in pos) ||
    pos[$2] >= pos[$1] || version[$2] != $3 || seen[$1 SUBSEP $2]++ { exit 1 }
' plan.tsv batch-dependencies.tsv

matrix="$(jq -Rsc 'split("\n") | map(select(length > 0) | split("\t") | {package:.[0],version:.[1]}) | {include:.}' plan.tsv)"
echo "matrix=$matrix"
