using Umpk.Text;

namespace Umpk.Protocol.Java.Packets;

public static partial class LoginPackets
{
    public static partial class Serverbound
    {
        /// <summary>Encryption response (<c>minecraft:key</c>).</summary>
        public static readonly PacketType<ServerboundKeyPacket> Key =
            new(ProtocolPhase.Login, PacketFlow.Serverbound, Identifier.Minecraft("key"));

        /// <summary>26.4 encryption response (<c>minecraft:key</c>, protocol 778): the same identifier the RSA-era packet answers to, retyped onto the XDH wire form.</summary>
        public static readonly PacketType<ServerboundXdhKeyPacket> XdhKey =
            new(ProtocolPhase.Login, PacketFlow.Serverbound, Identifier.Minecraft("key"));
    }

    public static partial class Clientbound
    {
        /// <summary>26.4 encryption request (<c>minecraft:key</c>, protocol 778): the packet that replaced clientbound <c>hello</c>, retyped onto the XDH wire form.</summary>
        public static readonly PacketType<ClientboundKeyPacket> Key =
            new(ProtocolPhase.Login, PacketFlow.Clientbound, Identifier.Minecraft("key"));
    }
}

/// <summary>Encryption response: the RSA-encrypted shared secret, and either the RSA-encrypted verify token (<see cref="VerifyToken"/>, every era except the two below) or, on the 1.19/1.19.1 signing eras (protocols 759/760) when the login-start carried a profile public key, a signed challenge (<see cref="SignedChallenge"/>) instead. <see cref="VerifyToken"/> is ignored on the wire whenever <see cref="SignedChallenge"/> is set; the two are mutually exclusive, matching vanilla's <c>Either&lt;byte[], Crypt.SaltSignaturePair&gt;</c>.</summary>
public sealed record ServerboundKeyPacket(byte[] SharedSecret, byte[] VerifyToken) : IPacket
{
    /// <inheritdoc />
    public PacketType Type => LoginPackets.Serverbound.Key;

    /// <summary>The 1.19/1.19.1 (protocols 759/760) signed-challenge alternative to <see cref="VerifyToken"/>, used only when the login-start carried a profile public key (so the server already holds it and expects a signature rather than an RSA-encrypted echo of its verify token). Null on an unsigned/no-key send and on every other era; the era codec writes the plain <see cref="VerifyToken"/> form whenever this is null.</summary>
    public SignedChallengeData? SignedChallenge { get; init; }
}

/// <summary>26.4 (protocol 778) encryption request: the session salt, the server's name in the key schedule (vanilla sends the literal <c>server</c>), the server's X.509 XDH (X25519) public key, and whether Mojang session authentication is required. Replaces the RSA-era <see cref="ClientboundHelloPacket"/> — there is no verify token anymore; the client proves possession of the session keys by signing the integrity transcript instead.</summary>
public sealed record ClientboundKeyPacket(
    long Salt,
    string ServerId,
    byte[] PublicKey,
    bool ShouldAuthenticate) : IPacket
{
    /// <inheritdoc />
    public PacketType Type => LoginPackets.Clientbound.Key;
}

/// <summary>26.4 (protocol 778) encryption response (vanilla also names the class <c>ServerboundKeyPacket</c>): the client's X.509 XDH (X25519) public key and the 32-byte HMAC-SHA256 integrity signature over the session transcript, from which both peers derive the stream keys and IVs. There is no RSA-encrypted shared secret — the shared secret is the XDH agreement of the two public keys.</summary>
public sealed record ServerboundXdhKeyPacket(
    byte[] ClientKeyDer,
    byte[] Signature) : IPacket
{
    /// <inheritdoc />
    public PacketType Type => LoginPackets.Serverbound.XdhKey;
}
