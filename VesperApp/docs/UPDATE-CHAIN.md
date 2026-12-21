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
- A download goes to a `.part` file and gets its name only after the hash check.
- The feed id is the path of the feed on the CDN. The app gives the id it expects, so the signed
  feed of one channel is not accepted for another.
- Feed and signature are one file: a reader cannot get a new feed with an old signature.

## How a release changes a feed

Every publishing workflow uses the same script, `sign-feed.sh` (master copy in
`docs/ci-templates/`, copied unchanged to `.github/scripts/` of each repository):

1. `fetch`: reads `index.signed.json` from the bucket and checks its signature. This checked
   content is the base. The workflow never reads `index.json` from the bucket, so a changed
   `index.json` in the bucket is never signed. If the signed file cannot be read, the release
   stops (no "start an empty feed").
2. The workflow adds its entry.
3. `publish`: refuses a feed that lost an entry of the base, signs, and uploads the signed file
   only if the bucket still holds what step 1 read (two releases at the same time cannot
   overwrite each other; the second one stops and is run again). Then it writes `index.json`
   for app versions before 1.4.

The script signs only with a key that is in its list of trusted public keys (the same keys as
`FeedSignature.TrustedKeys`), so a wrong secret in one repository stops the release and does not
publish a feed that no app accepts.

The one place where an `index.json` from the bucket gets a signature is the workflow **Sign
release feeds** (this repository). It asks for the SHA-256 of the `index.json` that a person
read, and signs only that file. Use it once per feed at the first roll-out, after a change of
key, or for a repair.

## The key

| Part | Where |
|---|---|
| Public key | `FeedSignature.TrustedKeys` in the app and `TRUSTED_KEYS` in `sign-feed.sh` (lists, for a change of key) |
| Private key | Repository secret `FEED_SIGNING_KEY` in each repository that publishes a feed: VesperU5, Kol, Nanotag (firmware), cg-gnss, pluto-gnss (plugins), VesperAppCode (`sign-feeds.yml`). The owner keeps one copy offline. It is never in a repository |
| Current key | **`feed-key-2026-12b`** (public-key SHA-256 starts `2cc677ce3506cb67`), since 2026-12-21. The first key, `feed-key-2026-12`, was lost before any signed feed or app 1.4 existed, so it was replaced outright and never trusted by a released app |

A GitHub secret cannot be read back: without the offline copy, a lost key means a new key and an app
release before CI can sign again (see "Change of key"). Keep the offline copy.

Who can publish a signed feed: whoever can run a release workflow in one of these repositories
(write access on GitHub). Write access to the bucket alone is not enough.

### Change the key

1. Make a new key: `openssl ecparam -name prime256v1 -genkey -noout | openssl pkcs8 -topk8 -nocrypt -out feed-key.pem`
   and its public part: `openssl pkey -in feed-key.pem -pubout`.
2. Add the public part to `FeedSignature.TrustedKeys` and to `TRUSTED_KEYS` in `sign-feed.sh`
   (keep the old one). Copy the script to the publishing repositories. Release the app.
3. When users have that version: set `FEED_SIGNING_KEY` to the new key in every publishing
   repository, then run **Sign release feeds** for each feed.
4. Remove the old public key in a later app release.

If the private key is lost or stolen: steps 1 to 3 at once. App versions that know only the old
key show no firmware and plugin lists until they are updated; the app's own update does not
depend on this key.

## A new feed or a new publisher

1. Copy `docs/ci-templates/sign-feed.sh` to `.github/scripts/` of the repository, unchanged.
2. In the workflow: `sign-feed.sh fetch <feed-id> .feed`, add the entry to a copy of
   `.feed/index.json`, `sign-feed.sh publish <feed-id> .feed <new index.json>`
   (`docs/ci-templates/firmware-release.yml` shows the lines).
3. Set the secret `FEED_SIGNING_KEY`. Pin third-party actions of that job by commit.
4. A new feed path must be added to `check_id` in `sign-feed.sh` and to `sign-feeds.yml`. Its
   first signed file is made by **Sign release feeds**.

## Order of the first roll-out

1. `FEED_SIGNING_KEY` set in the six repositories.
2. Release workflows with the signing step pushed.
3. **Sign release feeds** run once for each of the three feeds; check that the three
   `index.signed.json` are on the CDN. From step 2 until this is done, a release stops at
   `fetch`.
4. Only then: release the app version that checks (1.4). Before step 3, that version shows a
   message in place of the firmware and plugin lists.

Done 2026-12-21: steps 1–3 (key `feed-key-2026-12b`); the three `index.signed.json` verified on the CDN against
the app's key; first signed release KOL 1.9. Step 4 (app 1.4) is next.

**Sign release feeds, one feed at a time:** the workflow's concurrency group keeps one run waiting; a third run
dispatched while one runs and one waits cancels the waiting one. Dispatch the next feed after the previous run ends.

## Known limits

- An older signed feed of the same channel is accepted (no check of `updated`): whoever can
  write to the bucket can hide newer releases, not add or change one.
- Installed plugins are not checked again when the app loads them.
- A feed for tests needs a signature of a trusted key: the address variables
  (`VESPERAPP_CDN_BASE`, `VESPERAPP_*_FEED`) no longer take `http://` or an unsigned feed.
