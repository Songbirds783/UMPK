# Changelog

This file records notable changes to UMPK.

## 0.9.0-beta.7.5.7 - 2026-12-09

- The entity collider catalog covers 26.4's ice_ball: the frostbite's thrown projectile registers sized(0.25F, 0.25F) with no behavior overrides (26.4-decompiled EntityTypes.java), so the table gains the same entry the other 0.25 throwables carry instead of the player-sized fallback. The audit that found it closed out the 26.4 entity surface: frostbite was already added in 7.5.6, the level_event packet carries raw ids and keeps no id table so 26.4's new event ids (icicle land, zombie↔frostbite conversion) need nothing, and the 26.4 freezing status effect was verified end to end against a live server (dataset registry id 40, the 1.20.5+ update_mob_effect wire form unchanged, self-effect tracking and display already generic).

## 0.9.0-beta.7.5.6 - 2026-12-09

- The entity collider catalog covers 26.4's frostbite: the new ranged zombie registers sized(0.6F, 1.95F) and inherits Zombie's 0.49x0.98 BABY_DIMENSIONS and LivingEntity push without its own canBeCollidedWith or sanitizeScale overrides (26.4-decompiled EntityTypes.java / Frostbite.java / Zombie.java), so the physics table gains the same box the zombie already carries. The physics test count moves 306→307, and the count baseline is recalibrated for the tests the 7.5.5 bump commit added after its baseline was written (game 488→489, protocol 4779→4782, conformance 890→891).

## 0.9.0-beta.7.5.5 - 2026-12-09

