#!/usr/bin/env bash
# sign-feed.sh - the signed release feed that VesperApp (1.4 and later) reads.
# Keep this file the same in every repository that publishes a feed; the master copy is
# VesperAppCode/VesperApp/docs/ci-templates/sign-feed.sh (see docs/UPDATE-CHAIN.md there).
#
#   sign-feed.sh fetch   <feed-id> <dir>               read the signed feed from the bucket, check
#                                                      its signature, write <dir>/index.json
#   sign-feed.sh publish <feed-id> <dir> <index.json>  sign the new feed and upload it, only if
#                                                      the bucket still has what fetch read
#   sign-feed.sh open    <feed-id> <index.signed.json> <index.json>   check and unpack (no AWS)
#   sign-feed.sh sign    <feed-id> <index.json> <index.signed.json>   sign (no AWS)
#
# A release workflow does: fetch, add its entry to <dir>/index.json's content, publish.
# The base of every new feed is the SIGNED file. index.json in the bucket is output only (for
# app versions before 1.4): a workflow never reads it, so a changed index.json in the bucket
# is never signed.
#
#   feed-id   the path of the feed on the CDN: firmware/index.json, plugins/gnss/index.json,
#             plugins/pluto-gnss/index.json. It is part of the signed bytes.
#   env       FEED_SIGNING_KEY (PEM text; repository secret) or FEED_SIGNING_KEY_FILE: sign, publish
#             S3_BUCKET: fetch, publish.  CF_DIST_ID: publish.  AWS credentials: as the aws CLI.
#
# Signed file: { "feed": id, "payload": base64(index.json), "signature": base64(sig) }, sig =
# ECDSA P-256 / SHA-256 (DER) over: feed-id, one line feed, the bytes of index.json.
# Needs: bash, openssl, jq, base64; aws CLI v2 for fetch and publish.
set -euo pipefail

# The public keys VesperApp trusts (VesperApp/Services/FeedSignature.cs, TrustedKeys). A feed is
# opened only with one of these, and signed only with the private part of one of these.
TRUSTED_KEYS=(
"-----BEGIN PUBLIC KEY-----
MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEUkQgesor+g3+S9L2EbhRGVKTjHw9
UZctKITsXG5gjQeVNjReRSXw3ARX/sVjFv3NUIYr5Au280Wmt1k8DbZELw==
-----END PUBLIC KEY-----"
)

die() { echo "sign-feed: $*" >&2; exit 2; }

check_id() {
  case "$1" in
    firmware/index.json|plugins/gnss/index.json|plugins/pluto-gnss/index.json) ;;
    *) die "feed id '$1' is not a known feed path" ;;
  esac
}

check_feed() {   # a feed, and every entry with a SHA-256 (the app refuses a download without one)
  [ -s "$1" ] || die "$1 is missing or empty"
  jq -e '(.releases | type == "array")' "$1" >/dev/null 2>&1 || die "$1 is not a feed"
  jq -e '[.releases[] | select((.sha256 // "") | test("^[0-9A-Fa-f]{64}$") | not)] | length == 0' "$1" >/dev/null \
    || die "an entry of $1 has no valid sha256"
}

WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
umask 077

write_trusted() {   # $WORK/trusted-N.pem
  local i=0 k
  for k in "${TRUSTED_KEYS[@]}"; do printf '%s\n' "$k" > "$WORK/trusted-$i.pem"; i=$((i+1)); done
}

do_open() {   # feed-id signed-file out
  local id="$1" in="$2" out="$3" f
  [ -s "$in" ] || die "$in is missing or empty"
  [ "$(jq -r '.feed // ""' "$in")" = "$id" ] || die "$in is not the signed feed of $id"
  jq -r '.payload // ""' "$in" | base64 -d > "$WORK/payload.bin" 2>/dev/null || die "$in: payload is not base64"
  jq -r '.signature // ""' "$in" | base64 -d > "$WORK/opensig.bin" 2>/dev/null || die "$in: signature is not base64"
  { printf '%s\n' "$id"; cat "$WORK/payload.bin"; } > "$WORK/opened.bin"
  write_trusted
  for f in "$WORK"/trusted-*.pem; do
    if openssl dgst -sha256 -verify "$f" -signature "$WORK/opensig.bin" "$WORK/opened.bin" >/dev/null 2>&1; then
      check_feed "$WORK/payload.bin"
      cp "$WORK/payload.bin" "$out"
      return 0
    fi
  done
  die "$in has no valid signature of a trusted feed key"
}

