using Umpk.Geometry;
using Umpk.Nbt;
using Umpk.Protocol.Java.Packets;
using Umpk.Text.Serialization;
using static Umpk.Protocol.Java.Codecs.EntityCodecShared;

namespace Umpk.Protocol.Java.Codecs;

internal static partial class EntityMoveCodecs
{
    /// <summary>26.4 add-entity motion: VarInt entity id, then the low-precision quantized impulse block (<c>Vec3.LP_STREAM_CODEC</c> / <c>LpVec3</c>), carried raw like set_entity_motion's velocity block so the frame round-trips byte-exactly.</summary>
    public static readonly PacketCodec<ClientboundAddEntityMotionPacket> AddEntityMotionV26_4 =
        PacketCodec<ClientboundAddEntityMotionPacket>.Of(
            static (ref PacketWriter w, ClientboundAddEntityMotionPacket p, PacketCodecContext _) =>
            {
                w.WriteVarInt(p.EntityId);
                w.WriteBytes(p.ImpulseRaw ?? [0]);
            },
            static (ref PacketReader r, PacketCodecContext _) =>
                new ClientboundAddEntityMotionPacket(r.ReadVarInt(), ReadLpVec3(ref r)),
            WireShape.Of("varint,lp_vec3"));

    /// <summary>Adds this packet's timelines to the binding table.</summary>
    internal static void DeclareAddEntityMotion(PacketBindings bindings)
    {
        bindings.Packet(EntityPackets.Clientbound.AddEntityMotion)
            .From(JavaProtocols.V26_4, EntityMoveCodecs.AddEntityMotionV26_4);
    }
}
