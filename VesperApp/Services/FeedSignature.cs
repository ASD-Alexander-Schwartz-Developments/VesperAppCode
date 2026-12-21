using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VesperApp.Services
{
    /// <summary>A feed or a download was refused by a check of the update chain (signature,
    /// HTTPS, hash). The message is written for the user.</summary>
    public sealed class FeedSecurityException : Exception
    {
        public FeedSecurityException(string message, Exception? inner = null) : base(message, inner) { }
    }

    /// <summary>
    /// Signed release feeds. CI publishes, next to each <c>index.json</c>, the file
    /// <c>index.signed.json</c>:
    /// <code>{ "feed": "firmware/index.json", "payload": "&lt;base64 of index.json&gt;", "signature": "&lt;base64&gt;" }</code>
    /// The signature is ECDSA P-256 with SHA-256 (DER, as <c>openssl dgst -sha256 -sign</c> writes
    /// it) over the feed id, one line feed, and the payload bytes. The feed id is the path of the
    /// feed on the CDN; it is part of the signed bytes, so the signed feed of one channel is not
    /// accepted for another. The app reads only the signed file: feed and signature arrive in one
    /// request and cannot disagree. The feed carries the SHA-256 of every asset, so a valid
    /// signature covers the assets too. The private key is held only by the release workflows.
    /// </summary>
    public static class FeedSignature
    {
        /// <summary>Name of the signed file, next to <c>index.json</c>.</summary>
        public const string SignedFileName = "index.signed.json";

        /// <summary>
        /// Public keys (PEM, SubjectPublicKeyInfo) whose signature the app accepts. To change the
        /// key: add the new public key here, release the app, then let CI sign with the new key;
        /// remove the old key in a later release.
        /// </summary>
        public static readonly IReadOnlyList<string> TrustedKeys = new[]
        {
            // feed-key-2026-12b
            """
            -----BEGIN PUBLIC KEY-----
            MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEUkQgesor+g3+S9L2EbhRGVKTjHw9
            UZctKITsXG5gjQeVNjReRSXw3ARX/sVjFv3NUIYr5Au280Wmt1k8DbZELw==
            -----END PUBLIC KEY-----
            """,
        };

        /// <summary>The bytes that are signed: feed id, "\n", payload.</summary>
        public static byte[] SignedBytes(string feedId, byte[] payload)
        {
            byte[] head = Encoding.UTF8.GetBytes(feedId + "\n");
            var all = new byte[head.Length + payload.Length];
            Buffer.BlockCopy(head, 0, all, 0, head.Length);
            Buffer.BlockCopy(payload, 0, all, head.Length, payload.Length);
            return all;
        }

        /// <summary>
        /// Check a signed file and return the feed bytes it carries.
        /// </summary>
        /// <exception cref="FeedSecurityException">The file is malformed, is for another feed, or
        /// no trusted key made its signature.</exception>
        public static byte[] Open(byte[] signedFile, string feedId, IReadOnlyList<string> trustedKeys)
        {
            const string Refused = "The update list was refused: its signature is not valid. Nothing was downloaded.";
            string? feed, payloadB64, signatureB64;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(signedFile);
                JsonElement root = doc.RootElement;
                feed = root.GetProperty("feed").GetString();
                payloadB64 = root.GetProperty("payload").GetString();
                signatureB64 = root.GetProperty("signature").GetString();
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
            {
                throw new FeedSecurityException(Refused, ex);
            }

            byte[] payload, signature;
            try
            {
                payload = Convert.FromBase64String(payloadB64 ?? "");
                signature = Convert.FromBase64String(signatureB64 ?? "");
            }
            catch (FormatException ex) { throw new FeedSecurityException(Refused, ex); }

            if (!string.Equals(feed, feedId, StringComparison.Ordinal))
                throw new FeedSecurityException(Refused);

            byte[] signed = SignedBytes(feedId, payload);
            foreach (string pem in trustedKeys)
            {
                try
                {
                    using ECDsa key = ECDsa.Create();
                    key.ImportFromPem(pem);
                    if (key.VerifyData(signed, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence))
                        return payload;
                }
                catch (Exception ex) when (ex is CryptographicException or ArgumentException) { /* try the next key */ }
            }
            throw new FeedSecurityException(Refused);
        }
    }
}
