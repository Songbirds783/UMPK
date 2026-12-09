using Umpk.Geometry;
using Umpk.Nbt;
using Umpk.Protocol.Java.Packets;
using Umpk.Text.Serialization;
using static Umpk.Protocol.Java.Codecs.EntityCodecShared;

namespace Umpk.Protocol.Java.Codecs;

internal static partial class EntityMoveCodecs
{
    /// <summary>1.8 relative move + rotation (byte deltas, byte rotations).</summary>
    public static readonly PacketCodec<ClientboundMoveEntityPosRotPacket> MoveEntityPosRotV1_8 =
        PacketCodec<ClientboundMoveEntityPosRotPacket>.Of(
            static (ref PacketWriter w, ClientboundMoveEntityPosRotPacket p, PacketCodecContext _) =>
            {
                w.WriteVarInt(p.EntityId);
                w.WriteSByte((sbyte)p.DeltaX);
                w.WriteSByte((sbyte)p.DeltaY);
                w.WriteSByte((sbyte)p.DeltaZ);
                w.WriteAngle(p.Yaw);
                w.WriteAngle(p.Pitch);
                w.WriteBool(p.OnGround);
            },
            static (ref PacketReader r, PacketCodecContext _) =>
                new ClientboundMoveEntityPosRotPacket(r.ReadVarInt(), r.ReadSByte(), r.ReadSByte(), r.ReadSByte(), r.ReadAngle(), r.ReadAngle(), r.ReadBool()));

    /// <summary>Modern relative move + rotation (short deltas, byte rotations).</summary>
    public static readonly PacketCodec<ClientboundMoveEntityPosRotPacket> MoveEntityPosRotV1_9 =
        PacketCodec<ClientboundMoveEntityPosRotPacket>.Of(
            static (ref PacketWriter w, ClientboundMoveEntityPosRotPacket p, PacketCodecContext _) =>
            {
                w.WriteVarInt(p.EntityId);
                w.WriteShort(p.DeltaX);
                w.WriteShort(p.DeltaY);
                w.WriteShort(p.DeltaZ);
                w.WriteAngle(p.Yaw);
                w.WriteAngle(p.Pitch);
                w.WriteBool(p.OnGround);
            },
            static (ref PacketReader r, PacketCodecContext _) =>
                new ClientboundMoveEntityPosRotPacket(r.ReadVarInt(), r.ReadShort(), r.ReadShort(), r.ReadShort(), r.ReadAngle(), r.ReadAngle(), r.ReadBool()));

    /// <summary>26.3 relative move + rotation (protocol 777): VarInt id, stepped deltas, then byte yaw and pitch.</summary>
    public static readonly PacketCodec<ClientboundMoveEntityPosRotPacket> MoveEntityPosRotV26_3 =
        PacketCodec<ClientboundMoveEntityPosRotPacket>.Of(
            static (ref PacketWriter w, ClientboundMoveEntityPosRotPacket p, PacketCodecContext _) =>
            {
                w.WriteVarInt(p.EntityId);
                WriteSteppedDeltas(ref w, p.Steps, p.DeltaX, p.DeltaY, p.DeltaZ, p.OnGround);
                w.WriteAngle(p.Yaw);
                w.WriteAngle(p.Pitch);
            },
            static (ref PacketReader r, PacketCodecContext _) =>
            {
                int id = r.ReadVarInt();
                var decoded = ReadSteppedDeltas(ref r);
                float yaw = r.ReadAngle();
                float pitch = r.ReadAngle();
                return new ClientboundMoveEntityPosRotPacket(id, decoded.Dx, decoded.Dy, decoded.Dz, yaw, pitch, decoded.OnGround)
                {
                    Steps = decoded.Steps,
                };
            },
            WireShape.Of("varint,varint,varint*(varint,short,short,short),angle,angle"));

    /// <summary>26.4 relative move + rotation (protocol 778): as 26.3 but stepped frames open with a start-immediately flag byte (VecDelta.Stepped's <c>startImmediately</c>); zero-step frames stay three bare shorts.</summary>
    public static readonly PacketCodec<ClientboundMoveEntityPosRotPacket> MoveEntityPosRotV26_4 =
        PacketCodec<ClientboundMoveEntityPosRotPacket>.Of(
            static (ref PacketWriter w, ClientboundMoveEntityPosRotPacket p, PacketCodecContext _) =>
            {
                w.WriteVarInt(p.EntityId);
                WriteSteppedDeltas(ref w, p.Steps, p.DeltaX, p.DeltaY, p.DeltaZ, p.OnGround, p.StartImmediately, wire26_4: true);
                w.WriteAngle(p.Yaw);
                w.WriteAngle(p.Pitch);
            },
            static (ref PacketReader r, PacketCodecContext _) =>
            {
                int id = r.ReadVarInt();
                (IReadOnlyList<EntityMoveStep> steps, short dx, short dy, short dz, bool onGround, bool startImmediately) =
                    ReadSteppedDeltas(ref r, wire26_4: true);
                float yaw = r.ReadAngle();
                float pitch = r.ReadAngle();
                return new ClientboundMoveEntityPosRotPacket(id, dx, dy, dz, yaw, pitch, onGround)
                {
                    Steps = steps,
                    StartImmediately = startImmediately,
                };
            },
            WireShape.Of("varint,varint,bool?,varint*(varint,short,short,short),angle,angle"));

    /// <summary>Adds this packet's timelines to the binding table.</summary>
    internal static void DeclareMoveEntityPosRot(PacketBindings bindings)
    {
        bindings.Packet(EntityPackets.Clientbound.MoveEntityPosRot)
            .From(JavaProtocols.V1_8, EntityMoveCodecs.MoveEntityPosRotV1_8)
            .From(JavaProtocols.V1_9, EntityMoveCodecs.MoveEntityPosRotV1_9)
            .From(JavaProtocols.V26_3, EntityMoveCodecs.MoveEntityPosRotV26_3)
            .From(JavaProtocols.V26_4, EntityMoveCodecs.MoveEntityPosRotV26_4)
            .AliasedAs(Identifier.Minecraft("move_entity_position_rotation"));
    }
}