- Support Minecraft 26.4 (protocol 778) end to end: the dataset grows the 51st protocol (version "26.4", client jar mapped through the layout oracle), and the descriptor carries the new era along with its component, particle, and argument-type tables. Every checked packet was verified against the 26.4 decompiled client, and the oracle-unchecked ones (disconnect, ping, custom_payload, store_cookie, award_stats, boss_event, bundle, game_rule_values, move_vehicle, chat_session_update, command_suggestion, debug_subscription_request) were confirmed unchanged from 26.3 by direct decompile comparison.
- Component and particle tables grow the 26.4 entries: the entity-state and map-decoration tables renumber, and particles gain the 26.4 registry slots. The entity-position-sync packet moves to its new wire shape — the 26.3 path with a head-yaw float inserted between the pitch and the on-ground bool (26.4-decompiled ClientboundEntityPositionSyncPacket.java) — and the new add_entity_motion packet decodes velocity deltas without teleporting (motion changes apply immediately and do not fight the client's own interpolation the way set-entity-motion teleports do).
- Argument types and the command tree speak 26.4: the argument-property era carries the numeric-flag and literal-suggestion properties the 26.4 brigadier reads (command_argument payloads append the suggestion literals after the node list), brigadier's numeric parsers rename to `minecraft:` namespaced literals (the authored-command witnesses grow a 26.4 value because the old bare names no longer parse), and the configuration-phase DeclareCommands packet decodes the same tree during config instead of only play.
- The 26.4 login handshake replaces the old set-compression-then-encrypt flow: after login-finished the server can send key (an X25519 exchange carrying server id, salt, and DER public key — the client derives session keys through the Java HKDF recipe, signs the transcript hash when the server demands Mojang authentication, and replies with its 32-byte fixed-length key frame), setup_compression, and apply_options (the options byte says which of encryption/compression follow, and the finished packet now trails it). The client follows whichever sequence the server picks: key → XDH reply → join-server auth → options_applied (still plain) → encryption; setup_compression only records its threshold because vanilla arms compression at the login acknowledgement, so the client arms compression behind the finished packet's options byte and sends the acknowledgement uncompressed; offline servers skip straight to finished with no crypto. The login-family codecs split the key packet id by era, and protocol gates enable encryption at apply_options — compression is deliberately NOT gated at setup_compression any more, which a live Fabric 26.4 server exposed as a compressed-read of the uncompressed finished frame.
- The play-family carries the 26.4 recipe-book/advancement/entity-data resends (records grow the fields 26.4 appends, keeping older eras byte-identical), and the item-stack codec binds the 26.4 component ids without touching pre-778 paths. The shared CommonPlayerSpawnInfo block drops its seed long and is-debug bool at 778 (26.4-decompiled CommonPlayerSpawnInfo.java), so JoinGame and Respawn grow V26_4 codecs and the spawn-info wire shape carries the omission flag. Test totals move accordingly (protocol 4739→4779, client 2679→2694, data 1579→1589, conformance 881→890), the count baseline and the entity-position-sync allocation budget are updated, and the citation guard is calibrated to this tree's citation corpus with a real 26.4 decompile citation.

## 0.9.0-beta.7.5.4 - 2026-10-20

- Surface `minecraft:update_tags` from the configuration driver to the applier chain: the phase loop's surfaced-packet list named registry_data and left tag sync on the consumed-and-ignored pile, so a server that (as the 26.3 wire capture from a live server shows) delivers tags exactly once — during CONFIGURATION, never again from play — had them decoded and silently dropped before any applier could see them. Both configuration entries (initial login and the play-to-configuration re-entry) run the same loop, so one fix covers both.
- Install the update-tags packet's `minecraft:enchantment` arm into `ClientState.EnchantmentTags`: tag members arrive as numeric registry ids and resolve into enchantment ids via the just-installed registry, keyed by tag id — the missing half of the enchantment registry, since an `exclusive_set` reference is a `#tag` id that means nothing until the members are known. Members that fail to resolve drop individually (a gap, not a guess), every other registry's tags stay dropped for want of a consumer, and a payload with no enchantment arm leaves the map alone.
- The play-phase slot stays the upstream-declared KnownGap marker, now with a reason that says why: the 26.3 wire capture shows tags arrive exactly once, at the CONFIGURATION-phase wire id, and never at play — so the mid-session re-send is the only unmodelled part, and binding it was tried and reverted when conformance flagged it as redundant against the capture.

## 0.9.0-beta.7.5.3 - 2026-10-20

- The enchantment registry's definition parser lifts the automation fields beyond `max_level`: `anvil_cost` (vanilla's old rarity multiplier), both enchanting-table cost curves (`min_cost`/`max_cost`, read as `base` + `per_level_above_first`), the raw `exclusive_set` holder-set references (plain ids and `#tag` strings, left unexpanded — expanding tags stays the tags update's job), the weighted-random draw `weight` (clamped to the codec's 1-1024 range), and the display name extracted from `description` (its `translate` key — every vanilla enchantment — or literal `text`). `EnchantmentDefinition` grows `AnvilCost`/`MinCost`/`MaxCost`/`ExclusiveSet`/`Weight`/`Description` plus a new `EnchantmentCost` record, elided known-pack entries keep falling back per member, and the remaining definition fields (items, slots, the effect tree) stay unmodelled for want of a consumer.

## 0.9.0-beta.7.5.1 - 2026-10-16

- Install the server's `minecraft:worldgen/biome` registry during configuration: the registry_data packet's biome entries were deliberately dropped as consumerless, but `World.GetBiome` IS the consumer and the world was built over a hardcoded single-entry plains placeholder, so every position decoded a biome palette id that resolved to a guess or to nothing. The install is identity-only (the name-to-id mapping is the whole value; the definition fields stay unmodelled), elided known-pack entries keep their slot, and `SetupWorld` now prefers the server's table over the placeholder. Consumers resolve chunk palettes into named entries through `World.GetBiome` — on 1.20.5+ (protocol 766+) servers; the 764/765 combined NBT blob and older join-game registry paths stay unwritten, so those eras keep the placeholder table. The test-count baseline also catches up on the entity-scale cases the last four bumps forgot to record.

