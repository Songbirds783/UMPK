using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Umpk.Protocol.Java.Crypto;

/// <summary>The 26.4 (protocol 778) session key schedule, replacing the RSA + shared-secret-as-key convention. The X25519 shared secret is fed through HKDF-SHA256 (extract salt = the packet's salt long big-endian plus three fixed long constants; expand labels <c>a_to_b</c>/<c>b_to_a</c> for the two AES-128 stream keys, <c>authenticate</c> for the Mojang join digest, <c>verify</c> for the integrity signature), the integrity signature is an HMAC over a transcript of protocol number, salt, authentication flag, and both peers' names and encoded keys, and the two stream IVs come from a Java-seeded <see cref="JavaRandom"/> over that digest. Every constant and transcript order mirrors vanilla's <c>SessionKeyExchange</c>/<c>SessionKeys</c>/<c>SessionCommonInfo</c>/<c>StreamCryptoUtils</c>.</summary>
/// <remarks>Peer A is the server, peer B the client (vanilla's <c>DEFAULT_SERVER_SIDE = A</c>, <c>DEFAULT_CLIENT_SIDE = B</c>): <see cref="SessionKeys.ServerToClientKey"/> is the <c>a_to_b</c> stream key and <see cref="SessionKeys.ClientToServerKey"/> the <c>b_to_a</c> one. The keys are raw 32-byte X25519 coordinates wrapped in X.509 SubjectPublicKeyInfo DER — the exact bytes each peer sent on the wire, which is what the transcript digests must cover.</remarks>
public static class SessionCrypto
{
    /// <summary>The server's own name in the 26.4 handshake: vanilla hard-codes it into both the wire packet and the key schedule.</summary>
    public const string DefaultServerName = "server";

    /// <summary>The AES-128 stream key length (vanilla's STREAM_ALGORITHM_KEY_SIZE).</summary>
    public const int StreamKeySize = 16;

    /// <summary>The length of the integrity signature carried in the serverbound 26.4 <c>key</c> packet.</summary>
    public const int IntegrityDigestSize = 32;

    private const byte DigestSeparator = 0x2B; // '+'
    private const int SessionServerDigestBytes = 25; // 200 bits = 40 base32 characters exactly, no padding.
    private const string Base32HexAlphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUV";

    /// <summary>The three fixed big-endian longs vanilla appends to the HKDF extract salt after the packet's own salt (SessionKeyExchange.SALT).</summary>
    private static readonly byte[] FixedSaltTail = BuildFixedSaltTail();

    /// <summary>Everything both peers of a 778 encrypted login derive, from the X25519 shared secret alone.</summary>
    /// <param name="ServerToClientKey">The 16-byte <c>a_to_b</c> AES-128 key: the server encrypts with it, the client decrypts with it.</param>
    /// <param name="ClientToServerKey">The 16-byte <c>b_to_a</c> AES-128 key: the client encrypts with it, the server decrypts with it.</param>
    /// <param name="ServerToClientIv">The initial CFB8 IV for server-to-client traffic.</param>
    /// <param name="ClientToServerIv">The initial CFB8 IV for client-to-server traffic.</param>
    /// <param name="IntegrityDigest">The 32-byte HMAC the client sends as its serverbound <c>key</c> signature and both peers use as the IV seed.</param>
    /// <param name="SessionServerId">The base32-hex digest passed to the Mojang session service's <c>hasJoinedServer</c> (the era successor of the SHA-1 "server id hash").</param>
    /// <param name="AuthenticationRequested">Whether the encryption request asked for Mojang session authentication (the transcript flag, echoed for the login driver's result).</param>
    public sealed record SessionKeys(
        byte[] ServerToClientKey,
        byte[] ClientToServerKey,
        byte[] ServerToClientIv,
        byte[] ClientToServerIv,
        byte[] IntegrityDigest,
        string SessionServerId,
        bool AuthenticationRequested);

