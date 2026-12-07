using System;
using ProtoBuf;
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
        const string Channel = "lostrelics-smiting";
        const int Range = 40, Radius = 2, StrikeCount = 3, StrikeIntervalMs = 500;
        const float VanillaLightningDamage = 6;
        static IServerNetworkChannel server;

        [ProtoContract]
        public class Flash
        {
            [ProtoMember(1)] public double X;
            [ProtoMember(2)] public double Y;
            [ProtoMember(3)] public double Z;
            [ProtoMember(4)] public int Dimension;
        }

        public static void StartServer(ICoreServerAPI api)
            => server = api.Network.RegisterChannel(Channel).RegisterMessageType<Flash>();

        public static void StartClient(ICoreClientAPI api)
        {
            api.Network.RegisterChannel(Channel).RegisterMessageType<Flash>().SetMessageHandler<Flash>(flash =>
            {
                if (api.World.Player.Entity.Pos.Dimension != flash.Dimension) return;
                api.ModLoader.GetModSystem<WeatherSystemClient>()?.SpawnLightningFlash(new Vec3d(flash.X, flash.Y, flash.Z));
            });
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
                var flash = new Flash { X = target.X, Y = target.Y, Z = target.Z, Dimension = dimension };
                foreach (var viewer in world.AllOnlinePlayers)
                    if (viewer is IServerPlayer recipient && recipient.Entity.Pos.Dimension == dimension
                        && recipient.Entity.Pos.XYZ.SquareDistanceTo(target) < 192 * 192)
                        server.SendPacket(flash, recipient);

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
