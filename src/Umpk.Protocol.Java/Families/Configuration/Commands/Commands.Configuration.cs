namespace Umpk.Protocol.Java.Packets;

public static partial class ConfigurationPackets
{
    public static partial class Clientbound
    {
        /// <summary>Declare-commands (<c>minecraft:commands</c>). A 1.20.5-era experiment (protocol 764) that vanished afterwards; 26.4 brings it back when the packet moved to the common protocol (config id 21), so a 778 server can push the command tree before login-acknowledgement.</summary>
        public static readonly PacketType<ClientboundConfigCommandsPacket> Commands =
            new(ProtocolPhase.Configuration, PacketFlow.Clientbound, Identifier.Minecraft("commands"));
    }
}

/// <summary>The configuration-phase declare-commands payload: the identical wire model as the play-phase <see cref="ClientboundCommandsPacket"/>, kept as its own record because a packet type binds one CLR payload type.</summary>
public sealed record ClientboundConfigCommandsPacket(CommandTreeData Tree) : IPacket
{
    /// <inheritdoc />
    public PacketType Type => ConfigurationPackets.Clientbound.Commands;
}
