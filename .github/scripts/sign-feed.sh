#!/usr/bin/env bash
# sign-feed.sh - write index.signed.json, the signed copy of a release feed that VesperApp
# (1.4 and later) reads. Keep this file the same in every repository that publishes a feed;
# the master copy is VesperAppCode/VesperApp/docs/ci-templates/sign-feed.sh.
#
#   sign-feed.sh <feed-id> <index.json> <index.signed.json>
#
#   feed-id   the path of the feed on the CDN: firmware/index.json, plugins/gnss/index.json,
#             plugins/pluto-gnss/index.json. It is part of the signed bytes; the app refuses a
#             signed feed whose id is not the one it asked for.
#   key       FEED_SIGNING_KEY (the PEM text; a repository secret) or FEED_SIGNING_KEY_FILE.
#
# Output: { "feed": id, "payload": base64(index.json), "signature": base64(sig) } where sig is
# ECDSA P-256 / SHA-256 (DER) over: feed-id, one line feed, the bytes of index.json.
# Upload index.signed.json next to index.json (same folder) and invalidate both paths.
# Needs: bash, openssl, jq, base64.
set -euo pipefail

[ $# -eq 3 ] || { echo "usage: sign-feed.sh <feed-id> <index.json> <index.signed.json>" >&2; exit 2; }
FEED_ID="$1"; IN="$2"; OUT="$3"
case "$FEED_ID" in
  firmware/index.json|plugins/*/index.json) ;;
  *) echo "sign-feed: feed id '$FEED_ID' is not a known feed path" >&2; exit 2 ;;
esac
[ -s "$IN" ] || { echo "sign-feed: $IN is missing or empty" >&2; exit 2; }
jq -e '.releases | type == "array"' "$IN" >/dev/null || { echo "sign-feed: $IN is not a feed" >&2; exit 2; }
# Every entry needs a SHA-256: the app refuses a download without one.
jq -e '[.releases[] | select((.sha256 // "") | test("^[0-9A-Fa-f]{64}$") | not)] | length == 0' "$IN" >/dev/null \
  || { echo "sign-feed: an entry of $IN has no valid sha256" >&2; exit 2; }

WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
umask 077
if [ -n "${FEED_SIGNING_KEY:-}" ]; then
  printf '%s\n' "$FEED_SIGNING_KEY" > "$WORK/key.pem"
elif [ -n "${FEED_SIGNING_KEY_FILE:-}" ]; then
  cp "$FEED_SIGNING_KEY_FILE" "$WORK/key.pem"
else
  echo "sign-feed: set FEED_SIGNING_KEY (repository secret) or FEED_SIGNING_KEY_FILE" >&2; exit 2
fi

{ printf '%s\n' "$FEED_ID"; cat "$IN"; } > "$WORK/signed.bin"
openssl dgst -sha256 -sign "$WORK/key.pem" -out "$WORK/sig.bin" "$WORK/signed.bin"
openssl pkey -in "$WORK/key.pem" -pubout -out "$WORK/pub.pem" 2>/dev/null
openssl dgst -sha256 -verify "$WORK/pub.pem" -signature "$WORK/sig.bin" "$WORK/signed.bin" >/dev/null

base64 < "$IN" | tr -d '\n' > "$WORK/payload.b64"
base64 < "$WORK/sig.bin" | tr -d '\n' > "$WORK/sig.b64"
jq -n --arg feed "$FEED_ID" --rawfile payload "$WORK/payload.b64" --rawfile signature "$WORK/sig.b64" \
  '{feed:$feed, payload:$payload, signature:$signature}' > "$OUT"
echo "sign-feed: $OUT written for $FEED_ID ($(jq '.releases | length' "$IN") entries, key $(openssl pkey -pubin -in "$WORK/pub.pem" -outform DER 2>/dev/null | openssl dgst -sha256 | awk '{print substr($NF,1,16)}'))"
