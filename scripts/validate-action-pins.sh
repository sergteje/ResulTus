#!/usr/bin/env bash
# GitHub rejects malformed action references at job setup, after YAML parsing.
# Require every remote action/workflow reference to use a full 40-hex commit.
set -euo pipefail
awk '
  /^[[:space:]]*(-[[:space:]]+)?uses:[[:space:]]*/ {
    ref = $0
    sub(/^[[:space:]]*(-[[:space:]]+)?uses:[[:space:]]*/, "", ref)
    sub(/[[:space:]].*$/, "", ref)
    if (ref ~ /^\.\//) next
    n = split(ref, parts, "@")
    if (n != 2 || length(parts[2]) != 40 || parts[2] !~ /^[0-9a-f]+$/) {
      print FILENAME ":" FNR ": invalid remote action commit pin: " ref > "/dev/stderr"
      failed = 1
    }
  }
  END { exit failed }
' "$@"
