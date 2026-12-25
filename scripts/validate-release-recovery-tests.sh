#!/usr/bin/env bash
# Offline fixtures; no uploads, tags or credentials.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
tmp="$(mktemp -d)"
trap 'rm -rf -- "$tmp"' EXIT
cd "$tmp"
mkdir -p candidate/{ResulTus,ResulTus.Mapper}
printf 'ResulTus\t1.0.0\twait\nResulTus.Mapper\t2.0.0\tnone\n' > candidate/plan.tsv
printf 'ResulTus.Mapper\tResulTus\t1.0.0\n' > candidate/batch-dependencies.tsv
touch candidate/prerequisites.tsv
printf 'original' > candidate/ResulTus/ResulTus.1.0.0.nupkg
printf 'original' > candidate/ResulTus.Mapper/ResulTus.Mapper.2.0.0.nupkg
printf 'notes\n' | tee candidate/{ResulTus,ResulTus.Mapper}/release-notes.md >/dev/null
printf 'package\tversion\treceipt\toutcome\nResulTus\t1.0.0\tcreated\tsuccess\nResulTus.Mapper\t2.0.0\tcreated\tsuccess\n' > receipts.tsv
seal() { (cd candidate && find . -type f ! -name SHA256SUMS -print0 | sort -z | xargs -0 sha256sum > SHA256SUMS); }
verify() { bash "$root/scripts/validate-release-recovery.sh" candidate receipts.tsv; }
reject() { if verify >/dev/null 2>&1; then echo "Unsafe recovery accepted: $1" >&2; exit 1; fi; }
seal
verify | grep -Fx 'matrix={"include":[{"package":"ResulTus","version":"1.0.0"},{"package":"ResulTus.Mapper","version":"2.0.0"}]}'
cp receipts.tsv good.tsv
sed -i 's/created/already-present/' receipts.tsv
reject duplicate
cp good.tsv receipts.tsv
sed -i '$d' receipts.tsv
reject missing-receipt
cp good.tsv receipts.tsv
sed -i '$s/success/failure/' receipts.tsv
reject failed-symbol
cp good.tsv receipts.tsv
echo altered >> candidate/ResulTus/ResulTus.1.0.0.nupkg
reject altered-package
printf original > candidate/ResulTus/ResulTus.1.0.0.nupkg
touch candidate/unknown
reject unrecorded-file
rm candidate/unknown
printf 'ResulTus\tResulTus.Mapper\t2.0.0\n' > candidate/batch-dependencies.tsv
seal
reject reversed-dependency
echo 'Release recovery fixtures passed.'
