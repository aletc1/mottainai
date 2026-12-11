#!/usr/bin/env bash
# Fails when a path that must never be versioned is passed in (staged or tracked), even if it was added with `git add -f`:
# raw bank dumps and key material. .gitignore is the first line of defence; this is the second.
set -euo pipefail

status=0
for path in "$@"; do
  case "$path" in
    .spike-data/* | */.spike-data/* | *.pem | *.key | *.crt | *.pfx | *.p12)
      echo "Forbidden path (bank data or key material): $path" >&2
      status=1
      ;;
  esac
done

exit "$status"