## 0.9.0-beta.7.5 - 2026-10-16

- Review-driven cleanup of the entity collision code, no behaviour change: the `SizeFor` doc now states that the `size` argument is the reported cube size (the `cube_size` key plus one), the data validator whitelists the exact `cube_size|is_baby` key pair instead of every key on index 14, the two physics-view collect passes share one box-building helper, the happy ghast row names its baby arguments like every other entry, and the cube-size read documents its negative-value fallback.

## 0.9.0-beta.7.4 - 2026-10-16

- Size cube-mob collision boxes by the cube_size metadata key (vanilla AbstractCubeMob.ID_SIZE, one below the reported size): slimes, magma cubes, and sulfur cubes stand in typeDimensions x getSize(), so a size-4 slime collides and pushes at its real 2.08x2.08 instead of the size-1 0.52x0.52. Non-cube types are unaffected, and the data validator now whitelists the one index vanilla assigns twice (14, shared by the AgeableMob baby bit and the cube size).

## 0.9.0-beta.7.3 - 2026-10-16

- Collision boxes follow the baby life stage: the `is_baby` metadata bit (index 14, shared by `AgeableMob`/`Zombie`/`Piglin`/`Zoglin`) is decoded on protocol 755+, and the 36 types with an explicit vanilla `BABY_DIMENSIONS` use it (baby zombie 0.49x0.98, baby cow 0.45x0.7, ...); every other type halves its adult box, matching vanilla's default `getAgeScale`. Baby and scale compose multiplicatively as in vanilla; eras without the key read every entity as adult.

## 0.9.0-beta.7.2 - 2026-10-16

- Size entity collision boxes by the server-synced `minecraft:scale` attribute (1.20.5+), clamped through vanilla's `sanitizeScale` bounds (ender dragon 1.0, happy ghast 1.0, shulker 3.0), so `/attribute` resize commands are collided with at their real size.

## 0.9.0-beta.7.1 - 2026-10-16

- Add entity collision physics for the local-player engine: hard colliders (boats, shulkers, happy ghasts) block movement and nearby living entities push it, both transcribed from the vanilla 26.3 client and gated behind the new `ClientFeatures.EntityCollision` switch.

## 0.9.0-beta.7 - 2026-10-11

- Reduce packet-processing allocations with cached session capabilities and callbacks, static border updates, and indexed applier dispatch.
- Initialize only the requested protocol descriptor during version lookup.
- Read buffered frames before creating timeout resources and decode only the requested sound name.

## 0.9.0-beta.6 - 2026-10-10

- Support encrypted offline login without session authentication on Minecraft 1.20.5+ and report authentication separately from encryption.
- Renew Microsoft access tokens during certificate renewal, using the Minecraft token expiry and retaining refresh tokens when no replacement is returned.
- Refresh certificates at their renewal time and serialize concurrent session refreshes.

## 0.9.0-beta.5 - 2026-10-09

- Use the platform AES-CFB8 provider for ARM32 processes while preserving the existing cipher selection on other architectures and the explicit software fallback.

## 0.9.0-beta.4 - 2026-09-30

- Replace the built-in HTTP CONNECT and SOCKS negotiation code with QuickProxyNet while preserving UMPK's proxy factory API and transport lifetime.
- Preserve graceful proxy transport shutdown across operating systems instead of inheriting QuickProxyNet's abortive socket-close default.

## 0.9.0-beta.3 - 2026-09-30

- Add weather snapshots and change events, dropped-item stack snapshots, and caller-supplied verified-navigation options for MCC integrations.
- Correct the NuGet package readme to list Minecraft Java 26.3 (protocol 777) as the newest supported version.

## 0.9.0-beta.2 - 2026-09-22

- Add Minecraft Java 26.3 (protocol 777) support and update affected packet codecs.

## 0.9.0-beta.1 - 2026-09-12

- First public beta release.
