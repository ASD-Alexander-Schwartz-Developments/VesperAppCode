using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace VesperApp.Services
{
    /// <summary>
    /// Reads a release feed (<c>index.json</c>) from the CDN and downloads assets over plain HTTPS,
    /// with <b>no embedded credentials</b>. This replaces the GitHub-API path that required a PAT:
    /// CI (running in the private source repo, where the publishing secret lives) builds artifacts
    /// and uploads them plus the feed to S3/CloudFront; the client only ever reads from that origin.
    /// <para>
    /// Downloads are public-read today. If gated downloads are needed later, inject a
    /// <paramref name="downloadUrlResolver"/> that turns a public asset URL into a short-lived
    /// signed URL minted by the backend — no other client change. See docs/ARCHITECTURE.md.
    /// </para>
    /// </summary>
    public sealed class ReleaseFeedService
    {
        private static readonly HttpClient SharedHttp = new() { Timeout = TimeSpan.FromMinutes(5) };

        private static readonly JsonSerializerOptions JsonOpts = new()
        {
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
        };

        private readonly HttpClient _http;
        private readonly Uri _indexUrl;
        private readonly string _feedId;
        private readonly IReadOnlyList<string> _trustedKeys;
        private readonly Func<Uri, Uri> _resolveDownloadUrl;

        /// <param name="indexUrl">Absolute URL of the channel's <c>index.json</c> on the CDN.</param>
        /// <param name="feedId">The feed's path on the CDN (e.g. "firmware/index.json"). It is part
        /// of the signed bytes: a signed feed is accepted only for the channel it was signed for,
        /// also when <paramref name="indexUrl"/> comes from an environment override.</param>
        /// <param name="http">Optional shared <see cref="HttpClient"/>.</param>
        /// <param name="trustedKeys">Public keys for the feed signature; default
        /// <see cref="FeedSignature.TrustedKeys"/>.</param>
        /// <param name="downloadUrlResolver">
        /// Optional hook to transform a public asset URL before download (e.g. into a signed URL).
        /// Defaults to identity — the public CDN URL is used as-is.
        /// </param>
        public ReleaseFeedService(Uri indexUrl, string feedId, HttpClient? http = null,
            Func<Uri, Uri>? downloadUrlResolver = null, IReadOnlyList<string>? trustedKeys = null)
        {
            _indexUrl = indexUrl ?? throw new ArgumentNullException(nameof(indexUrl));
            if (string.IsNullOrWhiteSpace(feedId)) throw new ArgumentException("Feed id is required.", nameof(feedId));
            _feedId = feedId;
            _trustedKeys = trustedKeys ?? FeedSignature.TrustedKeys;
            _http = http ?? SharedHttp;
            _resolveDownloadUrl = downloadUrlResolver ?? (u => u);
        }

        /// <summary>
        /// Fetch the signed feed, check its signature and parse it; returns its releases (empty on
        /// an empty feed). Only <see cref="FeedSignature.SignedFileName"/> is read: the unsigned
        /// <c>index.json</c> next to it (for app versions before 1.4) is never used.
        /// </summary>
        /// <exception cref="FeedSecurityException">The address is not HTTPS, or the signature is not valid.</exception>
        public async Task<IReadOnlyList<ReleaseEntry>> GetReleasesAsync(CancellationToken ct = default)
        {
            RequireHttps(_indexUrl);
            var signedUrl = new Uri(_indexUrl, FeedSignature.SignedFileName);
            byte[] signedFile = await _http.GetByteArrayAsync(signedUrl, ct).ConfigureAwait(false);
            byte[] payload = FeedSignature.Open(signedFile, _feedId, _trustedKeys);
            try
            {
                ReleaseFeed? feed = JsonSerializer.Deserialize<ReleaseFeed>(payload, JsonOpts);
                return feed?.Releases ?? new List<ReleaseEntry>();
            }
            catch (JsonException) { return new List<ReleaseEntry>(); }
        }

        private static void RequireHttps(Uri url)
        {
            if (url.Scheme != Uri.UriSchemeHttps)
                throw new FeedSecurityException($"The address {url.GetLeftPart(UriPartial.Authority)} was refused: updates are read over HTTPS only.");
        }

        /// <summary>Resolve an entry's download URL: absolute as-is, relative against the feed URL,
        /// then passed through the (optional) signer hook.</summary>
        public Uri ResolveAssetUri(ReleaseEntry entry)
        {
            if (entry is null) throw new ArgumentNullException(nameof(entry));
            if (string.IsNullOrWhiteSpace(entry.Asset))
                throw new InvalidOperationException("Release entry has no asset path.");

            // Only http(s) counts as absolute: on Linux / macOS "/abs/x.bin" parses as file:///abs/x.bin.
            // An absolute address is one with a network scheme: on Linux / macOS "/abs/x.bin" parses as
            // file:///abs/x.bin and is relative to the feed.
            Uri assetUri = Uri.TryCreate(entry.Asset, UriKind.Absolute, out Uri? abs) && abs.Scheme != Uri.UriSchemeFile
                ? abs
                : new Uri(_indexUrl, entry.Asset);
            RequireHttps(assetUri);

            Uri resolved = _resolveDownloadUrl(assetUri);
            RequireHttps(resolved);
            return resolved;
        }

        /// <summary>Stream an asset to <paramref name="destinationPath"/>, reporting 0..1 progress;
        /// verifies its SHA-256 before the file gets that name (a wrong or broken download leaves nothing). An entry without a SHA-256 is
        /// refused before anything is fetched.</summary>
        public async Task DownloadAssetAsync(
            ReleaseEntry entry,
            string destinationPath,
            IProgress<double>? progress = null,
            CancellationToken ct = default)
        {
            Uri url = ResolveAssetUri(entry);
            if (string.IsNullOrWhiteSpace(entry.Sha256))
                throw new FeedSecurityException("This release has no checksum in the update list, so it was not downloaded.");

            using HttpResponseMessage resp =
                await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();

            long? total = resp.Content.Headers.ContentLength ?? (entry.Size > 0 ? entry.Size : null);
            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath) ?? ".");

            // The bytes go to a ".part" file and get the caller's name only after the hash check:
            // a download that breaks off, or a wrong file, never stands under that name, and a
            // checked file that was there before stays.
            string partPath = destinationPath + ".part";
            try
            {
                await using (Stream src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
                await using (var dst = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var buffer = new byte[81920];
                    long readTotal = 0;
                    int n;
                    while ((n = await src.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                    {
                        await dst.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
                        readTotal += n;
                        if (total is > 0)
                            progress?.Report((double)readTotal / total.Value);
                    }
                }

                await VerifySha256Async(partPath, entry.Sha256!, ct).ConfigureAwait(false);
                File.Move(partPath, destinationPath, overwrite: true);
            }
            finally
            {
                try { File.Delete(partPath); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static async Task VerifySha256Async(string path, string expectedHex, CancellationToken ct)
        {
            byte[] hash;
            /* closed before the comparison: Windows cannot delete a file that is still open */
            await using (FileStream fs = File.OpenRead(path))
                hash = await SHA256.HashDataAsync(fs, ct).ConfigureAwait(false);
            string actual = Convert.ToHexString(hash);
            string expected = expectedHex.Replace("0x", "").Trim();

            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(path); } catch { /* best effort */ }
                throw new InvalidDataException(
                    $"Downloaded asset SHA-256 mismatch (expected {expected}, got {actual}). File deleted.");
            }
        }
    }
}
