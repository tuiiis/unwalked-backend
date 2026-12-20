#!/usr/bin/env bash
set -euo pipefail

api_url=${API_URL:-http://localhost:18080}
port=${PRISM_PORT:-4010}
proxy="http://127.0.0.1:$port"
spec="$(cd "$(dirname "$0")/.." && pwd)/docs/api/openapi.yaml"
work=$(mktemp -d)
failures=0

npx --yes @stoplight/prism-cli@5.16.0 proxy "$spec" "$api_url" --port "$port" --errors > "$work/prism.log" 2>&1 &
prism=$!
trap 'kill "$prism" 2>/dev/null || true; rm -rf "$work"' EXIT

for _ in $(seq 1 60); do
  curl -s -o /dev/null "$proxy/health" && break
  sleep 1
done

call() {
  local expected=$1 method=$2 path=$3 body=${4:-} token=${5:-}
  local args=(-s -X "$method" -o "$work/body" -D "$work/headers" -w '%{http_code}')
  [[ -n $body ]] && args+=(-H 'Content-Type: application/json' --data "$body")
  [[ -n $token ]] && args+=(-H "Authorization: Bearer $token")
  local status
  status=$(curl "${args[@]}" "$proxy$path")
  if [[ $status != "$expected" ]] || grep -qi '^sl-violations:' "$work/headers"; then
    failures=$((failures + 1))
    echo "FAIL $method $path: expected $expected, got $status"
    grep -i '^sl-violations:' "$work/headers" || true
    head -c 600 "$work/body"; echo
  else
    echo "ok   $method $path $status"
  fi
}

json() { python3 -c "import json,sys; print(json.load(open('$work/body'))$1)"; }

email="contract-$(date +%s)-$RANDOM@example.test"
password="contract test password"
account="{\"email\":\"$email\",\"password\":\"$password\"}"

call 201 POST /api/v1/auth/register "$account"
call 409 POST /api/v1/auth/register "$account"
call 401 POST /api/v1/auth/login "{\"email\":\"$email\",\"password\":\"wrong password here\"}"
call 400 POST /api/v1/auth/register '{"email":"not-an-email","password":"short"}'
call 200 POST /api/v1/auth/login "$account"
token=$(json "['accessToken']")
call 503 POST /api/v1/auth/google '{"idToken":"not-a-token"}'

call 200 GET "/api/v1/places/near?lat=54.6858&lon=25.2877&radius=500"
cell=$(json "[0]['h3Cell']")
call 400 GET "/api/v1/places/near?lat=54.6858&lon=25.2877&radius=99999"
call 200 GET "/api/v1/places/in-bbox?minLat=54.68&minLon=25.28&maxLat=54.69&maxLon=25.30&category=cafe"
call 200 POST /api/v1/places/by-cells "{\"cells\":[\"$cell\"]}"
call 400 POST /api/v1/places/by-cells '{"cells":["not-a-cell"]}'

call 400 POST /api/v1/routes/walking '{"waypoints":[{"lat":54.6858,"lon":25.2877}]}'

call 200 GET /api/v1/areas/851f6077fffffff
call 400 GET /api/v1/areas/8b1f4030c610fff

event=$(python3 -c 'import uuid; print(uuid.uuid4())')
feedback="{\"eventId\":\"$event\",\"recommendationType\":\"nearby_new_place\",\"action\":\"accepted\",\"category\":\"cafe\"}"
call 201 POST /api/v1/feedback "$feedback"
call 200 POST /api/v1/feedback "$feedback"
visit=$(python3 -c 'import uuid; print(uuid.uuid4())')
call 201 POST /api/v1/feedback "{\"eventId\":\"$visit\",\"recommendationType\":\"nearby_new_place\",\"action\":\"visited\",\"novelty\":{\"distance\":\"high\",\"area\":\"medium\",\"recency\":\"high\",\"category\":\"low\"}}"
call 200 GET "/api/v1/feedback/stats?from=2026-10-01&to=2026-11-30"
call 400 GET "/api/v1/feedback/stats?from=2026-01-01&to=2027-06-01"

share='{"achievementName":"Contract test","achievedOn":"2026-11-21","image":{"contentType":"image/png","data":"iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4//8/AAX+Av4N70a4AAAAAElFTkSuQmCC"}}'
call 401 POST /api/v1/shares "$share"
call 201 POST /api/v1/shares "$share" "$token"
id=$(json "['id']")
call 200 GET "/api/v1/shares/$id"
call 200 GET "/api/v1/shares/$id/image"
call 204 DELETE "/api/v1/shares/$id" "" "$token"
call 404 GET "/api/v1/shares/$id"

call 401 DELETE /api/v1/account
call 204 DELETE /api/v1/account "" "$token"
call 401 POST /api/v1/shares "$share" "$token"

if (( failures > 0 )); then
  echo "$failures contract checks failed. Prism log:"
  tail -n 40 "$work/prism.log"
  exit 1
fi
echo "All contract checks passed"