do_sign() {   # feed-id index.json out
  local id="$1" in="$2" out="$3" f ok=0 fp
  check_feed "$in"
  if [ -n "${FEED_SIGNING_KEY:-}" ]; then printf '%s\n' "$FEED_SIGNING_KEY" > "$WORK/key.pem"
  elif [ -n "${FEED_SIGNING_KEY_FILE:-}" ]; then cp "$FEED_SIGNING_KEY_FILE" "$WORK/key.pem"
  else die "set FEED_SIGNING_KEY (repository secret) or FEED_SIGNING_KEY_FILE"; fi
  openssl pkey -in "$WORK/key.pem" -pubout -outform DER -out "$WORK/pub.der" 2>/dev/null || die "the signing key cannot be read"
  fp="$(openssl dgst -sha256 "$WORK/pub.der" | awk '{print $NF}')"
  write_trusted
  for f in "$WORK"/trusted-*.pem; do
    [ "$(openssl pkey -pubin -in "$f" -outform DER 2>/dev/null | openssl dgst -sha256 | awk '{print $NF}')" = "$fp" ] && ok=1
  done
  [ "$ok" = 1 ] || die "the signing key is not one that VesperApp trusts (key ${fp:0:16}); nothing was signed"
  { printf '%s\n' "$id"; cat "$in"; } > "$WORK/signed.bin"
  openssl dgst -sha256 -sign "$WORK/key.pem" -out "$WORK/sig.bin" "$WORK/signed.bin"
  rm -f "$WORK/key.pem"
  base64 < "$in" | tr -d '\n' > "$WORK/payload.b64"
  base64 < "$WORK/sig.bin" | tr -d '\n' > "$WORK/sig.b64"
  jq -n --arg feed "$id" --rawfile payload "$WORK/payload.b64" --rawfile signature "$WORK/sig.b64" \
    '{feed:$feed, payload:$payload, signature:$signature}' > "$WORK/out.json"
  do_open "$id" "$WORK/out.json" "$WORK/roundtrip.json"      # what the app will do
  cmp -s "$in" "$WORK/roundtrip.json" || die "the signed file does not give back $in"
  cp "$WORK/out.json" "$out"
  echo "sign-feed: $id signed ($(jq '.releases | length' "$in") entries, key ${fp:0:16})"
}

do_fetch() {   # feed-id dir
  local id="$1" dir="$2" prefix; prefix="$(dirname "$1")"
  : "${S3_BUCKET:?sign-feed: S3_BUCKET is not set}"
  mkdir -p "$dir"
  # No "start an empty feed" here: a read that fails for any reason stops the release. The first
  # signed file of a feed is made by the workflow "Sign release feeds" in VesperAppCode.
  aws s3api get-object --bucket "$S3_BUCKET" --key "$prefix/index.signed.json" "$dir/base.signed.json" > "$dir/base.meta.json" \
    || die "cannot read s3://$S3_BUCKET/$prefix/index.signed.json. If this feed was never signed, run 'Sign release feeds' first"
  jq -r '.ETag' "$dir/base.meta.json" > "$dir/base.etag"
  do_open "$id" "$dir/base.signed.json" "$dir/index.json"
  echo "sign-feed: $id read and checked ($(jq '.releases | length' "$dir/index.json") entries)"
}

do_publish() {   # feed-id dir new-index.json
  local id="$1" dir="$2" in="$3" prefix; prefix="$(dirname "$1")"
  : "${S3_BUCKET:?sign-feed: S3_BUCKET is not set}"; : "${CF_DIST_ID:?sign-feed: CF_DIST_ID is not set}"
  [ -s "$dir/base.etag" ] || die "run 'fetch' first"
  # Nothing that was in the signed feed may be lost or changed, except the entries this release
  # replaces (same version and target).
  jq -e --slurpfile old "$dir/index.json" '
      ([.releases[] | {key: (.version + "|" + .target), value: .}] | from_entries) as $new
      | [$old[0].releases[] | select(($new[.version + "|" + .target] // null) == null)] | length == 0' "$in" >/dev/null \
    || die "the new feed lost an entry of the signed feed"
  do_sign "$id" "$in" "$dir/index.signed.json"
  # The signed file is written only if the bucket still holds what 'fetch' read: two releases at
  # the same time cannot overwrite each other. Then run this release again.
  aws s3api put-object --bucket "$S3_BUCKET" --key "$prefix/index.signed.json" --body "$dir/index.signed.json" \
      --content-type application/json --if-match "$(cat "$dir/base.etag")" >/dev/null \
    || die "the signed feed in the bucket changed during this release (or the upload failed). Nothing was published; run the release again"
  aws s3api put-object --bucket "$S3_BUCKET" --key "$prefix/index.json" --body "$in" --content-type application/json >/dev/null \
    || echo "::warning::index.json (for app versions before 1.4) was not uploaded; the next release writes it again"
  aws cloudfront create-invalidation --distribution-id "$CF_DIST_ID" \
    --paths "/$prefix/index.signed.json" "/$prefix/index.json" >/dev/null
  echo "sign-feed: $id published"
}

[ $# -ge 1 ] || die "usage: sign-feed.sh fetch|publish|open|sign ... (see the head of this file)"
CMD="$1"; shift
case "$CMD" in
  fetch)   [ $# -eq 2 ] || die "usage: fetch <feed-id> <dir>";                check_id "$1"; do_fetch "$@" ;;
  publish) [ $# -eq 3 ] || die "usage: publish <feed-id> <dir> <index.json>"; check_id "$1"; do_publish "$@" ;;
  open)    [ $# -eq 3 ] || die "usage: open <feed-id> <signed> <out>";        check_id "$1"; do_open "$@" ;;
  sign)    [ $# -eq 3 ] || die "usage: sign <feed-id> <index.json> <out>";    check_id "$1"; do_sign "$@" ;;
  *) die "unknown command '$CMD'" ;;
esac
