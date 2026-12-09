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
# Attachment round-trip, validation and project authorization.
attachments="$project/issues/$issue/attachments"
expect 200 "$attachments"
python3 -c 'import json,sys; assert json.load(sys.stdin)==[]' < "$tmp/body"
printf 'synthetic attachment\000\377' > "$tmp/upload"
expect 400 --data-binary @"$tmp/upload" "$attachments?name=sample.bin"
expect 400 -H "X-XSRF-TOKEN: $token" --data-binary @"$tmp/upload" "$attachments?name=..%2Fsample.bin"
expect 400 -H "X-XSRF-TOKEN: $token" --data-binary '' "$attachments?name=empty.bin"
expect 201 -H "X-XSRF-TOKEN: $token" --data-binary @"$tmp/upload" "$attachments?name=sample.bin"
attachment=$(python3 -c 'import json,sys; d=json.load(sys.stdin); assert d["name"]=="sample.bin"; print(d["id"])' < "$tmp/body")
expect 200 "$attachments"
python3 -c 'import json,sys,os; d=json.load(sys.stdin); assert len(d)==1 and d[0]["id"]==sys.argv[1] and d[0]["size"]==os.path.getsize(sys.argv[2]) and "content" not in d[0]' "$attachment" "$tmp/upload" < "$tmp/body"
expect 200 -D "$tmp/headers" "$attachments/$attachment"
cmp "$tmp/upload" "$tmp/body"
grep -qi '^content-type: application/octet-stream' "$tmp/headers"
grep -qi '^content-disposition: attachment' "$tmp/headers"
grep -qi '^x-content-type-options: nosniff' "$tmp/headers"
grep -qi '^cache-control: no-store' "$tmp/headers"
expect 404 "$base/api/projects/$restricted/issues/$issue/attachments/$attachment"
truncate -s 5242881 "$tmp/oversized"
expect 413 -H "X-XSRF-TOKEN: $token" --data-binary @"$tmp/oversized" "$attachments?name=large.bin"
expect 204 -X PUT -H "X-XSRF-TOKEN: $token" "$project/members/$member"
jar="$memberjar"
expect 200 "$attachments"
expect 200 "$attachments/$attachment"
cmp "$tmp/upload" "$tmp/body"
jar="$adminjar"
expect 204 -X DELETE -H "X-XSRF-TOKEN: $token" "$project/members/$member"
jar="$memberjar"
expect 404 "$attachments"
expect 404 "$attachments/$attachment"
expect 404 --data-binary @"$tmp/upload" "$attachments?name=denied.bin"
jar="$adminjar"
echo 'Attachment round-trip, download headers, validation and authorization smoke tests passed.'
expect 200 "$activity"
python3 -c 'import json,sys; d=json.load(sys.stdin); e=[x for x in d if x["kind"].startswith("Attachment")]; assert len(e)==1 and e[0]["kind"]=="AttachmentAdded" and e[0]["actorName"]==sys.argv[1] and e[0]["previousValue"] is None and e[0]["currentValue"] is None' "$email" < "$tmp/body"

# Project byte quota: nine full-size uploads plus the existing small file fit.
truncate -s 5242880 "$tmp/full"
for n in $(seq 1 9); do
  expect 201 -H "X-XSRF-TOKEN: $token" --data-binary @"$tmp/full" "$attachments?name=quota-$n.bin"
done
expect 409 -H "X-XSRF-TOKEN: $token" --data-binary @"$tmp/full" "$attachments?name=quota-overflow.bin"
expect 200 "$attachments"
python3 -c 'import json,sys; d=json.load(sys.stdin); assert len(d)==10 and sum(x["size"] for x in d)==9*5242880+int(sys.argv[1])' "$(wc -c < "$tmp/upload")" < "$tmp/body"
# Count quota is independent of the byte quota.
for n in $(seq 1 40); do
  expect 201 -H "X-XSRF-TOKEN: $token" --data-binary @"$tmp/upload" "$attachments?name=count-$n.bin"
done
expect 409 -H "X-XSRF-TOKEN: $token" --data-binary @"$tmp/upload" "$attachments?name=count-overflow.bin"
expect 200 "$attachments"
python3 -c 'import json,sys; assert len(json.load(sys.stdin))==50' < "$tmp/body"
echo 'Attachment byte and count quota regression tests passed.'

