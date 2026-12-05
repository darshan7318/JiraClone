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
member_payload=$(python3 -c 'import json,sys; print(json.dumps(dict(email="ci-member@example.invalid",password=sys.argv[1])))' "$password")
expect 201 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d "$member_payload" "$base/api/users"
member=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["id"])' < "$tmp/body")
expect 409 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d "$member_payload" "$base/api/users"
expect 201 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"key":"SEC","name":"Restricted"}' "$base/api/projects"
restricted=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["id"])' < "$tmp/body")
expect 204 -X PUT -H "X-XSRF-TOKEN: $token" "$base/api/projects/$id/members/$member"
expect 204 -X PUT -H "X-XSRF-TOKEN: $token" "$base/api/projects/$id/members/$member"
adminjar="$jar"
admintoken="$token"
jar="$tmp/member-cookies"
touch "$jar"
expect 200 "$base/api/auth/csrf"
token=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["token"])' < "$tmp/body")
expect 200 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d "$member_payload" "$base/api/auth/login"
expect 200 "$base/api/auth/me"
python3 -c 'import json,sys; assert json.load(sys.stdin)["administrator"] is False' < "$tmp/body"
expect 200 "$base/api/projects"
python3 -c 'import json,sys; assert [p["id"] for p in json.load(sys.stdin)]==[sys.argv[1]]' "$id" < "$tmp/body"
expect 200 "$base/api/projects/$id"
expect 404 "$base/api/projects/$restricted"
expect 403 "$base/api/users"
expect 403 "$base/api/projects/$id/members"
expect 403 -X PUT "$base/api/projects/$restricted/members/$member"
memberjar="$jar"
jar="$adminjar"
token="$admintoken"
expect 204 -X DELETE -H "X-XSRF-TOKEN: $token" "$base/api/projects/$id/members/$member"
jar="$memberjar"
expect 404 "$base/api/projects/$id"
expect 200 "$base/api/projects"
python3 -c 'import json,sys; assert json.load(sys.stdin)==[]' < "$tmp/body"
jar="$adminjar"
token="$admintoken"
project="$base/api/projects/$id"
expect 201 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"title":"Regression task","type":"Task","priority":"Medium"}' "$project/issues"
issue=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["id"])' < "$tmp/body")
expect 200 "$project/backlog"
python3 -c 'import json,sys; assert any(i["id"]==sys.argv[1] for i in json.load(sys.stdin))' "$issue" < "$tmp/body"
expect 201 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"name":"Regression sprint"}' "$project/sprints"
sprint=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["id"])' < "$tmp/body")
expect 204 -X PUT -H "X-XSRF-TOKEN: $token" "$project/sprints/$sprint/issues/$issue"
expect 200 "$project/backlog"
python3 -c 'import json,sys; assert not json.load(sys.stdin)' < "$tmp/body"
expect 200 -X PATCH -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"state":"Active"}' "$project/sprints/$sprint/state"
expect 200 "$project/summary"
python3 -c 'import json,sys; d=json.load(sys.stdin); assert d["total"]==1 and d["done"]==0 and d["activeSprint"]["id"]==sys.argv[1] and sum(x["count"] for x in d["sprintCounts"])==1' "$sprint" < "$tmp/body"
expect 200 -X PATCH -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"state":"Closed"}' "$project/sprints/$sprint/state"
expect 409 -X DELETE -H "X-XSRF-TOKEN: $token" "$project/sprints/$sprint/issues/$issue"
expect 200 "$project/backlog"
python3 -c 'import json,sys; assert any(i["id"]==sys.argv[1] for i in json.load(sys.stdin))' "$issue" < "$tmp/body"
expect 200 -X PATCH -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"status":"Done"}' "$project/issues/$issue/status"
expect 200 "$project/summary"
python3 -c 'import json,sys; d=json.load(sys.stdin); assert d["done"]==1 and d["activeSprint"] is None' < "$tmp/body"
expect 200 "$project/backlog"
python3 -c 'import json,sys; assert not json.load(sys.stdin)' < "$tmp/body"
activity="$project/issues/$issue/activity"
expect 200 "$activity"
python3 -c 'import json,sys; d=json.load(sys.stdin); assert len(d)==2 and d[1]["kind"]=="Created" and d[0]["kind"]=="StatusChanged" and d[0]["previousValue"]=="Todo" and d[0]["currentValue"]=="Done" and d[0]["actorId"] and d[0]["issueId"]==sys.argv[1]' "$issue" < "$tmp/body"
expect 200 -X PATCH -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"status":"Done"}' "$project/issues/$issue/status"
expect 200 "$activity"
python3 -c 'import json,sys; assert len(json.load(sys.stdin))==2' < "$tmp/body"
expect 200 "$activity?page=1"
python3 -c 'import json,sys; assert json.load(sys.stdin)==[]' < "$tmp/body"
expect 200 -X PUT -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"title":"Updated task","description":"Updated description","priority":"High"}' "$project/issues/$issue"
expect 200 "$activity"
python3 -c 'import json,sys; d=json.load(sys.stdin); events={x["kind"]:x for x in d}; assert len(d)==5 and events["TitleChanged"]["currentValue"]=="Updated task" and events["PriorityChanged"]["previousValue"]=="Medium" and events["PriorityChanged"]["currentValue"]=="High" and events["DescriptionChanged"]["currentValue"] is None' < "$tmp/body"
expect 200 -X PUT -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"title":"Updated task","description":"Updated description","priority":"High"}' "$project/issues/$issue"
expect 200 "$activity"
python3 -c 'import json,sys; assert len(json.load(sys.stdin))==5' < "$tmp/body"
# Regrant membership before assignment; verify actor and assignment history.
expect 204 -X PUT -H "X-XSRF-TOKEN: $token" "$project/members/$member"
assignment=$(python3 -c 'import json,sys; print(json.dumps(dict(title="Updated task",description="Updated description",priority="High",assigneeId=sys.argv[1])))' "$member")
expect 200 -X PUT -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d "$assignment" "$project/issues/$issue"
expect 200 "$activity"
python3 -c 'import json,sys; d=json.load(sys.stdin); assert len(d)==6; e=d[0]; assert e["kind"]=="AssigneeChanged" and e["currentValue"]==sys.argv[1] and e["previousValue"] is None; assert all(x["actorName"]==sys.argv[2] for x in d)' "$member" "$email" < "$tmp/body"
jar="$memberjar"
expect 200 "$activity"
jar="$adminjar"
expect 204 -X DELETE -H "X-XSRF-TOKEN: $token" "$project/members/$member"
expect 400 "$activity?page=-1"
expect 404 "$base/api/projects/$restricted/issues/$issue/activity"
jar="$memberjar"
expect 404 "$activity"
jar="$adminjar"
echo 'Activity history, duplicate suppression, pagination and project isolation smoke tests passed.'
echo 'Issue, sprint lifecycle, backlog and summary smoke tests passed.'
comments="$project/issues/$issue/comments"
expect 200 "$comments"
python3 -c 'import json,sys; assert json.load(sys.stdin)==[]' < "$tmp/body"
expect 400 -H 'Content-Type: application/json' -d '{"body":"No token"}' "$comments"
expect 400 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"body":"   "}' "$comments"
expect 200 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"body":"  Regression comment  "}' "$comments"
comment=$(python3 -c 'import json,sys; d=json.load(sys.stdin); assert d["body"]=="Regression comment" and d["authorId"] and d["issueId"]==sys.argv[1]; print(d["id"])' "$issue" < "$tmp/body")
expect 200 "$comments?page=0"
python3 -c 'import json,sys; d=json.load(sys.stdin); assert len(d)==1 and d[0]["id"]==sys.argv[1] and d[0]["authorName"] and d[0]["authorName"]!=d[0]["authorId"]' "$comment" < "$tmp/body"
expect 200 "$comments?page=1"
python3 -c 'import json,sys; assert json.load(sys.stdin)==[]' < "$tmp/body"
# Fill one complete page plus one overflow row; verify exact newest-first order.
printf '%s\n' "$comment" > "$tmp/comment-ids"
for n in $(seq 1 50); do
  expect 200 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d "{\"body\":\"Ordering regression $n\"}" "$comments"
  python3 -c 'import json,sys; print(json.load(sys.stdin)["id"])' < "$tmp/body" >> "$tmp/comment-ids"
