namespace Umpk.Protocol.Java.Crypto;

/// <summary>java.util.Random, reproduced exactly. The 26.4 (protocol 778) session crypto seeds one of these with <c>Arrays.hashCode</c> of the integrity digest and draws the two per-direction 16-byte CFB8 IVs from it, so both peers derive identical IVs without sending them. The Java semantics that differ from a naive port: a 48-bit masked linear congruential generator, <c>next(32)</c> as a signed int, and <c>nextBytes</c> consuming one 32-bit draw per four bytes, low byte first.</summary>
public sealed class JavaRandom
{
    private const long Multiplier = 0x5DEECE66DL;
    private const long Addend = 0xBL;
    private const long Mask = (1L << 48) - 1;

    private long _seed;

    /// <summary>Reproduces <c>new java.util.Random(seed)</c>: the seed is scrambled with the multiplier and masked to 48 bits.</summary>
    public JavaRandom(long seed) => _seed = (seed ^ Multiplier) & Mask;

    /// <summary>java.util.Random.nextInt(): the full 32-bit signed draw.</summary>
    public int NextInt()
    {
        _seed = unchecked(_seed * Multiplier + Addend) & Mask;
        return unchecked((int)(_seed >> 16));
    }

    /// <summary>java.util.Random.nextBytes(byte[]): draws one int per run of up to four bytes and writes them low byte first.</summary>
    public void NextBytes(Span<byte> bytes)
    {
        int i = 0;
        while (i < bytes.Length)
        {
            int rnd = NextInt();
            int n = Math.Min(bytes.Length - i, 4);
            while (n-- > 0)
            {
                bytes[i++] = unchecked((byte)rnd);
                rnd >>= 8;
            }
        }
    }

    /// <summary>java.util.Arrays.hashCode(byte[]): the seed the 26.4 IV generator uses. Java bytes are signed, so each byte contributes its two's-complement value.</summary>
    public static int ByteArrayHashCode(ReadOnlySpan<byte> data)
    {
        int result = 1;
        foreach (byte b in data)
            result = unchecked(31 * result + (sbyte)b);

        return result;
    }
}
