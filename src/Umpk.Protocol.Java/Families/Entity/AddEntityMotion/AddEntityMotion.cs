using Umpk.Geometry;
using Umpk.Text;

namespace Umpk.Protocol.Java.Packets;

public static partial class EntityPackets
{
    public static partial class Clientbound
    {
        /// <summary>Add-entity motion (<c>minecraft:add_entity_motion</c>, 26.4+).</summary>
        public static readonly PacketType<ClientboundAddEntityMotionPacket> AddEntityMotion =
            new(ProtocolPhase.Play, PacketFlow.Clientbound, Identifier.Minecraft("add_entity_motion"));
    }
}

/// <summary>Add-entity motion (26.4+): an entity id plus the low-precision quantized impulse block (<c>Vec3.LP_STREAM_CODEC</c> / <c>LpVec3</c>), the same variable-length velocity body set_entity_motion has carried since 1.21.9. The block has no lossless fixed model and is carried raw in <see cref="ImpulseRaw"/>.</summary>
public sealed record ClientboundAddEntityMotionPacket(int EntityId, byte[] ImpulseRaw) : IPacket
{
    /// <inheritdoc />
    public PacketType Type => EntityPackets.Clientbound.AddEntityMotion;
}
