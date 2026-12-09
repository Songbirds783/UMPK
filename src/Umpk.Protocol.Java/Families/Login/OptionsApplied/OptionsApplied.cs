using Umpk.Text;

namespace Umpk.Protocol.Java.Packets;

public static partial class LoginPackets
{
    public static partial class Serverbound
    {
        /// <summary>26.4 options-applied (<c>minecraft:options_applied</c>, protocol 778).</summary>
        public static readonly PacketType<ServerboundOptionsAppliedPacket> OptionsApplied =
            new(ProtocolPhase.Login, PacketFlow.Serverbound, Identifier.Minecraft("options_applied"));
    }
}

/// <summary>26.4 (protocol 778) options-applied: the empty acknowledgement the client sends after arming the options <c>apply_options</c> requested. On the encryption flag the answer goes out in the clear and encryption starts behind it — the server decodes this frame with its inbound cipher still inactive and arms it only after receiving this packet.</summary>
public sealed record ServerboundOptionsAppliedPacket() : IPacket
{
    /// <inheritdoc />
    public PacketType Type => LoginPackets.Serverbound.OptionsApplied;
}
