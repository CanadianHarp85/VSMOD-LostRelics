using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace LostRelics
{
    public class ItemSpellbinding : ItemRelicScroll
    {
        const int BookCooldownMs = 0;
        protected override bool Reusable => true;
        protected override int CooldownMs => BookCooldownMs;

        protected override string KindFor(ItemStack stack)
        {
            return stack?.Attributes.GetString("boundScroll") switch
            {
                string kind when kind is "avaloy" or "valkoyev" or "ascendance" or "reconstruction" or "smiting" => kind,
                _ => null
            };
        }

        public override bool MatchesForCrafting(ItemStack stack, IRecipeBase recipe, IRecipeIngredient ingredient)
            => !stack.Attributes.HasAttribute("boundScroll") && base.MatchesForCrafting(stack, recipe, ingredient);

        public override string GetHeldItemName(ItemStack stack)
        {
            var kind = KindFor(stack);
            return kind == null ? base.GetHeldItemName(stack)
                : Lang.Get("lostrelics:spellbinding-bound", Lang.Get("lostrelics:spellbinding-kind-" + kind));
        }
    }

    internal static class Smiting
    {
        const int Range = 40, Radius = 2, StrikeCount = 3, StrikeIntervalMs = 500;
        const float VanillaLightningDamage = 6;
        // The flash is sent to clients through the caster's synced attributes, not a network
        // channel: no protobuf message types (they caused load-time crashes in our other mods).
        const string FlashAttr = "lostrelics:smiteflash";

        public static void StartServer(ICoreServerAPI api) { }

        public static void StartClient(ICoreClientAPI api)
        {
            var seen = new System.Collections.Generic.Dictionary<long, int>();
            api.Event.RegisterGameTickListener(_ =>
            {
                var me = api.World.Player?.Entity;
                if (me == null) return;
                foreach (var plr in api.World.AllOnlinePlayers)
                {
                    var tree = plr.Entity?.WatchedAttributes.GetTreeAttribute(FlashAttr);
                    if (tree == null) continue;
                    int seq = tree.GetInt("seq");
                    bool known = seen.TryGetValue(plr.Entity.EntityId, out int last);
                    seen[plr.Entity.EntityId] = seq;
                    // First sight of a player only records the counter, so old strikes never replay.
                    if (!known || seq == last || me.Pos.Dimension != tree.GetInt("dim")) continue;
                    api.ModLoader.GetModSystem<WeatherSystemClient>()?.SpawnLightningFlash(
                        new Vec3d(tree.GetDouble("x"), tree.GetDouble("y"), tree.GetDouble("z")));
                }
            }, 50);
        }

        public static bool Cast(ICoreServerAPI api, EntityPlayer caster, IServerPlayer player)
        {
            var world = api.World;
            int dimension = caster.Pos.Dimension;
            double offset = caster.Pos.InternalY - caster.Pos.Y;
            var from = caster.Pos.XYZ.Add(0, caster.LocalEyePos.Y + offset, 0);
            var limit = from + caster.Pos.GetViewVector().ToVec3d().Normalize() * Range;
            BlockSelection block = null;
            EntitySelection entity = null;
            world.RayTraceForSelection(from, limit, ref block, ref entity,
                (pos, b) => b.Id != 0 && !b.IsLiquid(), e => e != caster && e.Alive && e.Pos.Dimension == dimension);
            Vec3d target;
            if (entity?.Entity != null) target = entity.Entity.Pos.XYZ.Add(0, 0.5, 0);
            else if (block != null)
            {
                target = new Vec3d(block.Position.X + block.HitPosition.X, block.Position.Y + block.HitPosition.Y,
                    block.Position.Z + block.HitPosition.Z);
            }
            else
            {
                block = null;
                entity = null;
                // The range limit is horizontal in empty air, then the strike drops to terrain.
                limit.Y = Math.Clamp(limit.Y, offset + 1, offset + world.BlockAccessor.MapSizeY - 1);
                world.RayTraceForSelection(limit, new Vec3d(limit.X, offset, limit.Z), ref block, ref entity,
                    (pos, b) => b.Id != 0 && !b.IsLiquid(), _ => false);
                if (block == null) return false;
                target = new Vec3d(limit.X, block.Position.Y + block.HitPosition.Y, limit.Z);
            }
            var at = new BlockPos((int)Math.Floor(target.X), (int)Math.Floor(target.Y), (int)Math.Floor(target.Z), dimension);
            if (!world.Claims.TryAccess(player, at, EnumBlockAccessFlags.Use)) return false;
            Strike();
            for (int i = 1; i < StrikeCount; i++) api.Event.RegisterCallback(_ => Strike(), i * StrikeIntervalMs);
            return true;

            void Strike()
            {
                if (!caster.Alive || caster.Pos.Dimension != dimension || !world.Claims.TryAccess(player, at, EnumBlockAccessFlags.Use)) return;
                var tree = caster.WatchedAttributes.GetOrAddTreeAttribute(FlashAttr);
                tree.SetInt("seq", tree.GetInt("seq") + 1);
                tree.SetDouble("x", target.X);
                tree.SetDouble("y", target.Y);
                tree.SetDouble("z", target.Z);
                tree.SetInt("dim", dimension);
                caster.WatchedAttributes.MarkPathDirty(FlashAttr);

                foreach (var e in world.GetEntitiesAround(target, Radius, Radius,
                    e => e != caster && e.Alive && e is EntityAgent && e.Pos.Dimension == dimension))
                {
                    if (e.Pos.XYZ.SquareDistanceTo(target) > Radius * Radius
                        || !world.Claims.TryAccess(player, e.Pos.AsBlockPos, EnumBlockAccessFlags.Use)) continue;
                    if (e is EntityPlayer victim &&
                        (!world.Config.GetBool("allowPvP", true) || !player.HasPrivilege(Privilege.attackplayers))) continue;
                    if (e is not EntityPlayer && !player.HasPrivilege(Privilege.attackcreatures)) continue;
                    e.ReceiveDamage(new DamageSource
                    {
                        Source = EnumDamageSource.Player, SourceEntity = caster, CauseEntity = caster,
                        Type = EnumDamageType.Electricity
                    }, VanillaLightningDamage);
                }
            }
        }
    }
}
