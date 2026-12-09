using System.Numerics;
using System.Security.Cryptography;

namespace Umpk.Protocol.Java.Crypto;

/// <summary>RFC 7748 X25519 (Curve25519 Diffie-Hellman), the key agreement vanilla 26.4 (protocol 778) replaced the login RSA handshake with. Java exposes it as the XDH algorithm; the .NET BCL has no X25519, so this is a self-contained Montgomery-ladder implementation sized for the one-shot login exchange, not bulk throughput.</summary>
/// <remarks>Scalars and coordinates use the RFC's little-endian 32-byte encodings. On the login wire both peers additionally wrap the raw 32-byte key in a standard X.509 <c>SubjectPublicKeyInfo</c> (Java's <c>X509EncodedKeySpec</c> form for X25519); see <see cref="ToSubjectPublicKeyInfo"/> and <see cref="FromSubjectPublicKeyInfo"/>.</remarks>
public static class X25519
{
    /// <summary>The byte length of a raw X25519 private key, public key, or shared secret.</summary>
    public const int KeySize = 32;

    private static readonly BigInteger FieldPrime = (BigInteger.One << 255) - 19;

    // (A - 2) / 4 for Curve25519, the ladder constant the RFC's pseudocode names a24.
    private static readonly BigInteger A24 = 121665;

    // The u-coordinate of the Curve25519 base point (9), in the RFC's 32-byte little-endian encoding.
    private static readonly byte[] BasePoint =
    [
        9, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
    ];

    /// <summary>The 12-byte X.509 SubjectPublicKeyInfo prefix Java emits for X25519: SEQUENCE { SEQUENCE { OID 1.3.101.110 }, BIT STRING (32 bytes) }.</summary>
    private static readonly byte[] SubjectPublicKeyInfoPrefix =
    [
        0x30, 0x2A, 0x30, 0x05, 0x06, 0x03, 0x2B, 0x65, 0x6E, 0x03, 0x21, 0x00,
    ];

    /// <summary>Generates a clamped 32-byte private key from platform randomness (RFC 7748 §6.1: clear the three low bits, clear the high bit, set the second-highest).</summary>
    public static byte[] GeneratePrivateKey()
    {
        byte[] key = RandomNumberGenerator.GetBytes(KeySize);
        ClampScalar(key);
        return key;
    }

    /// <summary>Derives the raw 32-byte public key: the x-coordinate of <c>scalar * base point</c>.</summary>
    public static byte[] PublicKey(ReadOnlySpan<byte> privateKey) => SharedSecret(privateKey, BasePoint);

    /// <summary>The X25519 function itself: the x-coordinate of <paramref name="privateKey"/> times <paramref name="peerPublicKey"/>, as 32 raw little-endian bytes. The scalar is clamped per the RFC; the coordinate's high bit is masked.</summary>
    public static byte[] SharedSecret(ReadOnlySpan<byte> privateKey, ReadOnlySpan<byte> peerPublicKey)
    {
        BigInteger scalar = DecodeScalar(privateKey);
        BigInteger u = DecodeCoordinate(peerPublicKey);

        // RFC 7748 §5 Montgomery ladder over projective (x, z) coordinates.
        BigInteger x1 = u, x2 = 1, z2 = 0, x3 = u, z3 = 1;
        BigInteger swap = 0;

        for (int t = 254; t >= 0; t--)
        {
            int kt = (int)((scalar >> t) & BigInteger.One);
            swap ^= kt;
            if (swap == 1)
                (x2, x3, z2, z3) = (x3, x2, z3, z2);
            swap = kt;

            BigInteger a = Mod(x2 + z2);
            BigInteger aa = Mod(a * a);
            BigInteger b = Mod(x2 - z2);
            BigInteger bb = Mod(b * b);
            BigInteger e = Mod(aa - bb);
            BigInteger c = Mod(x3 + z3);
            BigInteger d = Mod(x3 - z3);
            BigInteger da = Mod(d * a);
            BigInteger cb = Mod(c * b);
            BigInteger dacb = Mod(da + cb);
            BigInteger dacbMinus = Mod(da - cb);
            x3 = Mod(dacb * dacb);
            z3 = Mod(u * dacbMinus * dacbMinus);
            x2 = Mod(aa * bb);
            z2 = Mod(e * (aa + A24 * e));
        }

        if (swap == 1)
            (x2, x3, z2, z3) = (x3, x2, z3, z2);

        // z2 is never zero for a valid exchange; the inverse is Fermat's little theorem.
        BigInteger z2Inverse = BigInteger.ModPow(z2, FieldPrime - 2, FieldPrime);
        return EncodeCoordinate(Mod(x2 * z2Inverse));
    }

    /// <summary>Wraps a raw 32-byte public key in the X.509 SubjectPublicKeyInfo form the 778 login wire carries (Java's <c>X509EncodedKeySpec</c> XDH encoding).</summary>
    public static byte[] ToSubjectPublicKeyInfo(ReadOnlySpan<byte> rawPublicKey)
    {
        if (rawPublicKey.Length != KeySize)
            throw new ArgumentException($"An X25519 public key is {KeySize} bytes.", nameof(rawPublicKey));

        byte[] der = new byte[SubjectPublicKeyInfoPrefix.Length + KeySize];
        SubjectPublicKeyInfoPrefix.CopyTo(der, 0);
        rawPublicKey.CopyTo(der.AsSpan(SubjectPublicKeyInfoPrefix.Length));
        return der;
    }

    /// <summary>Extracts the raw 32-byte key out of the X.509 SubjectPublicKeyInfo a 778 <c>key</c> packet carries.</summary>
    public static byte[] FromSubjectPublicKeyInfo(ReadOnlySpan<byte> der)
    {
        if (der.Length != SubjectPublicKeyInfoPrefix.Length + KeySize
            || !der[..SubjectPublicKeyInfoPrefix.Length].SequenceEqual(SubjectPublicKeyInfoPrefix))
            throw new ArgumentException("Not an X25519 X.509 SubjectPublicKeyInfo (unexpected form or length).", nameof(der));

        return der[SubjectPublicKeyInfoPrefix.Length..].ToArray();
    }

    private static void ClampScalar(Span<byte> key)
    {
        key[0] &= 248;
        key[31] &= 127;
        key[31] |= 64;
    }

    private static BigInteger DecodeScalar(ReadOnlySpan<byte> key)
    {
        if (key.Length != KeySize)
            throw new ArgumentException($"An X25519 private key is {KeySize} bytes.", nameof(key));

        byte[] clamped = key.ToArray();
        ClampScalar(clamped);
        return new BigInteger(clamped); // BigInteger(byte[]) is little-endian, matching the RFC encoding.
    }

    private static BigInteger DecodeCoordinate(ReadOnlySpan<byte> coordinate)
    {
        if (coordinate.Length != KeySize)
            throw new ArgumentException($"An X25519 coordinate is {KeySize} bytes.", nameof(coordinate));

        byte[] masked = coordinate.ToArray();
        masked[31] &= 0x7F;
        return new BigInteger(masked);
    }

    private static byte[] EncodeCoordinate(BigInteger value)
    {
        byte[] raw = value.ToByteArray(); // little-endian, possibly shorter (trimmed zeros) or 33 bytes (sign).
        byte[] result = new byte[KeySize];
        raw.AsSpan(0, Math.Min(raw.Length, KeySize)).CopyTo(result);
        return result;
    }

    private static BigInteger Mod(BigInteger value)
    {
        value %= FieldPrime;
        return value.Sign < 0 ? value + FieldPrime : value;
    }
}
