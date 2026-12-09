using Umpk.Text;

namespace Umpk.Protocol.Java.Packets;

public static partial class LoginPackets
{
    public static partial class Clientbound
    {
        /// <summary>26.4 apply-options (<c>minecraft:apply_options</c>, protocol 778).</summary>
        public static readonly PacketType<ClientboundApplyOptionsPacket> ApplyOptions =
            new(ProtocolPhase.Login, PacketFlow.Clientbound, Identifier.Minecraft("apply_options"));
    }
}

/// <summary>26.4 (protocol 778) apply-options: one flags byte telling the client which byte-pipeline options to arm before acknowledging with <c>options_applied</c>. Vanilla's online-mode server sends the encryption flag; the client enables its AES ciphers and answers, and only then does the server arm its own. Replaces the pre-26.4 convention where the client enabled encryption immediately after its key response.</summary>
public sealed record ClientboundApplyOptionsPacket(byte Options) : IPacket
{
    /// <summary>ConnectionOptionsPacket.FLAG_ENCRYPTION: enable the session stream ciphers.</summary>
    public const byte FlagEncryption = 1;

    /// <summary>ConnectionOptionsPacket.FLAG_COMPRESSION: enable the framed-compression pipeline.</summary>
    public const byte FlagCompression = 2;

    /// <inheritdoc />
    public PacketType Type => LoginPackets.Clientbound.ApplyOptions;

    /// <summary>True when the flags carry the encryption bit.</summary>
    public bool IsEncryption => (Options & FlagEncryption) != 0;

    /// <summary>True when the flags carry the compression bit.</summary>
    public bool IsCompression => (Options & FlagCompression) != 0;
}
