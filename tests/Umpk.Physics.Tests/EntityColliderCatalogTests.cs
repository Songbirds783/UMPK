using Xunit;

namespace Umpk.Physics.Tests;

/// <summary>Spot checks against the hand-curated catalog: the transcribed vanilla values, the two behavior flags, and the 0.6x1.8 fallback.</summary>
public sealed class EntityColliderCatalogTests
{
    [Fact]
    public void Boats_AreHardColliders()
    {
        EntityColliderInfo boat = EntityColliderCatalog.Lookup("oak_boat");
        Assert.Equal(1.375, boat.Width, 6);
        Assert.Equal(0.5625, boat.Height, 6);
        Assert.True(boat.HardCollider);
        Assert.False(boat.Living);
    }

    [Fact]
    public void NamespacedIds_ResolveByBarePath()
    {
        Assert.Equal(EntityColliderCatalog.Lookup("zombie"), EntityColliderCatalog.Lookup("minecraft:zombie"));
    }

    [Fact]
    public void Shulker_AndHappyGhast_AreHardColliders()
    {
        Assert.True(EntityColliderCatalog.Lookup("shulker").HardCollider);
        Assert.True(EntityColliderCatalog.Lookup("happy_ghast").HardCollider);
    }

    [Fact]
    public void Minecarts_AreNotHardColliders()
    {
        // Pushable but passable: vanilla canBeCollidedWith stays false, so the player walks through.
        Assert.False(EntityColliderCatalog.Lookup("minecart").HardCollider);
        Assert.True(EntityColliderCatalog.Lookup("minecart").Width < 1.0);
    }

    [Fact]
    public void Mobs_AreLivingPushers_WithVanillaSizes()
    {
        EntityColliderInfo zombie = EntityColliderCatalog.Lookup("zombie");
        Assert.Equal(0.6, zombie.Width, 6);
        Assert.Equal(1.95, zombie.Height, 6);
        Assert.True(zombie.Living);
        Assert.False(zombie.HardCollider);

        Assert.Equal(2.9, EntityColliderCatalog.Lookup("enderman").Height, 6);
        Assert.Equal(1.4, EntityColliderCatalog.Lookup("iron_golem").Width, 6);
        Assert.Equal(16.0, EntityColliderCatalog.Lookup("ender_dragon").Width, 6);
    }

    [Fact]
    public void Frostbite_SharesTheZombieBox()
    {
        // 26.4's frostbite registers sized(0.6F, 1.95F) and inherits Zombie's 0.49x0.98 BABY_DIMENSIONS.
        EntityColliderInfo frostbite = EntityColliderCatalog.Lookup("frostbite");
        Assert.Equal(0.6, frostbite.Width, 6);
        Assert.Equal(1.95, frostbite.Height, 6);
        Assert.True(frostbite.Living);
        Assert.False(frostbite.HardCollider);
        Assert.Equal((0.49, 0.98), frostbite.SizeFor(baby: true, scale: 1.0));
    }

    [Fact]
    public void Player_AndArmorStand_CountAsLiving()
    {
        Assert.True(EntityColliderCatalog.Lookup("player").Living);
        // Armor stand subclasses LivingEntity despite its decoration package placement.
        Assert.True(EntityColliderCatalog.Lookup("armor_stand").Living);
        Assert.Equal(1.975, EntityColliderCatalog.Lookup("armor_stand").Height, 6);
    }

    [Fact]
    public void NonLivingTypes_NeverPush()
    {
        Assert.False(EntityColliderCatalog.Lookup("item").Living);
        Assert.False(EntityColliderCatalog.Lookup("arrow").Living);
        Assert.False(EntityColliderCatalog.Lookup("experience_orb").Living);
        Assert.False(EntityColliderCatalog.Lookup("oak_boat").Living);

        // 26.4's ice_ball joins the other 0.25 throwables rather than riding the player-sized fallback.
        EntityColliderInfo iceBall = EntityColliderCatalog.Lookup("ice_ball");
        Assert.False(iceBall.Living);
        Assert.Equal(0.25, iceBall.Width, 6);
        Assert.Equal(0.25, iceBall.Height, 6);
    }

    [Fact]
    public void UnknownTypes_FallBackToPlayerBox()
    {
        EntityColliderInfo fallback = EntityColliderCatalog.Lookup("some_mod_custom_beast");
        Assert.Equal(0.6, fallback.Width, 6);
        Assert.Equal(1.8, fallback.Height, 6);
        Assert.False(fallback.HardCollider);
        Assert.False(fallback.Living);
    }

    [Fact]
    public void SanitizeBounds_MatchVanillaOverrides()
    {
        // F26.3 sanitizeScale overrides: Shulker clamps to MAX_SCALE 3.0, HappyGhast to 1.0, EnderDragon forces 1.0; everything else is unlimited.
        Assert.Equal(3.0, EntityColliderCatalog.Lookup("shulker").MaxScale, 6);
        Assert.Equal(1.0, EntityColliderCatalog.Lookup("happy_ghast").MaxScale, 6);
        Assert.Equal(1.0, EntityColliderCatalog.Lookup("ender_dragon").MaxScale, 6);
        Assert.Equal(double.PositiveInfinity, EntityColliderCatalog.Lookup("zombie").MaxScale);
        Assert.Equal(double.PositiveInfinity, EntityColliderCatalog.Default.MaxScale);
    }
}
