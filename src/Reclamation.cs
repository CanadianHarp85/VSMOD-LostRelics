using System;
using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace LostRelics
{
    /// <summary>
    /// Necklace of Reclamation: when you die wearing it charged, you respawn within 16 blocks of where you died,
    /// get a magic steel pickaxe for 90 s and are invisible to enemies for 90 s. Then it needs 12 hours of real
    /// play time (worn, while online) to recharge.
    /// </summary>
    public static class Reclamation
    {
        public const string RechargeAttr = "lrRechargeSec";
        public const int RechargeSeconds = 12 * 60 * 60;
        public const int EffectMs = 90 * 1000;
        public const string HiddenAttr = "lostrelics:hiddenUntil";

        static ICoreServerAPI sapi;
        static readonly Dictionary<string, Vec3d> pendingRespawn = new Dictionary<string, Vec3d>();
        static int tick;

        public static long NowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public static bool IsHidden(Entity e)
        {
            return e is EntityPlayer && e.WatchedAttributes.GetLong(HiddenAttr) > NowMs;
        }

        public static void StartServer(ICoreServerAPI api)
        {
            sapi = api;
            pendingRespawn.Clear();
            api.Event.PlayerDeath += (plr, src) => TryTrigger(plr);
            api.Event.PlayerRespawn += OnRespawn;
            api.Event.RegisterGameTickListener(OnTick1s, 1000);
        }

        /// <summary>Called on death (before jewelry may be dropped). Safe to call twice.</summary>
        public static void TryTrigger(IPlayer player)
        {
            if (player?.Entity == null || pendingRespawn.ContainsKey(player.PlayerUID)) return;
            var inv = LostRelicsMod.ServerInstance?.GetServerInv(player.PlayerUID);
            if (inv == null) return;
            foreach (var slot in inv)
            {
                var st = slot.Itemstack;
                if (st?.Collectible.Code.Domain != LostRelicsMod.Domain || st.Collectible.Code.Path != "necklace-reclamation") continue;
                if (st.Attributes.GetInt(RechargeAttr, 0) > 0) return;
                st.Attributes.SetInt(RechargeAttr, RechargeSeconds);
                slot.MarkDirty();
                pendingRespawn[player.PlayerUID] = player.Entity.Pos.XYZ.Clone();
                return;
            }
        }

        static void OnRespawn(IServerPlayer player)
        {
            if (!pendingRespawn.TryGetValue(player.PlayerUID, out var deathPos)) return;
            pendingRespawn.Remove(player.PlayerUID);

            var spot = FindSpot(deathPos, player.Entity.Pos.Dimension) ?? deathPos;
            // Let the vanilla respawn finish first, then move the player.
            sapi.Event.RegisterCallback(dt =>
            {
                if (player.Entity == null) return;
                player.Entity.TeleportToDouble(spot.X, spot.Y, spot.Z);
                player.Entity.WatchedAttributes.SetLong(HiddenAttr, NowMs + EffectMs);

                var pick = sapi.World.GetItem(new AssetLocation(LostRelicsMod.Domain, "reclamationpick"));
                if (pick != null)
                {
                    var stack = new ItemStack(pick);
                    stack.Attributes.SetLong(ItemTempPickaxe.ExpireAttr, NowMs + EffectMs);
                    if (!player.InventoryManager.TryGiveItemstack(stack, true)) sapi.World.SpawnItemEntity(stack, spot);
                }
                Fx.Burst(sapi.World, spot.AddCopy(0, 1, 0), ColorUtil.ToRgba(255, 120, 230, 160), 40);
                sapi.World.PlaySoundAt(new AssetLocation("game:sounds/effect/translocate-breakdimension"), player.Entity, null, true, 24, 0.8f);
                player.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(player.LanguageCode, "lostrelics:reclamation-used"), EnumChatType.Notification);
            }, 300);
        }

        static Vec3d FindSpot(Vec3d around, int dim)
        {
            var ba = sapi.World.BlockAccessor;
            var rand = sapi.World.Rand;
            var pos = new BlockPos(dim);
            for (int attempt = 0; attempt < 40; attempt++)
            {
                int r = attempt < 5 ? 2 : 16;
                int x = (int)around.X + rand.Next(-r, r + 1);
                int z = (int)around.Z + rand.Next(-r, r + 1);
                for (int dy = 8; dy >= -16; dy--)
                {
                    int y = (int)around.Y + dy;
                    if (y < 1) break;
                    pos.Set(x, y - 1, z);
                    var below = ba.GetBlock(pos);
                    if (below.CollisionBoxes == null || below.CollisionBoxes.Length == 0 || below.IsLiquid()) continue;
                    pos.Set(x, y, z);
                    if (!Free(ba, pos)) continue;
                    pos.Set(x, y + 1, z);
                    if (!Free(ba, pos)) continue;
                    return new Vec3d(x + 0.5, y, z + 0.5);
                }
            }
            return null;
        }

        static bool Free(IBlockAccessor ba, BlockPos pos)
        {
            var b = ba.GetBlock(pos);
            if (b.CollisionBoxes != null && b.CollisionBoxes.Length > 0) return false;
            var fluid = ba.GetBlock(pos, BlockLayersAccess.Fluid);
            return fluid == null || !fluid.IsLiquid();
        }

        static void OnTick1s(float dt)
        {
            tick++;
            long now = NowMs;
            foreach (IServerPlayer p in sapi.World.AllOnlinePlayers)
            {
                if (p.Entity == null) continue;
                ItemTempPickaxe.RemoveExpired(p, now);
                if (tick % 60 != 0) continue;

                // Recharge: one minute of play per minute while worn.
                var inv = LostRelicsMod.ServerInstance?.GetServerInv(p.PlayerUID);
                if (inv == null) continue;
                for (int i = 0; i < InventoryJewelry.LiftBagSlot; i++)
                {
                    var slot = inv[i];
                    var st = slot.Itemstack;
                    if (st?.Collectible.Code.Path != "necklace-reclamation" || st.Collectible.Code.Domain != LostRelicsMod.Domain) continue;
                    int left = st.Attributes.GetInt(RechargeAttr, 0);
                    if (left <= 0) continue;
                    left = Math.Max(0, left - 60);
                    if (left == 0) st.Attributes.RemoveAttribute(RechargeAttr);
                    else st.Attributes.SetInt(RechargeAttr, left);
                    slot.MarkDirty();
                    if (left == 0) p.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(p.LanguageCode, "lostrelics:reclamation-ready"), EnumChatType.Notification);
                }
            }
        }

        public static string ChargeText(ItemStack stack)
        {
            int left = stack.Attributes.GetInt(RechargeAttr, 0);
            if (left <= 0) return Lang.Get("lostrelics:reclamation-charged");
            return Lang.Get("lostrelics:reclamation-recharging", left / 3600, (left % 3600) / 60);
        }
    }

    /// <summary>The magic steel pickaxe from the Necklace of Reclamation. Vanishes when its time is up.</summary>
    public class ItemTempPickaxe : Item
    {
        public const string ExpireAttr = "lrExpireAt";

        public static bool Expired(ItemStack st, long now)
        {
            return st?.Collectible is ItemTempPickaxe && st.Attributes.GetLong(ExpireAttr, 0) < now;
        }

        public static void RemoveExpired(IServerPlayer p, long now)
        {
            foreach (var invName in new[] { GlobalConstants.hotBarInvClassName, GlobalConstants.backpackInvClassName, GlobalConstants.mousecursorInvClassName })
            {
                var inv = p.InventoryManager.GetOwnInventory(invName);
                if (inv == null) continue;
                foreach (var slot in inv)
                {
                    if (slot?.Itemstack != null && Expired(slot.Itemstack, now))
                    {
                        slot.Itemstack = null;
                        slot.MarkDirty();
                    }
                }
            }
        }

        public override void OnGroundIdle(EntityItem entityItem)
        {
            base.OnGroundIdle(entityItem);
            if (api.Side == EnumAppSide.Server && Expired(entityItem.Itemstack, Reclamation.NowMs)) entityItem.Die(EnumDespawnReason.Expire);
        }

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            long left = (inSlot.Itemstack.Attributes.GetLong(ExpireAttr, 0) - Reclamation.NowMs) / 1000;
            dsc.AppendLine(Lang.Get("lostrelics:reclamationpick-left", Math.Max(0, left)));
        }
    }
}