done
expect 200 "$comments?page=0"
python3 -c 'import json,sys; expected=open(sys.argv[1]).read().splitlines()[::-1]; assert [c["id"] for c in json.load(sys.stdin)]==expected[:50]' "$tmp/comment-ids" < "$tmp/body"
expect 200 "$comments?page=1"
python3 -c 'import json,sys; expected=open(sys.argv[1]).read().splitlines()[::-1]; assert [c["id"] for c in json.load(sys.stdin)]==expected[50:]' "$tmp/comment-ids" < "$tmp/body"
expect 200 "$comments?page=2"
python3 -c 'import json,sys; assert json.load(sys.stdin)==[]' < "$tmp/body"
echo 'Chronological comment ordering and full page boundary tests passed.'
expect 404 "$base/api/projects/$restricted/issues/$issue/comments"
jar="$memberjar"
expect 404 "$comments"
expect 404 -H 'Content-Type: application/json' -d '{"body":"Unauthorized"}' "$comments"
jar="$adminjar"
echo 'Comment persistence, validation, pagination and project isolation smoke tests passed.'
expect 400 -X POST "$base/api/auth/logout"
expect 200 "$base/api/auth/csrf"
token=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["token"])' < "$tmp/body")
expect 204 -X POST -H "X-XSRF-TOKEN: $token" "$base/api/auth/logout"
expect 401 "$base/api/auth/me"
expect 401 "$base/api/projects"
echo 'Authentication, CSRF and project smoke tests passed.'