# Deletion authorization and quota recovery.
expect 400 -X DELETE "$attachments/$attachment"
expect 404 -X DELETE -H "X-XSRF-TOKEN: $token" "$base/api/projects/$restricted/issues/$issue/attachments/$attachment"
expect 204 -X PUT -H "X-XSRF-TOKEN: $token" "$project/members/$member"
jar="$memberjar"
expect 200 "$base/api/auth/csrf"
membertoken=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["token"])' < "$tmp/body")
expect 404 -X DELETE -H "X-XSRF-TOKEN: $membertoken" "$attachments/$attachment"
jar="$adminjar"
expect 204 -X DELETE -H "X-XSRF-TOKEN: $token" "$attachments/$attachment"
expect 404 "$attachments/$attachment"
expect 404 -X DELETE -H "X-XSRF-TOKEN: $token" "$attachments/$attachment"
# Free both a count slot and the remaining small-file bytes.
expect 200 "$attachments"
large=$(python3 -c 'import json,sys; print(next(x["id"] for x in json.load(sys.stdin) if x["size"]==5242880))' < "$tmp/body")
expect 204 -X DELETE -H "X-XSRF-TOKEN: $token" "$attachments/$large"
jar="$memberjar"
expect 201 -H "X-XSRF-TOKEN: $membertoken" --data-binary @"$tmp/full" "$attachments?name=member-owned.bin"
owned=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["id"])' < "$tmp/body")
expect 204 -X DELETE -H "X-XSRF-TOKEN: $membertoken" "$attachments/$owned"
expect 404 "$attachments/$owned"
expect 201 -H "X-XSRF-TOKEN: $membertoken" --data-binary @"$tmp/upload" "$attachments?name=revoked.bin"
owned=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["id"])' < "$tmp/body")
jar="$adminjar"
expect 204 -X DELETE -H "X-XSRF-TOKEN: $token" "$project/members/$member"
jar="$memberjar"
expect 404 -X DELETE -H "X-XSRF-TOKEN: $membertoken" "$attachments/$owned"
jar="$adminjar"
expect 204 -X DELETE -H "X-XSRF-TOKEN: $token" "$attachments/$owned"
expect 200 "$attachments"
python3 -c 'import json,sys; assert len(json.load(sys.stdin))==48' < "$tmp/body"
echo 'Attachment deletion authorization and quota recovery regression tests passed.'
# Across both pages, successful mutations only: 52 uploads and four deletions.
expect 200 "$activity?page=0"
cp "$tmp/body" "$tmp/activity-first"
expect 200 "$activity?page=1"
python3 -c 'import json,sys,collections; d=json.load(open(sys.argv[1]))+json.load(sys.stdin); e=[x for x in d if x["kind"].startswith("Attachment")]; assert collections.Counter(x["kind"] for x in e)=={"AttachmentAdded":52,"AttachmentDeleted":4}; assert collections.Counter((x["kind"],x["actorName"]) for x in e)=={("AttachmentAdded",sys.argv[2]):50,("AttachmentAdded","ci-member@example.invalid"):2,("AttachmentDeleted",sys.argv[2]):3,("AttachmentDeleted","ci-member@example.invalid"):1}; assert all(x["previousValue"] is None and x["currentValue"] is None for x in e)' "$tmp/activity-first" "$email" < "$tmp/body"
echo 'Attachment activity attribution, failed mutation suppression and metadata privacy tests passed.'


# Sprint 07: search validation, literal matching and membership enforcement.
search="$project/issues/search"
expect 200 "$search?q=Updated%20task&pageSize=1"
python3 -c 'import json,sys; d=json.load(sys.stdin); assert d["page"]==0 and d["pageSize"]==1 and len(d["items"])==1 and d["items"][0]["id"]==sys.argv[1]' "$issue" < "$tmp/body"
expect 200 "$search?q=Updated%20task&priority=High"
python3 -c 'import json,sys; assert any(x["id"]==sys.argv[1] for x in json.load(sys.stdin)["items"])' "$issue" < "$tmp/body"
expect 200 "$search?q=%25"
python3 -c 'import json,sys; assert all("%" in x["title"] or "%" in x["description"] for x in json.load(sys.stdin)["items"])' < "$tmp/body"
expect 400 "$search?page=-1"
expect 400 "$search?pageSize=101"
expect 400 "$search?status=99"
expect 400 "$search?type=invalid"
jar="$memberjar"
expect 404 "$search"
jar="$adminjar"
expect 204 -X PUT -H "X-XSRF-TOKEN: $token" "$project/members/$member"
jar="$memberjar"
expect 200 "$search"
expect 404 "$base/api/projects/$restricted/issues/search"
jar="$adminjar"
expect 204 -X DELETE -H "X-XSRF-TOKEN: $token" "$project/members/$member"
echo 'Issue search filtering, validation and project authorization smoke tests passed.'

# Non-vacuous literal matching and deterministic page boundaries.
expect 201 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"title":"Search boundary 100%","type":"Task","priority":"High"}' "$project/issues"
first=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["id"])' < "$tmp/body")
expect 201 -H 'Content-Type: application/json' -H "X-XSRF-TOKEN: $token" -d '{"title":"Search boundary 100x","type":"Task","priority":"High"}' "$project/issues"
second=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["id"])' < "$tmp/body")
expect 200 -D "$tmp/headers" "$search?q=Search%20boundary&pageSize=1"
grep -qi '^cache-control: no-store' "$tmp/headers"
python3 -c 'import json,sys; d=json.load(sys.stdin); assert d["hasMore"] is True and [x["id"] for x in d["items"]]==[sys.argv[1]]' "$second" < "$tmp/body"
expect 200 "$search?q=Search%20boundary&pageSize=1&page=1"
python3 -c 'import json,sys; d=json.load(sys.stdin); assert d["hasMore"] is False and d["page"]==1 and [x["id"] for x in d["items"]]==[sys.argv[1]]' "$first" < "$tmp/body"
expect 200 "$search?q=Search%20boundary&pageSize=1&page=2"
python3 -c 'import json,sys; d=json.load(sys.stdin); assert d["items"]==[] and d["hasMore"] is False' < "$tmp/body"
expect 200 "$search?q=100%25"
python3 -c 'import json,sys; assert [x["id"] for x in json.load(sys.stdin)["items"]]==[sys.argv[1]]' "$first" < "$tmp/body"
expect 200 "$search?q=Search%20boundary&priority=Low"
python3 -c 'import json,sys; assert json.load(sys.stdin)["items"]==[]' < "$tmp/body"
expect 400 "$search?page=10001"
expect 400 "$search?pageSize=0"
expect 400 "$search?q=$(printf 'a%.0s' $(seq 1 201))"
echo 'Search page boundaries, literal percent, cache policy and combined filters passed.'


expect 400 -X POST "$base/api/auth/logout"
expect 200 "$base/api/auth/csrf"
token=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["token"])' < "$tmp/body")
expect 204 -X POST -H "X-XSRF-TOKEN: $token" "$base/api/auth/logout"
expect 401 "$base/api/auth/me"
expect 401 "$base/api/projects"
echo 'Authentication, CSRF and project smoke tests passed.'
