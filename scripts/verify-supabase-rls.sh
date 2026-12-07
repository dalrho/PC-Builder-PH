#!/usr/bin/env bash
set -euo pipefail

# Focused smoke test for the project's public catalog and owner-only saved builds.
# Uses only a public Supabase key and two ordinary user access tokens. Never use
# a service-role key here.

required=(SUPABASE_URL SUPABASE_PUBLISHABLE_KEY USER_A_ID USER_A_ACCESS_TOKEN USER_B_ID USER_B_ACCESS_TOKEN)
for name in "${required[@]}"; do
  if [[ -z "${!name:-}" ]]; then
    printf 'Missing required environment variable: %s\n' "$name" >&2
    exit 2
  fi
done

if [[ ! "$USER_A_ID" =~ ^[0-9a-fA-F-]{36}$ || ! "$USER_B_ID" =~ ^[0-9a-fA-F-]{36}$ ]]; then
  printf 'USER_A_ID and USER_B_ID must be UUIDs.\n' >&2
  exit 2
fi
if [[ "$USER_A_ID" == "$USER_B_ID" ]]; then
  printf 'Use two different ordinary test accounts.\n' >&2
  exit 2
fi

BASE_URL="${SUPABASE_URL%/}"
TMP_BODY="$(mktemp)"
BUILD_ID=""
cleanup() {
  if [[ -n "$BUILD_ID" ]]; then
    curl --silent --output /dev/null --request DELETE \
      --url "$BASE_URL/rest/v1/builds?id=eq.$BUILD_ID" \
      --header "apikey: $SUPABASE_PUBLISHABLE_KEY" \
      --header "Authorization: Bearer $USER_A_ACCESS_TOKEN" || true
  fi
  rm -f "$TMP_BODY"
}
trap cleanup EXIT

request() {
  local method="$1" path="$2" token="$3" payload="${4:-}"
  local args=(--silent --show-error --output "$TMP_BODY" --write-out '%{http_code}'
    --request "$method" --url "$BASE_URL/rest/v1/$path"
    --header "apikey: $SUPABASE_PUBLISHABLE_KEY"
    --header "Authorization: Bearer $token"
    --header 'Content-Type: application/json'
    --header 'Prefer: return=representation')
  if [[ -n "$payload" ]]; then
    args+=(--data-raw "$payload")
  fi
  HTTP_STATUS="$(curl "${args[@]}")"
}

expect_status() {
  local expected="$1" label="$2"
  if [[ "$HTTP_STATUS" != "$expected" ]]; then
    printf 'FAIL: %s (expected HTTP %s, received HTTP %s)\n' "$label" "$expected" "$HTTP_STATUS" >&2
    cat "$TMP_BODY" >&2
    exit 1
  fi
  printf 'PASS: %s\n' "$label"
}

expect_json_count() {
  local expected="$1" label="$2"
  if ! python3 -c 'import json,sys; data=json.load(open(sys.argv[1])); sys.exit(0 if isinstance(data,list) and len(data)==int(sys.argv[2]) else 1)' "$TMP_BODY" "$expected"; then
    printf 'FAIL: %s (expected %s rows)\n' "$label" "$expected" >&2
    cat "$TMP_BODY" >&2
    exit 1
  fi
  printf 'PASS: %s\n' "$label"
}

# Anonymous visitors may read the catalog, but may not write it.
request GET 'categories?select=slug&limit=1' "$SUPABASE_PUBLISHABLE_KEY"
expect_status 200 'anonymous catalog read is allowed'
if ! python3 -c 'import json,sys; data=json.load(open(sys.argv[1])); sys.exit(0 if isinstance(data,list) and len(data)>0 else 1)' "$TMP_BODY"; then
  printf 'FAIL: anonymous catalog read returned no category rows.\n' >&2
  exit 1
fi
request PATCH 'categories?slug=eq.cpu' "$SUPABASE_PUBLISHABLE_KEY" '{"name":"CPU"}'
if [[ "$HTTP_STATUS" == 401 || "$HTTP_STATUS" == 403 ]]; then
  printf 'PASS: anonymous catalog write is denied\n'
else
  printf 'FAIL: anonymous catalog write should be denied (received HTTP %s)\n' "$HTTP_STATUS" >&2
  cat "$TMP_BODY" >&2
  exit 1
fi

# User A creates a build and an item; only A should be able to see or mutate them.
BUILD_NAME="RLS smoke $(date -u +%Y%m%dT%H%M%SZ)"
request POST 'builds?select=id,name' "$USER_A_ACCESS_TOKEN" "{\"owner_id\":\"$USER_A_ID\",\"name\":\"$BUILD_NAME\"}"
expect_status 201 'owner can create a saved build'
BUILD_ID="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))[0]["id"])' "$TMP_BODY")"

request POST 'build_items?select=build_id,slot,part_id' "$USER_A_ACCESS_TOKEN" "{\"build_id\":\"$BUILD_ID\",\"slot\":\"cpu\",\"part_id\":null}"
expect_status 201 'owner can create a saved build item'
request GET "builds?select=id,name,build_items(slot,part_id)&id=eq.$BUILD_ID" "$USER_A_ACCESS_TOKEN"
expect_status 200 'owner can read their saved build'
expect_json_count 1 'owner sees their saved build'
request GET "build_items?select=build_id,slot&build_id=eq.$BUILD_ID" "$USER_A_ACCESS_TOKEN"
expect_status 200 'owner can read their saved build item'
expect_json_count 1 'owner sees their saved build item'

request GET "builds?select=id&id=eq.$BUILD_ID" "$USER_B_ACCESS_TOKEN"
expect_status 200 'another user build lookup succeeds without exposing data'
expect_json_count 0 'another user cannot read the build'
request PATCH "builds?id=eq.$BUILD_ID&select=id" "$USER_B_ACCESS_TOKEN" '{"name":"unauthorized edit"}'
expect_status 200 'another user build update request is safely filtered'
expect_json_count 0 'another user cannot update the build'
request PATCH "build_items?build_id=eq.$BUILD_ID&slot=eq.cpu&select=build_id" "$USER_B_ACCESS_TOKEN" '{"part_id":null}'
expect_status 200 'another user build-item update request is safely filtered'
expect_json_count 0 'another user cannot update the build item'
request DELETE "build_items?build_id=eq.$BUILD_ID&select=build_id" "$USER_B_ACCESS_TOKEN"
expect_status 200 'another user build-item delete request is safely filtered'
expect_json_count 0 'another user cannot delete the build item'
request DELETE "builds?id=eq.$BUILD_ID&select=id" "$USER_B_ACCESS_TOKEN"
expect_status 200 'another user build delete request is safely filtered'
expect_json_count 0 'another user cannot delete the build'

request PATCH "builds?id=eq.$BUILD_ID&select=id,name" "$USER_A_ACCESS_TOKEN" '{"name":"RLS smoke updated"}'
expect_status 200 'owner can update their saved build'
expect_json_count 1 'owner update affects exactly their build'
request DELETE "builds?id=eq.$BUILD_ID&select=id" "$USER_A_ACCESS_TOKEN"
expect_status 200 'owner can delete their saved build'
expect_json_count 1 'owner delete affects exactly their build'
BUILD_ID=""

printf 'All focused Supabase RLS checks passed.\n'
