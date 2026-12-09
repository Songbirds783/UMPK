using Umpk.Text;

namespace Umpk.Protocol.Java.Packets;

public static partial class LoginPackets
{
    public static partial class Clientbound
    {
        /// <summary>Set-compression threshold (<c>minecraft:login_compression</c>, every era before 26.4).</summary>
        public static readonly PacketType<ClientboundLoginCompressionPacket> LoginCompression =
            new(ProtocolPhase.Login, PacketFlow.Clientbound, Identifier.Minecraft("login_compression"));

        /// <summary>Set-compression threshold under its 26.4 name (<c>minecraft:setup_compression</c>, protocol 778). Same wire as <see cref="LoginCompression"/>; only the identifier moved.</summary>
        public static readonly PacketType<ClientboundLoginCompressionPacket> SetupCompression =
            new(ProtocolPhase.Login, PacketFlow.Clientbound, Identifier.Minecraft("setup_compression"));
    }
}

/// <summary>Set-compression threshold; frames larger than the threshold are zlib-compressed afterward.</summary>
public sealed record ClientboundLoginCompressionPacket(int Threshold) : IPacket
{
    /// <inheritdoc />
    public PacketType Type => LoginPackets.Clientbound.LoginCompression;
}
