using Umpk.Nbt;
using Umpk.Protocol.Java.Packets;
using Umpk.Text.Serialization;
using static Umpk.Protocol.Java.Codecs.LoginConfigWire;

namespace Umpk.Protocol.Java.Codecs;

public static partial class LoginCodecs
{
    /// <summary>The 778 apply-options: a single flags byte.</summary>
    public static readonly PacketCodec<ClientboundApplyOptionsPacket> ApplyOptions =
        PacketCodec<ClientboundApplyOptionsPacket>.Of(
            static (ref PacketWriter w, ClientboundApplyOptionsPacket p, PacketCodecContext _) => w.WriteByte(p.Options),
            static (ref PacketReader r, PacketCodecContext _) => new ClientboundApplyOptionsPacket(r.ReadByte()),
            WireShape.Of("options_byte"));

    /// <summary>Adds this packet's timelines to the binding table.</summary>
    internal static void DeclareApplyOptions(PacketBindings bindings)
    {
        bindings.Packet(LoginPackets.Clientbound.ApplyOptions)
            .From(JavaProtocols.V26_4, LoginCodecs.ApplyOptions);
    }
}
