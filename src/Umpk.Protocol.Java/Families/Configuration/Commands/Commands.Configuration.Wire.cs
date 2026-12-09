using Umpk.Protocol.Java.Packets;

namespace Umpk.Protocol.Java.Codecs;

public static partial class ConfigurationCodecs
{
    /// <summary>Configuration-phase declare-commands (26.4): the common-protocol command tree, bound to the 26.4 wire era. The same codec family serves the play phase through <see cref="CommandTreeCodecs.DeclareCommands"/>.</summary>
    public static readonly PacketCodec<ClientboundConfigCommandsPacket> CommandsClient = CommandTreeCodecs.BuildConfig();

    /// <summary>Adds this packet's timelines to the binding table.</summary>
    internal static void DeclareCommandsConfiguration(PacketBindings bindings)
    {
        // The packet only exists in the configuration phase from 26.4 on (the 764 experiment is covered by no timeline here and stays a marker below 778, matching the server's own phases).
        bindings.Packet(ConfigurationPackets.Clientbound.Commands)
            .From(JavaProtocols.V26_4, ConfigurationCodecs.CommandsClient);
    }
}
