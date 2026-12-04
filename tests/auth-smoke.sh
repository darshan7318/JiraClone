#!/usr/bin/env bash
set -euo pipefail
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
base=http://localhost:5080
jar="$tmp/cookies"
email=ci-admin@example.invalid
password="${CI_BOOTSTRAP_PASSWORD:?missing ephemeral test password}"
expect() {
  local expected=$1; shift
  local actual
  actual=$(curl -sS -o "$tmp/body" -w '%{http_code}' -b "$jar" -c "$jar" "$@")
  if [[ "$actual" != "$expected" ]]; then echo "Expected HTTP $expected, got $actual"; exit 1; fi
}
touch "$jar"
expect 401 "$base/api/auth/me"
expect 400 -H 'Content-Type: application/json' -d '{}' "$base/api/auth/login"
expect 200 "$base/api/auth/csrf"
token=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["token"])' < "$tmp/body")
payload=$(python3 -c 'import json,sys; print(json.dumps(dict(email=sys.argv[1],password=sys.argv[2])))' "$email" "$password")
expect 200 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d "$payload" "$base/api/auth/login"
expect 200 "$base/api/auth/me"
python3 -c 'import json,sys; assert json.load(sys.stdin)["administrator"] is True' < "$tmp/body"
expect 400 -X POST "$base/api/auth/logout"
expect 200 "$base/api/auth/csrf"
token=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["token"])' < "$tmp/body")
expect 204 -X POST -H "X-XSRF-TOKEN: $token" "$base/api/auth/logout"
expect 401 "$base/api/auth/me"
echo 'Authentication and CSRF smoke tests passed.'
