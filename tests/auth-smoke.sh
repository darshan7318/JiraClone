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
expect 200 "$base/api/auth/csrf"
token=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["token"])' < "$tmp/body")
expect 200 "$base/api/projects"
expect 400 -H 'Content-Type: application/json' -d '{"key":"QA","name":"Quality"}' "$base/api/projects"
expect 400 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"key":"!","name":"Invalid"}' "$base/api/projects"
expect 201 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"key":"qa","name":"Quality"}' "$base/api/projects"
id=$(python3 -c 'import json,sys; p=json.load(sys.stdin); assert p["key"]=="QA"; print(p["id"])' < "$tmp/body")
expect 409 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"key":"QA","name":"Duplicate"}' "$base/api/projects"
expect 200 "$base/api/projects/$id"
expect 200 -X PUT -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"name":"Quality Engineering"}' "$base/api/projects/$id"
expect 200 "$base/api/projects/$id"
python3 -c 'import json,sys; assert json.load(sys.stdin)["name"]=="Quality Engineering"' < "$tmp/body"
expect 400 -X POST "$base/api/auth/logout"
expect 200 "$base/api/auth/csrf"
token=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["token"])' < "$tmp/body")
expect 204 -X POST -H "X-XSRF-TOKEN: $token" "$base/api/auth/logout"
expect 401 "$base/api/auth/me"
expect 401 "$base/api/projects"
echo 'Authentication, CSRF and project smoke tests passed.'
