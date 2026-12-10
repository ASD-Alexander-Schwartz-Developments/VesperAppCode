# Update chain: what the app checks

Decision D-45 (2026-12-10): integrity only. Access to the feeds is not restricted by this.

## What is checked

| Download | Check in the app | Since |
|---|---|---|
| Firmware and plugin **feeds** (`firmware`, `plugins/gnss`, `plugins/pluto-gnss`) | The app reads only `<feed>/index.signed.json` and accepts it only with a valid signature of an ASD feed key. The unsigned `index.json` next to it is for older app versions | 1.4 |
| Firmware and plugin **files** | SHA-256 from the signed feed; an entry without a SHA-256 is refused before the download | 1.4 (the hash was optional before) |
| All feed and file addresses | HTTPS only, also when an environment variable gives the address | 1.4 |
| The app's own update (Velopack) | Not covered here: Velopack reads its own feed. A code signing certificate would cover it (not decided) | - |

Code: `VesperApp/Services/FeedSignature.cs`, `ReleaseFeedService.cs`. Tests:
`VesperApp.Tests/Services/ReleaseFeedSecurityTests.cs`.

## The signed file

```json
{ "feed": "firmware/index.json", "payload": "<base64 of index.json>", "signature": "<base64>" }
```

- Signature: ECDSA P-256 with SHA-256, DER, over: the feed id, one line feed, the bytes of
  `index.json`. Written by `docs/ci-templates/sign-feed.sh` (openssl).
- The feed id is the path of the feed on the CDN. The app gives the id it expects, so the signed
  feed of one channel is not accepted for another.
- Feed and signature are one file: a reader cannot get a new feed with an old signature.

## The key

| Part | Where |
|---|---|
| Public key | `FeedSignature.TrustedKeys` in the app (a list, for a change of key) |
| Private key | Repository secret `FEED_SIGNING_KEY` in each repository that publishes a feed: VesperU5, Kol, Nanotag (firmware), cg-gnss, pluto-gnss (plugins), VesperAppCode (`sign-feeds.yml`). The owner keeps one copy offline. It is never in a repository |

Who can publish a signed feed: whoever can run a release workflow in one of these repositories
(write access on GitHub).

### Change the key

1. Make a new key: `openssl ecparam -name prime256v1 -genkey -noout | openssl pkcs8 -topk8 -nocrypt -out feed-key.pem`
   and its public part: `openssl pkey -in feed-key.pem -pubout`.
2. Add the public part to `FeedSignature.TrustedKeys` (keep the old one). Release the app.
3. When users have that version: set `FEED_SIGNING_KEY` to the new key in every publishing
   repository, then run **Sign release feeds**.
4. Remove the old public key in a later app release.

If the private key is lost or stolen: steps 1 to 3 at once. App versions that know only the old
key show no firmware and plugin lists until they are updated; the app's own update does not
depend on this key.

## A new feed or a new publisher

1. Copy `docs/ci-templates/sign-feed.sh` to `.github/scripts/` of the repository, unchanged.
2. After the workflow wrote `index.json`: run the script, upload `index.signed.json` first, then
   `index.json`, and invalidate both paths.
3. Set the secret `FEED_SIGNING_KEY`.
4. A new feed path must be added to the list in `sign-feed.sh` and in `sign-feeds.yml`.

## Order of the first roll-out

1. `FEED_SIGNING_KEY` set in the six repositories.
2. Release workflows with the signing step pushed.
3. **Sign release feeds** run once; check that the three `index.signed.json` are on the CDN.
4. Only then: release the app version that checks (1.4). Before step 3, that version shows
   empty firmware and plugin lists.