    /// <summary>Runs the full 26.4 key schedule. <paramref name="serverKeyDer"/> and <paramref name="clientKeyDer"/> are the X.509 SubjectPublicKeyInfo DER bytes each peer put on the wire — the digests must cover exactly those bytes, so pass through what was sent or received, never a re-encoding.</summary>
    public static SessionKeys DeriveSessionKeys(
        int protocol,
        long salt,
        bool authenticationRequested,
        string serverName,
        byte[] serverKeyDer,
        string clientName,
        byte[] clientKeyDer,
        ReadOnlySpan<byte> sharedSecret)
    {
        byte[] saltBytes = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(saltBytes, salt);
        byte[] extractSalt = [.. saltBytes, .. FixedSaltTail];
        byte[] prk = HKDF.Extract(HashAlgorithmName.SHA256, sharedSecret.ToArray(), extractSalt);

        string connectionParams = $"a={serverName};b={clientName};protocol={protocol}";
        string authParams = $"a={serverName};b={clientName}";
        byte[] serverToClientKey = HKDF.Expand(HashAlgorithmName.SHA256, prk, StreamKeySize, Encoding.UTF8.GetBytes("a_to_b;" + connectionParams));
        byte[] clientToServerKey = HKDF.Expand(HashAlgorithmName.SHA256, prk, StreamKeySize, Encoding.UTF8.GetBytes("b_to_a;" + connectionParams));
        byte[] authSignatureKey = HKDF.Expand(HashAlgorithmName.SHA256, prk, 32, Encoding.UTF8.GetBytes("authenticate;" + authParams));
        byte[] integritySignatureKey = HKDF.Expand(HashAlgorithmName.SHA256, prk, 32, Encoding.UTF8.GetBytes("verify;" + authParams));

        byte[] integrityDigest = ComputeIntegrityDigest(
            integritySignatureKey, protocol, salt, authenticationRequested, serverName, serverKeyDer, clientName, clientKeyDer);

        // The join digest the client presents to the session service (SessionKeys.computeKeysAuthenticationDigest).
        byte[] authDigest;
        using (var authMac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, authSignatureKey))
        {
            authMac.AppendData(serverKeyDer);
            authMac.AppendData([DigestSeparator]);
            authMac.AppendData(clientKeyDer);
            authDigest = authMac.GetHashAndReset();
        }

        string sessionServerId = Base32HexEncode(authDigest.AsSpan(0, SessionServerDigestBytes));

        // The IVs (StreamCryptoUtils.IVGenerator): one java.util.Random seeded with Arrays.hashCode of the
        // integrity digest; the first 16 bytes go to server-to-client, the next to client-to-server.
        var ivRandom = new JavaRandom(JavaRandom.ByteArrayHashCode(integrityDigest));
        byte[] serverToClientIv = new byte[StreamKeySize];
        ivRandom.NextBytes(serverToClientIv);
        byte[] clientToServerIv = new byte[StreamKeySize];
        ivRandom.NextBytes(clientToServerIv);

        return new SessionKeys(
            serverToClientKey, clientToServerKey, serverToClientIv, clientToServerIv,
            integrityDigest, sessionServerId, authenticationRequested);
    }

    /// <summary>SessionKeys.computeIntegrityDigest: HMAC-SHA256 over protocol number, salt, authentication flag, and both peers' names and encoded keys, all separated by 0x2B. This is the signature the serverbound <c>key</c> packet carries and the seed of both IVs.</summary>
    public static byte[] ComputeIntegrityDigest(
        byte[] integritySignatureKey,
        int protocol,
        long salt,
        bool authenticationRequested,
        string serverName,
        byte[] serverKeyDer,
        string clientName,
        byte[] clientKeyDer)
    {
        byte[] protocolBytes = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(protocolBytes, protocol);
        byte[] saltBytes = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(saltBytes, salt);
        byte[] nameA = Encoding.UTF8.GetBytes(serverName);
        byte[] nameB = Encoding.UTF8.GetBytes(clientName);

        using var mac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, integritySignatureKey);
        mac.AppendData(protocolBytes);
        mac.AppendData([DigestSeparator]);
        mac.AppendData(saltBytes);
        mac.AppendData([DigestSeparator]);
        mac.AppendData([(byte)(authenticationRequested ? 1 : 2)]);
        mac.AppendData([DigestSeparator]);
        mac.AppendData(nameA);
        mac.AppendData([DigestSeparator]);
        mac.AppendData(serverKeyDer);
        mac.AppendData([DigestSeparator]);
        mac.AppendData(nameB);
        mac.AppendData([DigestSeparator]);
        mac.AppendData(clientKeyDer);
        return mac.GetHashAndReset();
    }

    private static byte[] BuildFixedSaltTail()
    {
        byte[] tail = new byte[24];
        BinaryPrimitives.WriteInt64BigEndian(tail.AsSpan(0, 8), 3195254534265565831L);
        BinaryPrimitives.WriteInt64BigEndian(tail.AsSpan(8, 8), 8302438179253405948L);
        BinaryPrimitives.WriteInt64BigEndian(tail.AsSpan(16, 8), 6794457759077931664L);
        return tail;
    }

    /// <summary>commons-codec's Base32 with the hex encode table (RFC 4648 base32hex, digits first). 25 bytes encode to exactly 40 characters with no padding.</summary>
    private static string Base32HexEncode(ReadOnlySpan<byte> data)
    {
        var chars = new char[data.Length * 8 / 5];
        int bitBuffer = 0;
        int bitCount = 0;
        int at = 0;
        foreach (byte b in data)
        {
            bitBuffer = (bitBuffer << 8) | b;
            bitCount += 8;
            while (bitCount >= 5)
            {
                bitCount -= 5;
                chars[at++] = Base32HexAlphabet[(bitBuffer >> bitCount) & 0x1F];
            }
        }

        return new string(chars);
    }
}
