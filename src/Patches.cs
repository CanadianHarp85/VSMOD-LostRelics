using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace LostRelics
{
    public static class Patches
    {
        static ICoreAPI anyApi;

        public static void Apply(Harmony h, ICoreAPI api)
        {
            anyApi = api;
            var log = api.Logger;

            void Try(string what, Action a)
            {
                try { a(); }
                catch (Exception e) { log.Warning("[lostrelics] Could not patch {0}: {1}", what, e.Message); }
            }

            var me = typeof(Patches);
            HarmonyMethod M(string name) => new HarmonyMethod(me.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public));

            // Belt of Lifting: 5th bag.
            Try("BagInventory.ReloadBagInventory", () => h.Patch(AccessTools.Method(typeof(BagInventory), nameof(BagInventory.ReloadBagInventory)), prefix: M(nameof(ReloadBagPrefix))));
            Try("BagInventory.SaveSlotIntoBag", () => h.Patch(AccessTools.Method(typeof(BagInventory), nameof(BagInventory.SaveSlotIntoBag)), postfix: M(nameof(SaveSlotIntoBagPostfix))));

            // Aqueri Ring: walk on water.
            Try("CollisionTester.ApplyTerrainCollision", () => h.Patch(AccessTools.Method(typeof(CollisionTester), nameof(CollisionTester.ApplyTerrainCollision)), postfix: M(nameof(TerrainCollisionPostfix))));

            // Riftwalker Ring, Necklace of Skulls, Valkoyev Effigy: targeting.
            Try("AI targeting", () =>
            {
                var bases = new[] { typeof(AiTaskBaseTargetable), typeof(AiTaskBaseTargetableR) };
                var asms = new HashSet<Assembly> { typeof(AiTaskBaseTargetable).Assembly, typeof(AiTaskBaseTargetableR).Assembly, typeof(BlockEntityBloomery).Assembly };
                int n = 0;
                foreach (var asm in asms)
                {
                    Type[] types;
                    try { types = asm.GetTypes(); } catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                    foreach (var t in types)
                    {
                        if (!bases.Any(b => b.IsAssignableFrom(t))) continue;
                        var m = t.GetMethod("IsTargetableEntity", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, new[] { typeof(Entity), typeof(float) }, null);
                        if (m == null || m.IsAbstract) continue;
                        h.Patch(m, postfix: M(nameof(TargetablePostfix)));
                        n++;
                    }
                }
                log.Notification("[lostrelics] Patched {0} AI targeting methods.", n);
            });

            // Belt of Light.
            Try("EntityPlayer.LightHsv", () => h.Patch(AccessTools.PropertyGetter(typeof(EntityPlayer), nameof(EntityPlayer.LightHsv)), postfix: M(nameof(LightHsvPostfix))));

            // Gauntlet of Fire: hold hot items.
            Try("InventoryBase.DropSlotIfHot", () => h.Patch(AccessTools.Method(typeof(InventoryBase), nameof(InventoryBase.DropSlotIfHot)), prefix: M(nameof(DropSlotIfHotPrefix))));

            // Glider Frame counts as having a glider.
            Try("ModSystemGliding.HasGlider", () => h.Patch(AccessTools.PropertyGetter(typeof(ModSystemGliding), "HasGlider"), postfix: M(nameof(HasGliderPostfix))));

            // Scroll of Everform.
            Try("RecipeBase.GenerateOutputStack", () => h.Patch(AccessTools.Method(typeof(RecipeBase), nameof(RecipeBase.GenerateOutputStack)), postfix: M(nameof(GenerateOutputPostfix))));
            Try("CollectibleObject.GetMaxDurability", () => h.Patch(AccessTools.Method(typeof(CollectibleObject), nameof(CollectibleObject.GetMaxDurability), new[] { typeof(ItemStack) }), postfix: M(nameof(MaxDurabilityPostfix))));
            Try("ItemShieldFromAttributes.GetMaxDurability", () => h.Patch(AccessTools.Method(typeof(ItemShieldFromAttributes), nameof(CollectibleObject.GetMaxDurability), new[] { typeof(ItemStack) }), postfix: M(nameof(MaxDurabilityPostfix))));

            // Necklace of Procurement.
            Try("EntityStats.GetBlended", () => h.Patch(AccessTools.Method(typeof(EntityStats), nameof(EntityStats.GetBlended)), postfix: M(nameof(GetBlendedPostfix))));
            Try("BlockDropItemStack.GetNextItemStack", () => h.Patch(AccessTools.Method(typeof(BlockDropItemStack), nameof(BlockDropItemStack.GetNextItemStack)), postfix: M(nameof(NextItemStackPostfix))));

            // Jewelry drops on death, like the rest of the inventory (only runs when the world drops inventories).
            Try("PlayerInventoryManager.OnDeath", () => h.Patch(AccessTools.Method(AccessTools.TypeByName("Vintagestory.Common.PlayerInventoryManager"), "OnDeath"), postfix: M(nameof(OnDeathPostfix))));

            // Ancient Chest worldgen.
            Try("BlockSchematic.PlaceEntitiesAndBlockEntities", () => h.Patch(AccessTools.Method(typeof(BlockSchematic), nameof(BlockSchematic.PlaceEntitiesAndBlockEntities)), postfix: M(nameof(SchematicPostfix))));
        }

        // ---------------------------------------------------------------- Belt of Lifting

        static InventoryJewelry JewelryFor(InventoryBase parentinv)
        {
            if (!(parentinv is InventoryBasePlayer) || parentinv.ClassName != GlobalConstants.backpackInvClassName) return null;
            var api = parentinv.Api;
            string uid = OwnerUid(parentinv);
            if (api == null || uid == null) return null;
            if (api.Side == EnumAppSide.Server) return LostRelicsMod.ServerInstance?.GetServerInv(uid);
            var cinv = LostRelicsMod.ClientInstance?.ClientInv;
            return cinv != null && (api as ICoreClientAPI)?.World.Player?.PlayerUID == uid ? cinv : null;
        }

        static string OwnerUid(InventoryBase inv)
        {
            string id = inv.InventoryID, cls = inv.ClassName;
            if (id == null || cls == null || id.Length <= cls.Length + 1) return null;
            return id.Substring(cls.Length + 1);
        }

        static void ReloadBagPrefix(InventoryBase parentinv, ref ItemSlot[] bagSlots)
        {
            if (bagSlots == null || bagSlots.Length != 4) return;
            var jew = JewelryFor(parentinv);
            if (jew == null || !jew.Wears("belt-lifting")) return;
            var extra = jew[InventoryJewelry.LiftBagSlot];
            if (extra?.Itemstack == null) return;
            var arr = new ItemSlot[5];
            Array.Copy(bagSlots, arr, 4);
            arr[4] = extra;
            bagSlots = arr;
        }

        static void SaveSlotIntoBagPostfix(ItemSlotBagContent slot)
        {
            if (slot == null || slot.BagIndex != 4) return;
            var inv = slot.Inventory as InventoryBasePlayer;
            if (inv?.Api?.Side != EnumAppSide.Server) return;
            var player = inv.Api.World.PlayerByUid(OwnerUid(inv));
            LostRelicsMod.ServerInstance?.SaveJewelry(player);
        }

        // ---------------------------------------------------------------- Aqueri Ring

        static void TerrainCollisionPostfix(Entity entity, EntityPos entityPos, ref Vec3d newPosition)
        {
            if (!(entity is EntityPlayer ep) || !LostRelicsMod.Worn(ep, "aqueri")) return;
            if (ep.Controls.Sneak || ep.Controls.IsFlying || ep.MountedOn != null) return;
            if (newPosition.Y >= entityPos.Y + 0.0001) return; // only stop downward movement

            var ba = entity.World.BlockAccessor;
            int bx = (int)Math.Floor(newPosition.X), bz = (int)Math.Floor(newPosition.Z);
            int by = (int)Math.Floor(newPosition.Y - 0.001);
            var p = new BlockPos(bx, by, bz, entityPos.Dimension);
            var fluid = ba.GetBlock(p, BlockLayersAccess.Fluid);
            if (fluid == null || !fluid.IsLiquid() || fluid.LiquidCode != "water") return;
            p.Up();
            var above = ba.GetBlock(p, BlockLayersAccess.Fluid);
            if (above != null && above.IsLiquid()) return; // not the surface
            double surface = by + 1;
            // Only catch players coming from above the surface (so swimmers aren't yanked up).
            if (entityPos.Y < surface - 0.25) return;
            newPosition.Y = surface;
            entityPos.Motion.Y = 0;
            entity.CollidedVertically = true;
        }

        // ---------------------------------------------------------------- AI targeting

        static readonly FieldInfo entityFieldA = AccessTools.Field(typeof(AiTaskBase), "entity");
        static readonly FieldInfo entityFieldR = AccessTools.Field(typeof(AiTaskBaseR), "entity");

        static void TargetablePostfix(object __instance, object[] __args, ref bool __result)
        {
            if (!__result || __args == null || __args.Length == 0) return;
            if (!(__args[0] is EntityPlayer target)) return;
            Entity attacker = null;
            try
            {
                if (__instance is AiTaskBase) attacker = entityFieldA?.GetValue(__instance) as Entity;
                else if (__instance is AiTaskBaseR) attacker = entityFieldR?.GetValue(__instance) as Entity;
            }
            catch { }
            string path = attacker?.Code?.Path;
            if (path == null) return;

            if (path.StartsWith("drifter"))
            {
                if (LostRelicsMod.Worn(target, "riftwalker") || Effigies.InRepelZone(target.Pos.XYZ)) __result = false;
            }
            else if (path.StartsWith("bowtorn"))
            {
                if (LostRelicsMod.Worn(target, "skulls")) __result = false;
            }
        }

        // ---------------------------------------------------------------- Belt of Light

        static readonly byte[] whiteLight = { 0, 0, 14 };

        static void LightHsvPostfix(EntityPlayer __instance, ref byte[] __result)
        {
            if (__instance?.WatchedAttributes == null || !LostRelicsMod.Worn(__instance, "light")) return;
            if (__result == null || __result[2] < whiteLight[2]) __result = whiteLight;
        }

        // ---------------------------------------------------------------- Gauntlet of Fire

        static bool DropSlotIfHotPrefix(ItemSlot slot, IPlayer player)
        {
            if (player?.Entity == null || slot?.Inventory?.ClassName == "craftinggrid") return true;
            return !LostRelicsMod.Worn(player.Entity, "fire");
        }

        // ---------------------------------------------------------------- Glider Frame

        static void HasGliderPostfix(ref bool __result)
        {
            if (__result) return;
            var capi = anyApi as ICoreClientAPI;
            var ent = capi?.World?.Player?.Entity;
            if (ent == null) return;
            var st = ent.RightHandItemSlot?.Itemstack;
            if (st?.Collectible is ItemGliderFrame && ItemGliderFrame.HasGlider(st)) __result = true;
        }

        // ---------------------------------------------------------------- Everform

        static void GenerateOutputPostfix(RecipeBase __instance, ItemSlot[] inputSlots, ItemSlot outputSlot)
        {
            if (!Everform.IsEverformRecipe(__instance)) return;
            Everform.ApplyToOutput(inputSlots, outputSlot);
        }

        static void MaxDurabilityPostfix(ItemStack itemstack, ref int __result)
        {
            if (itemstack?.Attributes == null || __result <= 0) return;
            int n = itemstack.Attributes.GetInt(Everform.CountAttr, 0);
            if (n > 0) __result += n * Everform.Bonus;
        }

        // ---------------------------------------------------------------- Procurement

        static readonly FieldInfo statsEntityField = AccessTools.Field(typeof(EntityStats), "entity");
        [ThreadStatic] static long procurementStamp;

        static void GetBlendedPostfix(EntityStats __instance, string category)
        {
            if (category != "forageDropRate") return;
            var e = statsEntityField?.GetValue(__instance) as Entity;
            if (e?.Api?.Side != EnumAppSide.Server || !LostRelicsMod.Worn(e, "procurement")) return;
            procurementStamp = Environment.TickCount64;
        }

        static void NextItemStackPostfix(ref ItemStack __result)
        {
            if (procurementStamp == 0) return;
            long age = Environment.TickCount64 - procurementStamp;
            if (age > 250) { procurementStamp = 0; return; }
            if (__result == null || __result.Collectible?.Code?.Domain != "game") return;
            procurementStamp = 0;
            __result.StackSize += 1;
        }

        // ---------------------------------------------------------------- Death

        static void OnDeathPostfix(object __instance)
        {
            var player = Traverse.Create(__instance).Field("player").GetValue<IPlayer>();
            if (player?.Entity?.Api?.Side != EnumAppSide.Server) return;
            LostRelicsMod.ServerInstance?.DropJewelryOnDeath(player);
        }

        // ---------------------------------------------------------------- Worldgen

        static void SchematicPostfix(BlockSchematic __instance, IBlockAccessor blockAccessor, IWorldAccessor worldForCollectibleResolve, BlockPos startPos)
        {
            try { AncientChestWorldgen.AfterSchematicPlaced(__instance, blockAccessor, worldForCollectibleResolve, startPos); }
            catch (Exception e) { worldForCollectibleResolve?.Logger.Warning("[lostrelics] Ancient chest worldgen failed: {0}", e.Message); }
        }
    }
}
