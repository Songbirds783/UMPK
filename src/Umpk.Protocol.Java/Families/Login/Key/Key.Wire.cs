using Umpk.Nbt;
using Umpk.Protocol.Java.Crypto;
using Umpk.Protocol.Java.Packets;
using Umpk.Text.Serialization;
using static Umpk.Protocol.Java.Codecs.LoginConfigWire;

namespace Umpk.Protocol.Java.Codecs;

public static partial class LoginCodecs
{
    // Serverbound encryption response

    /// <summary>Encryption response (shared secret + verify token, both byte arrays).</summary>
    public static readonly PacketCodec<ServerboundKeyPacket> Key =
        PacketCodec<ServerboundKeyPacket>.Of(
            static (ref PacketWriter w, ServerboundKeyPacket p, PacketCodecContext _) =>
            {
                w.WriteByteArray(p.SharedSecret);
                w.WriteByteArray(p.VerifyToken);
            },
            static (ref PacketReader r, PacketCodecContext _) =>
                new ServerboundKeyPacket(r.ReadByteArray().ToArray(), r.ReadByteArray().ToArray()),
            WireShape.Of("bytes,bytes"));

    /// <summary>Adds this packet's timelines to the binding table.</summary>
    internal static void DeclareKey(PacketBindings bindings)
    {
        // The encryption response is the plain shared-secret + verify-token shape on every protocol EXCEPT 759/760: those two wrap the second field in vanilla's Either<byte[], Crypt.SaltSignaturePair>, read UNCONDITIONALLY that way regardless of whether login-start carried a profile key. 761+ reverts to plain once the key moves out of login-start entirely. Protocol 778 retypes the packet entirely: the RSA handshake is replaced by X25519 + HKDF (see XdhKeyV26_4). See LoginCodecs.KeyV1_19 for the wire evidence.
        bindings.Packet(LoginPackets.Serverbound.Key)
            .From(JavaProtocols.V1_8, LoginCodecs.Key)
            .From(JavaProtocols.V1_19, LoginCodecs.KeyV1_19)
            .From(JavaProtocols.V1_19_3, LoginCodecs.Key)
            .FromAs(JavaProtocols.V26_4, LoginPackets.Serverbound.XdhKey, LoginCodecs.XdhKeyV26_4);
    }

    /// <summary>759/760: shared secret, then Either&lt;verify token, salt+signature&gt;.</summary>
    public static readonly PacketCodec<ServerboundKeyPacket> KeyV1_19 =
        PacketCodec<ServerboundKeyPacket>.Of(
            static (ref PacketWriter w, ServerboundKeyPacket p, PacketCodecContext _) =>
            {
                w.WriteByteArray(p.SharedSecret);
                if (p.SignedChallenge is { } challenge)
                {
                    w.WriteBool(false); // Either: right = signed challenge
                    w.WriteLong(challenge.Salt);
                    w.WriteByteArray(challenge.Signature);
                }
                else
                {
                    w.WriteBool(true); // Either: left = plain (RSA-encrypted) verify token
                    w.WriteByteArray(p.VerifyToken);
                }
            },
            static (ref PacketReader r, PacketCodecContext _) =>
            {
                byte[] sharedSecret = r.ReadByteArray().ToArray();
                if (r.ReadBool())
                {
                    byte[] verifyToken = r.ReadByteArray().ToArray();
                    return new ServerboundKeyPacket(sharedSecret, verifyToken);
                }

                long salt = r.ReadLong();
                byte[] signature = r.ReadByteArray().ToArray();
                return new ServerboundKeyPacket(sharedSecret, [])
                {
                    SignedChallenge = new SignedChallengeData(salt, signature),
                };
            });

    /// <summary>True for protocols 759 and 760, whose serverbound <c>key</c> packet selects either a verify token or a signed challenge. Other protocols carry the plain verify-token shape.</summary>
    /// <remarks>The plain shape has no discriminator and always writes <c>VerifyToken</c>. Protocols 759 and 760 replace that field with the salt and signature when the signed arm is selected. Choosing the signed arm for a plain-shape protocol would encode an invalid zero-length challenge.</remarks>
    internal static bool KeyPacketIsEitherWrapped(int protocol) =>
        protocol >= JavaProtocols.V1_19 && protocol < JavaProtocols.V1_19_3;

    // 26.4 (protocol 778): the XDH handshake, replacing the RSA request/response entirely.

    /// <summary>The max byte length vanilla's <c>ByteBufCodecs.byteArray(256 + 128)</c> allows for an XDH SubjectPublicKeyInfo (X509_XDH_PUBLIC_KEY uses maxKeySize 128).</summary>
    private const int MaxXdhKeyDerLength = 256 + 128;

    /// <summary>The 778 clientbound <c>key</c>: big-endian salt long, server name string (cap 20), length-prefixed X.509 XDH public key, authenticate flag.</summary>
    public static readonly PacketCodec<ClientboundKeyPacket> KeyRequestV26_4 =
        PacketCodec<ClientboundKeyPacket>.Of(
            static (ref PacketWriter w, ClientboundKeyPacket p, PacketCodecContext _) =>
            {
                w.WriteLong(p.Salt);
                w.WriteString(p.ServerId, 20);
                w.WriteByteArray(p.PublicKey);
                w.WriteBool(p.ShouldAuthenticate);
            },
            static (ref PacketReader r, PacketCodecContext _) =>
            {
                long salt = r.ReadLong();
                string serverId = r.ReadString(20);
                byte[] key = r.ReadByteArray().ToArray();
                bool authenticate = r.ReadBool();
                return new ClientboundKeyPacket(salt, serverId, key, authenticate);
            },
            WireShape.Of("salt_long,string,x509_xdh_key,bool"));

    /// <summary>The 778 serverbound <c>key</c>: length-prefixed X.509 XDH public key, then a FIXED 32-byte signature with no length prefix (vanilla's <c>fixedSizeByteArray(32)</c>).</summary>
    public static readonly PacketCodec<ServerboundXdhKeyPacket> XdhKeyV26_4 =
        PacketCodec<ServerboundXdhKeyPacket>.Of(
            static (ref PacketWriter w, ServerboundXdhKeyPacket p, PacketCodecContext _) =>
            {
                w.WriteByteArray(p.ClientKeyDer);
                if (p.Signature.Length != SessionCrypto.IntegrityDigestSize)
                    throw new ArgumentException(
                        $"The 26.4 integrity signature is exactly {SessionCrypto.IntegrityDigestSize} bytes; got {p.Signature.Length}.");

                w.WriteBytes(p.Signature);
            },
            static (ref PacketReader r, PacketCodecContext _) =>
            {
                byte[] key = r.ReadByteArray().ToArray();
                byte[] signature = r.ReadBytes(SessionCrypto.IntegrityDigestSize).ToArray();
                return new ServerboundXdhKeyPacket(key, signature);
            },
            WireShape.Of("x509_xdh_key,signature32"));

    /// <summary>Adds the 778 clientbound <c>key</c> timeline to the binding table. The RSA-era clientbound request answers to <c>minecraft:hello</c> (see DeclareHello); 26.4 renamed the encryption request to <c>minecraft:key</c> and re-typed it, so this is a separate packet identity that only exists from 778 onward.</summary>
    internal static void DeclareKeyRequest(PacketBindings bindings)
    {
        bindings.Packet(LoginPackets.Clientbound.Key)
            .From(JavaProtocols.V26_4, LoginCodecs.KeyRequestV26_4);
    }
}
