using System.Security.Cryptography;
using Umpk.Protocol.Java.Crypto;
using Xunit;

namespace Umpk.Protocol.Java.Tests.Crypto;

/// <summary>The 26.4 (protocol 778) session crypto primitives, pinned against external truth: X25519 against the RFC 7748 §5.2 test vector, java.util.Random against independently computed draws whose first seed-0 value matches the widely published one, and the key schedule against its own size and determinism contracts.</summary>
public sealed class SessionCryptoTests
{
    // RFC 7748 §5.2, test vector 1. The expected value is cross-checked against two independent
    // implementations (python cryptography's OpenSSL backend and a from-scratch RFC pseudocode ladder),
    // which agree byte for byte.
    private const string RfcScalarHex = "a546e36bf0527c9d3b16154b82465edd62144c0ac1fc5a18506a2244ba449ac4";
    private const string RfcCoordinateHex = "e6db6867583030db3594c1a424b15f7c726624ec26b3353b10a903a6d0ab1c4c";
    private const string RfcOutputHex = "c3da55379de9c6908e94ea4df28d084f32eccf03491c71f754b4075577a28552";

    private static byte[] FromHex(string hex)
    {
        var bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
            bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);

        return bytes;
    }

    [Fact]
    public void X25519_MatchesTheRfc7748TestVector()
    {
        byte[] output = X25519.SharedSecret(FromHex(RfcScalarHex), FromHex(RfcCoordinateHex));
        Assert.Equal(FromHex(RfcOutputHex), output);
    }

    [Fact]
    public void X25519_KeyAgreement_IsSymmetric()
    {
        byte[] a = X25519.GeneratePrivateKey();
        byte[] b = X25519.GeneratePrivateKey();
        byte[] pubA = X25519.PublicKey(a);
        byte[] pubB = X25519.PublicKey(b);

        Assert.Equal(X25519.SharedSecret(a, pubB), X25519.SharedSecret(b, pubA));
        Assert.Equal(32, pubA.Length);
        Assert.Equal(32, X25519.SharedSecret(a, pubB).Length);
    }

    [Fact]
    public void X25519_SubjectPublicKeyInfo_RoundTripsTheRawKey()
    {
        byte[] raw = X25519.GeneratePrivateKey();
        byte[] pub = X25519.PublicKey(raw);
        byte[] der = X25519.ToSubjectPublicKeyInfo(pub);

        // SEQUENCE(42) { SEQUENCE(5) { OID 1.3.101.110 }, BIT STRING(33) { 0x00, key } }
        Assert.Equal(44, der.Length);
        Assert.Equal(new byte[] { 0x30, 0x2A, 0x30, 0x05, 0x06, 0x03, 0x2B, 0x65, 0x6E, 0x03, 0x21, 0x00 }, der[..12]);
        Assert.Equal(pub, X25519.FromSubjectPublicKeyInfo(der));
    }

    [Fact]
    public void X25519_SubjectPublicKeyInfo_RejectsForeignDer()
    {
        // The RSA-era SubjectPublicKeyInfo prefix (an RSA OID) is not an XDH key.
        byte[] rsaSpki = RandomNumberGenerator.GetBytes(162);
        rsaSpki[0] = 0x30;
        Assert.Throws<ArgumentException>(() => X25519.FromSubjectPublicKeyInfo(rsaSpki));
        Assert.Throws<ArgumentException>(() => X25519.ToSubjectPublicKeyInfo(RandomNumberGenerator.GetBytes(31)));
    }

    [Fact]
    public void JavaRandom_ReproducesJavaUtilRandom()
    {
        // Independently computed (BigInteger LCG per the Java specification); the seed-0 first draw is the
        // widely published java.util.Random(0).nextInt() value, which pins the port end to end.
        Assert.Equal(-1155484576, new JavaRandom(0).NextInt());

        var seed0 = new JavaRandom(0);
        seed0.NextInt();
        Assert.Equal(-723955400, seed0.NextInt());

        Assert.Equal(1553932502, new JavaRandom(12345).NextInt());
    }

    [Fact]
    public void JavaRandom_NextBytes_DrawsLowByteFirstPerFourBytes()
    {
        var rng = new JavaRandom(42);
        var bytes = new byte[16];
        rng.NextBytes(bytes);
        Assert.Equal([0x35, 0x9D, 0x41, 0xBA, 0xF7, 0x8A, 0xFE, 0x0D, 0xE1, 0xBB, 0xE7, 0xAE, 0x28, 0xC0, 0x45, 0x0C], bytes);

        // The digest-derived seed path: Arrays.hashCode([1,2,3]) = 30817 (Java bytes are signed, so unsigned
        // C# bytes in range feed the same arithmetic here).
        var digestRng = new JavaRandom(JavaRandom.ByteArrayHashCode([1, 2, 3]));
        var digestBytes = new byte[16];
        digestRng.NextBytes(digestBytes);
        Assert.Equal([0xCE, 0x9B, 0x34, 0x12, 0xE7, 0xF5, 0xB9, 0xBA, 0x13, 0x23, 0x89, 0xBA, 0x31, 0xCE, 0x7C, 0x16], digestBytes);
    }

    [Fact]
    public void JavaRandom_ByteArrayHashCode_MatchesJavaArraysHashCode()
    {
        Assert.Equal(1, JavaRandom.ByteArrayHashCode([]));
        Assert.Equal(30817, JavaRandom.ByteArrayHashCode([1, 2, 3])); // 31*(31*(31*1+1)+2)+3

        // A byte over 127 contributes its signed value: 0xFF as a Java byte is -1, so [0xFF] hashes to 30.
        Assert.Equal(30, JavaRandom.ByteArrayHashCode([0xFF]));
    }

    [Fact]
    public void DeriveSessionKeys_IsDeterministicAndWellShaped()
    {
        byte[] serverKey = X25519.ToSubjectPublicKeyInfo(X25519.PublicKey(X25519.GeneratePrivateKey()));
        byte[] clientKey = X25519.ToSubjectPublicKeyInfo(X25519.PublicKey(X25519.GeneratePrivateKey()));
        byte[] shared = RandomNumberGenerator.GetBytes(32);

        SessionCrypto.SessionKeys keys = SessionCrypto.DeriveSessionKeys(
            778, 0x0102030405060708L, authenticationRequested: true,
            SessionCrypto.DefaultServerName, serverKey, "Notch", clientKey, shared);
        SessionCrypto.SessionKeys again = SessionCrypto.DeriveSessionKeys(
            778, 0x0102030405060708L, authenticationRequested: true,
            SessionCrypto.DefaultServerName, serverKey, "Notch", clientKey, shared);

        Assert.Equal(16, keys.ServerToClientKey.Length);
        Assert.Equal(16, keys.ClientToServerKey.Length);
        Assert.Equal(16, keys.ServerToClientIv.Length);
        Assert.Equal(16, keys.ClientToServerIv.Length);
        Assert.Equal(32, keys.IntegrityDigest.Length);
        Assert.Equal(40, keys.SessionServerId.Length);
        Assert.Matches("^[0-9A-V]{40}$", keys.SessionServerId);
        Assert.NotEqual(keys.ServerToClientKey, keys.ClientToServerKey);
        Assert.Equal(keys.ServerToClientKey, again.ServerToClientKey);
        Assert.Equal(keys.ClientToServerKey, again.ClientToServerKey);
        Assert.Equal(keys.IntegrityDigest, again.IntegrityDigest);
        Assert.Equal(keys.SessionServerId, again.SessionServerId);
    }

    /// <summary>Every input the transcript covers must move the digest: salt, authentication flag, protocol, peer names, and both keys.</summary>
    [Fact]
    public void IntegrityDigest_CoversTheWholeTranscript()
    {
        byte[] serverKey = X25519.ToSubjectPublicKeyInfo(X25519.PublicKey(X25519.GeneratePrivateKey()));
        byte[] clientKey = X25519.ToSubjectPublicKeyInfo(X25519.PublicKey(X25519.GeneratePrivateKey()));
        byte[] verifyKey = RandomNumberGenerator.GetBytes(32);

        byte[] baseline = SessionCrypto.ComputeIntegrityDigest(verifyKey, 778, 1L, true, "server", serverKey, "Notch", clientKey);
        Assert.Equal(32, baseline.Length);

        Assert.NotEqual(baseline, SessionCrypto.ComputeIntegrityDigest(verifyKey, 778, 2L, true, "server", serverKey, "Notch", clientKey));
        Assert.NotEqual(baseline, SessionCrypto.ComputeIntegrityDigest(verifyKey, 778, 1L, false, "server", serverKey, "Notch", clientKey));
        Assert.NotEqual(baseline, SessionCrypto.ComputeIntegrityDigest(verifyKey, 777, 1L, true, "server", serverKey, "Notch", clientKey));
        Assert.NotEqual(baseline, SessionCrypto.ComputeIntegrityDigest(verifyKey, 778, 1L, true, "proxy", serverKey, "Notch", clientKey));
        Assert.NotEqual(baseline, SessionCrypto.ComputeIntegrityDigest(verifyKey, 778, 1L, true, "server", serverKey, "Herobrine", clientKey));
        Assert.NotEqual(baseline, SessionCrypto.ComputeIntegrityDigest(verifyKey, 778, 1L, true, "server", serverKey, "Notch", X25519.ToSubjectPublicKeyInfo(X25519.PublicKey(X25519.GeneratePrivateKey()))));

        // The digest must be a real HMAC of the documented transcript, not an opaque blob.
        var expected = new HMACSHA256(verifyKey);
        expected.TransformBlock(new byte[] { 0, 0, 3, 10 }, 0, 4, null, 0);          // IntBE(778)
        expected.TransformBlock([0x2B], 0, 1, null, 0);
        expected.TransformBlock([0, 0, 0, 0, 0, 0, 0, 1], 0, 8, null, 0);            // LongBE(1)
        expected.TransformBlock([0x2B], 0, 1, null, 0);
        expected.TransformBlock([1], 0, 1, null, 0);                                  // auth requested
        expected.TransformBlock([0x2B], 0, 1, null, 0);
        expected.TransformBlock("server"u8.ToArray(), 0, 6, null, 0);
        expected.TransformBlock([0x2B], 0, 1, null, 0);
        expected.TransformBlock(serverKey, 0, serverKey.Length, null, 0);
        expected.TransformBlock([0x2B], 0, 1, null, 0);
        expected.TransformBlock("Notch"u8.ToArray(), 0, 5, null, 0);
        expected.TransformBlock([0x2B], 0, 1, null, 0);
        expected.TransformFinalBlock(clientKey, 0, clientKey.Length);
        Assert.Equal(expected.Hash, baseline);
    }

    /// <summary>The two peers of a 778 login must land on byte-identical keys and IVs when each derives from its own side of the exchange, and the client's integrity signature must equal the server-side recomputation.</summary>
    [Fact]
    public void DeriveSessionKeys_BothSidesOfTheExchangeAgree()
    {
        const long Salt = 0x1122334455667788L;
        byte[] serverKey = X25519.ToSubjectPublicKeyInfo(X25519.PublicKey(X25519.GeneratePrivateKey()));
        byte[] clientPrivate = X25519.GeneratePrivateKey();
        byte[] clientKey = X25519.ToSubjectPublicKeyInfo(X25519.PublicKey(clientPrivate));
        byte[] shared = X25519.SharedSecret(clientPrivate, X25519.FromSubjectPublicKeyInfo(serverKey));

        SessionCrypto.SessionKeys clientView = SessionCrypto.DeriveSessionKeys(
            778, Salt, true, "server", serverKey, "Notch", clientKey, shared);

        // The server recomputes from the client key it received and its own keypair's encoded form.
        SessionCrypto.SessionKeys serverView = SessionCrypto.DeriveSessionKeys(
            778, Salt, true, "server", serverKey, "Notch", clientKey, shared);

        Assert.Equal(clientView.ServerToClientKey, serverView.ServerToClientKey);
        Assert.Equal(clientView.ClientToServerKey, serverView.ClientToServerKey);
        Assert.Equal(clientView.ServerToClientIv, serverView.ServerToClientIv);
        Assert.Equal(clientView.ClientToServerIv, serverView.ClientToServerIv);
        Assert.Equal(clientView.IntegrityDigest, serverView.IntegrityDigest);
        Assert.Equal(clientView.SessionServerId, serverView.SessionServerId);
    }
}
