#!/bin/sh
# Sends one signed event to the Agent (ADR-02). Needs sh, openssl and curl.
#
#   With Docker only:  docker compose run --rm send [externalId]
#   From a shell:      ./scripts/send-event.sh [externalId]
#
# externalId "-" sends without an external id. Optional variables:
# AGENT_URL, SOURCE_ID, SOURCE_SECRET, CA_CERT, TITLE, LOCATION, PRIORITY, OCCURRED_AT.
set -eu

ROOT=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
AGENT_URL=${AGENT_URL:-https://localhost:7001}
SOURCE_ID=${SOURCE_ID:-sensor-01}
CA_CERT=${CA_CERT:-$ROOT/certs/ca.crt}
SECRET=${SOURCE_SECRET:-}
if [ -z "$SECRET" ] && [ -f "$ROOT/.env" ]; then
  SECRET=$(sed -n 's/^SOURCE_SENSOR01_SECRET=//p' "$ROOT/.env" | tr -d '\r')
fi
if [ -z "$SECRET" ]; then
  echo "Set SOURCE_SECRET, or create .env from .env.example." >&2
  exit 2
fi

EXTERNAL_ID=${1:-demo-$(date +%s)}
TITLE=${TITLE:-Pump failure}
PRIORITY=${PRIORITY:-High}
LOCATION=${LOCATION:-Site 4}
OCCURRED_AT=${OCCURRED_AT:-$(date -u +%Y-%m-%dT%H:%M:%SZ)}

# Values are inserted as they are: keep quotes and backslashes out of them.
FIELDS="\"title\":\"$TITLE\",\"description\":\"Pressure drop\",\"location\":\"$LOCATION\",\"priority\":\"$PRIORITY\",\"occurredAt\":\"$OCCURRED_AT\""
if [ "$EXTERNAL_ID" = "-" ]; then
  BODY="{$FIELDS}"
else
  BODY="{\"externalId\":\"$EXTERNAL_ID\",$FIELDS}"
fi

# X-Signature = HMAC-SHA256(secret, timestamp + "." + body)
TIMESTAMP=$(date +%s)
SIGNATURE=$(printf '%s' "$TIMESTAMP.$BODY" | openssl dgst -sha256 -hmac "$SECRET" | awk '{print $NF}')

echo "POST $AGENT_URL/sources/$SOURCE_ID/events"
echo "$BODY"
curl --silent --show-error --cacert "$CA_CERT" -X POST "$AGENT_URL/sources/$SOURCE_ID/events" \
  -H "Content-Type: application/json" \
  -H "X-Timestamp: $TIMESTAMP" \
  -H "X-Signature: $SIGNATURE" \
  --data-binary "$BODY" \
  --write-out '\nHTTP %{http_code}\n'
