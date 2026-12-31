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
using Vintagestory.Datastructures;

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
            Try("CollisionTester.ApplyTerrainCollision", () => h.Patch(AccessTools.Method(typeof(CollisionTester), nameof(CollisionTester.ApplyTerrainCollision), new[] { typeof(Entity), typeof(EntityPos), typeof(float), typeof(Vec3d).MakeByRefType(), typeof(float), typeof(float) }), postfix: M(nameof(TerrainCollisionPostfix))));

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
            // Second batch
            Try("EntityBehaviorBreathe.HasAir", () => h.Patch(AccessTools.PropertyGetter(typeof(EntityBehaviorBreathe), nameof(EntityBehaviorBreathe.HasAir)), postfix: M(nameof(HasAirPostfix))));
            Try("PModuleInLiquid.HandleSwimming", () => h.Patch(AccessTools.Method(typeof(PModuleInLiquid), nameof(PModuleInLiquid.HandleSwimming)), prefix: M(nameof(SwimPrefix))));
            Try("PModulePlayerInLiquid.HandleSwimming", () => h.Patch(AccessTools.Method(typeof(PModulePlayerInLiquid), nameof(PModulePlayerInLiquid.HandleSwimming)), prefix: M(nameof(SwimPrefix))));
            Try("AiTaskBellAlarm.ShouldExecute", () => h.Patch(AccessTools.Method(typeof(AiTaskBellAlarm), nameof(AiTaskBellAlarm.ShouldExecute)), postfix: M(nameof(BellAlarmPostfix))));
            Try("AiTaskBellAlarmR.ShouldExecute", () =>
            {
                var t = AccessTools.TypeByName("Vintagestory.GameContent.AiTaskBellAlarmR");
                var m = t == null ? null : AccessTools.Method(t, "ShouldExecute");
                if (m != null && m.DeclaringType == t) h.Patch(m, postfix: M(nameof(BellAlarmRPostfix)));
            });
            Try("CollectibleObject.GetMiningSpeed", () => h.Patch(AccessTools.Method(typeof(CollectibleObject), nameof(CollectibleObject.GetMiningSpeed)), postfix: M(nameof(MiningSpeedPostfix))));
            {
                Try("ClientMain.PlaySoundAt", () =>
                {
                    var cm = AccessTools.TypeByName("Vintagestory.Client.NoObf.ClientMain");
                    if (cm == null) return; // dedicated server
                    var m = AccessTools.Method(cm, "PlaySoundAt", new[] { typeof(AssetLocation), typeof(double), typeof(double), typeof(double), typeof(IPlayer), typeof(EnumSoundType), typeof(float), typeof(float), typeof(float) });
                    h.Patch(m, prefix: M(nameof(ServerSoundPrefix)));
                });
            }

            Try("BlockEntityAnvil.OnUseOver", () => h.Patch(AccessTools.Method(typeof(BlockEntityAnvil), "OnUseOver", new[] { typeof(IPlayer), typeof(Vec3i), typeof(BlockSelection) }), prefix: M(nameof(AnvilUsePrefix))));

            Try("Entity.ReceiveDamage", () => h.Patch(AccessTools.Method(typeof(Entity), nameof(Entity.ReceiveDamage)), prefix: M(nameof(ReceiveDamagePrefix))));

            // Client GUI only, but patched on both sides: Apply runs once per process and the server may start first.
            Try("GuiComposerHelpers.AddItemSlotGrid", () => h.Patch(HotbarBagSlot.TargetMethod(), postfix: new HarmonyMethod(typeof(HotbarBagSlot), nameof(HotbarBagSlot.AfterAddSlotGrid))));

            Try("EntityAgent.GetWalkSpeedMultiplier", () => h.Patch(AccessTools.Method(typeof(EntityAgent), nameof(EntityAgent.GetWalkSpeedMultiplier)), postfix: M(nameof(WalkSpeedPostfix))));

            // Warped Bottle: food sharing an inventory with it rots at once.
            Try("InventoryBase.GetTransitionSpeedMul", () => h.Patch(AccessTools.Method(typeof(InventoryBase), nameof(InventoryBase.GetTransitionSpeedMul)), postfix: new HarmonyMethod(typeof(Nightmare), nameof(Nightmare.TransitionSpeedPostfix))));
            Try("InventoryGeneric.GetTransitionSpeedMul", () => h.Patch(AccessTools.Method(typeof(InventoryGeneric), nameof(InventoryGeneric.GetTransitionSpeedMul)), postfix: new HarmonyMethod(typeof(Nightmare), nameof(Nightmare.TransitionSpeedPostfix))));

            ResoluteCompat.ApplyPatches(h, log);
            Binding.ApplyPatches(h, log);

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
            if (jew == null || !jew.HasExtraBag) return;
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
            if (!(entity is EntityPlayer ep)) return;
            if (ep.Controls.IsFlying || ep.MountedOn != null) return;
            // Cape of Sailing: while sprinting, run 0.5 blocks above the water. Ring of Aqueri: walk on it unless sneaking.
            double h;
            if (LostRelicsMod.Worn(ep, "sailing") && ep.Controls.Sprint && ep.Controls.TriesToMove) h = 0.5;
            else if (LostRelicsMod.Worn(ep, "aqueri") && !ep.Controls.Sneak) h = 0;
            else return;
            if (newPosition.Y >= entityPos.Y + 0.0001) return; // only stop downward movement

            var ba = entity.World.BlockAccessor;
            int bx = (int)Math.Floor(newPosition.X), bz = (int)Math.Floor(newPosition.Z);
            int by = (int)Math.Floor(newPosition.Y - h - 0.001);
            var p = new BlockPos(bx, by, bz, entityPos.Dimension);
            var fluid = ba.GetBlock(p, BlockLayersAccess.Fluid);
            if (fluid == null || !fluid.IsLiquid() || fluid.LiquidCode != "water") return;
            p.Up();
            var above = ba.GetBlock(p, BlockLayersAccess.Fluid);
            if (above != null && above.IsLiquid()) return; // not the surface
            if (h > 0 && ba.GetBlock(p).CollisionBoxes?.Length > 0) return;
            double surface = by + 1 + h;
            // Only catch players coming from above (so swimmers aren't yanked up).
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
            Entity attacker = null;
            try
            {
                if (__instance is AiTaskBase) attacker = entityFieldA?.GetValue(__instance) as Entity;
                else if (__instance is AiTaskBaseR) attacker = entityFieldR?.GetValue(__instance) as Entity;
            }
            catch { }
            if (CalmingFigurines.AggressiveTask(__instance) && CalmingFigurines.Calms(attacker))
            {
                __result = false;
                return;
            }
            if (__args[0] is not EntityPlayer target) return;
            string path = attacker?.Code?.Path;
            if (path == null) return;
            if (Reclamation.IsHidden(target)) { __result = false; return; }
            if (ResoluteCompat.IsSummoned(attacker)) { __result = false; return; } // summoned Valkoyev never targets players
            if (path.StartsWith("bell") && LostRelicsMod.Worn(target, "bells")) { __result = false; return; }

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
        static readonly byte[] wardLight = { 36, 4, 14 }; // sky blue, like the Temporal Field idols

        static void LightHsvPostfix(EntityPlayer __instance, ref byte[] __result)
        {
            if (__instance?.WatchedAttributes == null) return;
            if (Warding.IsWarding(__instance)) { __result = wardLight; return; }
            if (!LostRelicsMod.Worn(__instance, "light")) return;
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

        static void SchematicPostfix(BlockSchematic __instance, SchematicPlacementData data)
        {
            try { AncientChestWorldgen.AfterSchematicPlaced(__instance, data.BlockAccessor, data.World, data.StartPos); }
            catch (Exception e) { data?.World?.Logger.Warning("[lostrelics] Ancient chest worldgen failed: {0}", e.Message); }
        }
    
        // ---------------------------------------------------------------- Necklace of Respiration

        static readonly FieldInfo behaviorEntity = AccessTools.Field(typeof(EntityBehavior), "entity");

        static void HasAirPostfix(EntityBehaviorBreathe __instance, ref bool __result)
        {
            if (__result) return;
            if (behaviorEntity?.GetValue(__instance) is EntityPlayer ep && LostRelicsMod.Worn(ep, "respiration")) __result = true;
        }

        // ---------------------------------------------------------------- Belt of Anchors

        static bool SwimPrefix(Entity entity, EntityPos pos, EntityControls controls, float dt)
        {
            if (!(entity is EntityPlayer ep) || !LostRelicsMod.Worn(ep, "anchors") || controls.IsFlying) return true;
            // Walk along the bottom: no swimming strokes, no buoyancy, steady sinking.
            double speed = 0.9;
            pos.Motion.Add(controls.WalkVector.X * speed, 0, controls.WalkVector.Z * speed);
            if (entity.OnGround || entity.CollidedVertically && pos.Motion.Y <= 0)
            {
                if (controls.Jump) pos.Motion.Y = 0.09;
            }
            else
            {
                pos.Motion.Y = System.Math.Max(-0.12, pos.Motion.Y - 0.012 * dt * 60);
            }
            return false;
        }

        // ---------------------------------------------------------------- Belt of Bells

        static readonly FieldInfo bellTarget = AccessTools.Field(typeof(AiTaskBellAlarm), "targetEntity");

        static void BellAlarmPostfix(AiTaskBellAlarm __instance, ref bool __result)
        {
            if (!__result) return;
            if (bellTarget?.GetValue(__instance) is EntityPlayer ep && (LostRelicsMod.Worn(ep, "bells") || Reclamation.IsHidden(ep)))
            {
                bellTarget.SetValue(__instance, null);
                __result = false;
            }
        }

        static void BellAlarmRPostfix(object __instance, ref bool __result)
        {
            if (!__result) return;
            var f = AccessTools.Field(__instance.GetType(), "targetEntity");
            var t = f?.GetValue(__instance) as EntityPlayer;
            if (t == null)
            {
                var p = AccessTools.Property(__instance.GetType(), "TargetEntity");
                t = p?.GetValue(__instance) as EntityPlayer;
            }
            if (t != null && (LostRelicsMod.Worn(t, "bells") || Reclamation.IsHidden(t))) __result = false;
        }

        // ---------------------------------------------------------------- Circlet of Minerology

        static void MiningSpeedPostfix(Block block, IPlayer forPlayer, ref float __result)
        {
            var e = forPlayer?.Entity;
            if (e == null || block == null) return;
            if (block.BlockMaterial != EnumBlockMaterial.Stone && block.BlockMaterial != EnumBlockMaterial.Ore) return;
            if (e.WatchedAttributes.GetBool("lostrelics:" + Minerology.ActiveFlag)) __result *= 2f;
        }

        // ---------------------------------------------------------------- Circlet of Enoch

        static void ServerSoundPrefix(AssetLocation location, ref float volume)
        {
            if (location?.Path == null || !location.Path.Contains("drifter")) return;
            var e = (LostRelicsMod.ClientInstance?.Api as ICoreClientAPI)?.World?.Player?.Entity;
            if (e != null && LostRelicsMod.Worn(e, "enoch")) volume *= 0.4f;
        }
    
        // ---------------------------------------------------------------- Hammer of Hephaestus Successor

        static readonly FieldInfo anvilWork = AccessTools.Field(typeof(BlockEntityAnvil), "workItemStack");

        static void AnvilUsePrefix(BlockEntityAnvil __instance, IPlayer byPlayer)
        {
            try { Hephaestus.BeforeAnvilUse(__instance, byPlayer, anvilWork?.GetValue(__instance) as ItemStack); } catch { }
        }
    
        // ---------------------------------------------------------------- Cape of Dashing

        static void ReceiveDamagePrefix(Entity __instance, DamageSource damageSource, ref float damage)
        {
            if (damageSource == null || damage <= 0) return;
            var by = damageSource.GetCauseEntity();
            if (by is EntityPlayer && by != __instance && Cloaks.Dashing(by)) damage *= 2;
        }
    
        // ---------------------------------------------------------------- Book of Rigidity

        static void WalkSpeedPostfix(EntityAgent __instance, ref double __result)
        {
            if (__instance is EntityPlayer) return;
            if (Rigidity.Frozen.Count > 0 && Rigidity.Frozen.Contains(__instance.EntityId)) __result = 0;
            else if (EntityThunderlordEcho.Kneeling.Count > 0 && EntityThunderlordEcho.Kneeling.Contains(__instance.EntityId)) __result = 0;
        }
    }
}
