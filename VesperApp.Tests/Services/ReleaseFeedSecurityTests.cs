using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using VesperApp.Services;
using Xunit;

namespace VesperApp.Tests.Services
{
    /// <summary>
    /// The update chain (decision D-45): a feed is accepted only when it is signed by an ASD feed
    /// key, addresses are HTTPS only, and a download without a SHA-256 is refused.
    /// </summary>
    public class ReleaseFeedSecurityTests
    {
        private const string FeedId = "firmware/index.json";
        private static readonly Uri IndexUrl = new("https://cdn.example/firmware/index.json");
        private const string Feed =
            "{\"schema\":1,\"releases\":[{\"version\":\"1.2.3\",\"target\":\"vesper\",\"asset\":\"1.2.3/fw.hex\",\"size\":4,\"sha256\":\"88D4266FD4E6338D13B845FCF289579D209C897823B9217DA3E161936F031589\"}]}";

        private sealed class FakeHandler : HttpMessageHandler
        {
            public readonly Dictionary<string, byte[]> Files = new();
            public readonly List<string> Requests = new();
            /// <summary>URLs whose body breaks off with an IOException after the first bytes.</summary>
            public readonly HashSet<string> Broken = new();
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                string url = request.RequestUri!.ToString();
                Requests.Add(url);
                if (Broken.Contains(url))
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BreakingStream()) });
                return Task.FromResult(Files.TryGetValue(url, out byte[]? body)
                    ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
                    : new HttpResponseMessage(HttpStatusCode.NotFound));
            }
        }

        private sealed class BreakingStream : Stream
        {
            private bool _sent;
            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_sent) throw new IOException("connection reset");
                _sent = true; buffer[offset] = (byte)'X'; buffer[offset + 1] = (byte)'Y'; return 2;
            }
            public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override long Seek(long o, SeekOrigin so) => throw new NotSupportedException();
            public override void SetLength(long v) => throw new NotSupportedException();
            public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
        }

        private static (ECDsa key, string publicPem) NewKey()
        {
            ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            return (key, key.ExportSubjectPublicKeyInfoPem());
        }

        /// <summary>What CI publishes next to index.json: the feed bytes and a signature over
        /// "feed id, new line, feed bytes" (the same bytes that openssl signs in the workflow).</summary>
        private static byte[] Envelope(ECDsa key, string feedId, string feedJson, string? claimFeedId = null)
        {
            byte[] payload = Encoding.UTF8.GetBytes(feedJson);
            byte[] signed = FeedSignature.SignedBytes(feedId, payload);
            byte[] sig = key.SignData(signed, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
            return Encoding.UTF8.GetBytes(
                $"{{\"feed\":\"{claimFeedId ?? feedId}\",\"payload\":\"{Convert.ToBase64String(payload)}\",\"signature\":\"{Convert.ToBase64String(sig)}\"}}");
        }

        private static (ReleaseFeedService svc, FakeHandler http) Service(byte[]? envelope, string trustedPem, Uri? index = null)
        {
            var h = new FakeHandler();
            if (envelope is not null) h.Files["https://cdn.example/firmware/index.signed.json"] = envelope;
            h.Files["https://cdn.example/firmware/index.json"] = Encoding.UTF8.GetBytes(Feed);   // the old, unsigned file
            h.Files["https://cdn.example/firmware/1.2.3/fw.hex"] = Encoding.UTF8.GetBytes("abcd");
            return (new ReleaseFeedService(index ?? IndexUrl, FeedId, new HttpClient(h), trustedKeys: new[] { trustedPem }), h);
        }

        [Fact]
        public async Task A_signed_feed_is_read_from_the_signed_file()
        {
            var (key, pem) = NewKey();
            var (svc, http) = Service(Envelope(key, FeedId, Feed), pem);
            var releases = await svc.GetReleasesAsync();
            Assert.Single(releases);
            Assert.Equal("1.2.3", releases[0].Version);
            Assert.Equal(new[] { "https://cdn.example/firmware/index.signed.json" }, http.Requests);
        }

        [Fact]
        public async Task Without_the_signed_file_the_unsigned_feed_is_not_used()
        {
            var (_, pem) = NewKey();
            var (svc, http) = Service(null, pem);
            await Assert.ThrowsAsync<HttpRequestException>(() => svc.GetReleasesAsync());
            Assert.DoesNotContain("https://cdn.example/firmware/index.json", http.Requests);
        }

        [Fact]
        public async Task A_feed_signed_with_another_key_is_refused()
        {
            var (_, trusted) = NewKey();
            var (other, _) = NewKey();
            var (svc, _) = Service(Envelope(other, FeedId, Feed), trusted);
            await Assert.ThrowsAsync<FeedSecurityException>(() => svc.GetReleasesAsync());
        }

        [Fact]
        public async Task A_changed_feed_is_refused()
        {
            var (key, pem) = NewKey();
            string env = Encoding.UTF8.GetString(Envelope(key, FeedId, Feed));
            string changed = Convert.ToBase64String(Encoding.UTF8.GetBytes(Feed.Replace("1.2.3/fw.hex", "9.9.9/evil.hex")));
            string original = Convert.ToBase64String(Encoding.UTF8.GetBytes(Feed));
            var (svc, _) = Service(Encoding.UTF8.GetBytes(env.Replace(original, changed)), pem);
            await Assert.ThrowsAsync<FeedSecurityException>(() => svc.GetReleasesAsync());
        }

        [Fact]
        public async Task The_signed_feed_of_another_channel_is_refused()
        {
            // A correctly signed plugin feed, served in the place of the firmware feed.
            var (key, pem) = NewKey();
            var (svc, _) = Service(Envelope(key, "plugins/gnss/index.json", Feed), pem);
            await Assert.ThrowsAsync<FeedSecurityException>(() => svc.GetReleasesAsync());
            (svc, _) = Service(Envelope(key, "plugins/gnss/index.json", Feed, claimFeedId: FeedId), pem);
            await Assert.ThrowsAsync<FeedSecurityException>(() => svc.GetReleasesAsync());
        }

        [Fact]
        public async Task A_second_trusted_key_is_accepted_for_key_rotation()
        {
            var (oldKey, oldPem) = NewKey();
            var (newKey, newPem) = NewKey();
            var h = new FakeHandler();
            h.Files["https://cdn.example/firmware/index.signed.json"] = Envelope(newKey, FeedId, Feed);
            var svc = new ReleaseFeedService(IndexUrl, FeedId, new HttpClient(h), trustedKeys: new[] { oldPem, newPem });
            Assert.Single(await svc.GetReleasesAsync());
            _ = oldKey;
        }

        [Theory]
        [InlineData("not json")]
        [InlineData("{}")]
        [InlineData("{\"feed\":\"firmware/index.json\",\"payload\":\"%%%\",\"signature\":\"AAAA\"}")]
        public async Task A_malformed_signed_file_is_refused(string body)
        {
            var (_, pem) = NewKey();
            var (svc, _) = Service(Encoding.UTF8.GetBytes(body), pem);
            await Assert.ThrowsAsync<FeedSecurityException>(() => svc.GetReleasesAsync());
        }

        [Fact]
        public async Task A_feed_address_that_is_not_https_is_refused_before_any_request()
        {
            var (key, pem) = NewKey();
            var (svc, http) = Service(Envelope(key, FeedId, Feed), pem, new Uri("http://cdn.example/firmware/index.json"));
            await Assert.ThrowsAsync<FeedSecurityException>(() => svc.GetReleasesAsync());
            Assert.Empty(http.Requests);
        }

        [Theory]
        [InlineData("http://cdn.example/firmware/1.2.3/fw.hex")]
        [InlineData("ftp://cdn.example/fw.hex")]
        public void An_asset_address_that_is_not_https_is_refused(string asset)
        {
            var (_, pem) = NewKey();
            var (svc, _) = Service(null, pem);
            Assert.Throws<FeedSecurityException>(() => svc.ResolveAssetUri(new ReleaseEntry { Asset = asset }));
        }

        [Fact]
        public async Task A_download_without_a_hash_is_refused_and_nothing_is_fetched()
        {
            var (_, pem) = NewKey();
            var (svc, http) = Service(null, pem);
            string dest = Path.Combine(Path.GetTempPath(), "vesper-feedtest-" + Guid.NewGuid().ToString("N") + ".hex");
            await Assert.ThrowsAsync<FeedSecurityException>(() =>
                svc.DownloadAssetAsync(new ReleaseEntry { Asset = "1.2.3/fw.hex", Sha256 = " " }, dest));
            Assert.Empty(http.Requests);
            Assert.False(File.Exists(dest));
        }

        [Fact]
        public async Task A_download_with_the_right_hash_is_kept_and_a_wrong_hash_leaves_the_earlier_file()
        {
            var (_, pem) = NewKey();
            var (svc, _) = Service(null, pem);
            string dest = Path.Combine(Path.GetTempPath(), "vesper-feedtest-" + Guid.NewGuid().ToString("N") + ".hex");
            try
            {
                await svc.DownloadAssetAsync(new ReleaseEntry { Asset = "1.2.3/fw.hex",
                    Sha256 = "88D4266FD4E6338D13B845FCF289579D209C897823B9217DA3E161936F031589" }, dest);
                Assert.Equal("abcd", File.ReadAllText(dest));
                await Assert.ThrowsAsync<InvalidDataException>(() =>
                    svc.DownloadAssetAsync(new ReleaseEntry { Asset = "1.2.3/fw.hex", Sha256 = new string('0', 64) }, dest));
                Assert.Equal("abcd", File.ReadAllText(dest));          // the checked file from before is untouched
                Assert.False(File.Exists(dest + ".part"));
            }
            finally { try { File.Delete(dest); } catch { } }
        }

        [Fact]
        public async Task A_download_that_breaks_off_leaves_no_unchecked_file_and_keeps_the_earlier_one()
        {
            var (_, pem) = NewKey();
            var (svc, http) = Service(null, pem);
            http.Broken.Add("https://cdn.example/firmware/1.2.3/fw.hex");
            string dest = Path.Combine(Path.GetTempPath(), "vesper-feedtest-" + Guid.NewGuid().ToString("N") + ".hex");
            var entry = new ReleaseEntry { Asset = "1.2.3/fw.hex", Sha256 = "88D4266FD4E6338D13B845FCF289579D209C897823B9217DA3E161936F031589" };
            try
            {
                await Assert.ThrowsAsync<IOException>(() => svc.DownloadAssetAsync(entry, dest));
                Assert.False(File.Exists(dest));
                File.WriteAllText(dest, "earlier good file");
                await Assert.ThrowsAsync<IOException>(() => svc.DownloadAssetAsync(entry, dest));
                Assert.Equal("earlier good file", File.ReadAllText(dest));
                Assert.False(File.Exists(dest + ".part"));
            }
            finally { try { File.Delete(dest); } catch { } }
        }

        [Fact]
        public void A_feed_signed_by_the_release_script_with_the_ASD_key_is_accepted_by_the_key_in_the_app()
        {
            // Fixtures/feed/firmware-index.signed.json was written by docs/ci-templates/sign-feed.sh
            // (openssl) with the ASD feed key. This ties together: the script's format, the private
            // key that the release workflows hold, and the public key built into the app.
            byte[] file = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "feed", "firmware-index.signed.json"));
            byte[] payload = FeedSignature.Open(file, FeedId, FeedSignature.TrustedKeys);
            Assert.Contains("\"version\":\"1.2.3\"", Encoding.UTF8.GetString(payload));
            Assert.Throws<FeedSecurityException>(() => FeedSignature.Open(file, "plugins/gnss/index.json", FeedSignature.TrustedKeys));
        }

        [Fact]
        public void The_app_carries_at_least_one_feed_key_and_each_one_loads()
        {
            Assert.NotEmpty(FeedSignature.TrustedKeys);
            foreach (string pem in FeedSignature.TrustedKeys)
            {
                using ECDsa k = ECDsa.Create();
                k.ImportFromPem(pem);
                Assert.Equal(256, k.KeySize);
            }
        }
    }
}
