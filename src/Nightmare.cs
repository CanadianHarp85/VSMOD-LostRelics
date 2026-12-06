using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Config;

namespace LostRelics
{
    /// <summary>
    /// Nightmare Shivers drop Demented Glass (a block that darkens the area around it).
    /// Demented Glass crafts into a Warped Bottle: food sharing an inventory with it rots at once.
    /// </summary>
    public static class Nightmare
    {
        public static readonly AssetLocation GlassCode = new AssetLocation(LostRelicsMod.Domain, "dementedglass");
        public static readonly AssetLocation BottleCode = new AssetLocation(LostRelicsMod.Domain, "warpedbottle");
        const int DarkRadius = 8;
        const float RotMul = 100000f;

        static ICoreServerAPI sapi;
        static ICoreClientAPI capi;
        static AmbientModifier dark;
        static float curWeight;
        static float targetWeight;
        static int glassId = -1;

        public static void StartServer(ICoreServerAPI api)
        {
            sapi = api;
            api.Event.OnEntityDeath += OnEntityDeath;
        }

        static void OnEntityDeath(Entity entity, DamageSource src)
        {
            var code = entity?.Code;
            if (code == null || code.Domain != "game" || code.Path != "shiver-nightmare") return;
            if (src?.Source == EnumDamageSource.Void) return;
            var item = sapi.World.GetBlock(GlassCode);
            if (item == null) return;
            int count = 1 + (sapi.World.Rand.NextDouble() < 0.3 ? 1 : 0);
            sapi.World.SpawnItemEntity(new ItemStack(item, count), entity.ServerPos.XYZ.Add(0, 0.5, 0));
        }

        // ---------- client: darken near Demented Glass ----------
        public static void StartClient(ICoreClientAPI api)
        {
            capi = api;
            dark = new AmbientModifier().EnsurePopulated();
            dark.SceneBrightness = WeightedFloat.New(0.35f, 0f);
            dark.FogBrightness = WeightedFloat.New(0.3f, 0f);
            dark.AmbientColor = WeightedFloatArray.New(new float[] { 0.45f, 0.4f, 0.55f }, 0f);
            api.Ambient.CurrentModifiers["lostrelics-demented"] = dark;
            api.Event.RegisterGameTickListener(ScanTick, 1000);
            api.Event.RegisterGameTickListener(LerpTick, 50);
        }

        static void ScanTick(float dt)
        {
            var plr = capi?.World?.Player?.Entity;
            if (plr == null) return;
            if (glassId < 0)
            {
                var b = capi.World.GetBlock(GlassCode);
                if (b == null) return;
                glassId = b.BlockId;
            }
            var center = plr.Pos.AsBlockPos;
            var ba = capi.World.BlockAccessor;
            double best = double.MaxValue;
            var tmp = new BlockPos(center.dimension);
            for (int dx = -DarkRadius; dx <= DarkRadius; dx++)
                for (int dy = -DarkRadius; dy <= DarkRadius; dy++)
                    for (int dz = -DarkRadius; dz <= DarkRadius; dz++)
                    {
                        tmp.Set(center.X + dx, center.Y + dy, center.Z + dz);
                        if (ba.GetBlockId(tmp) != glassId) continue;
                        double d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                        if (d < best) best = d;
                    }
            // full darkness within 3 blocks, fading out at the edge of the radius
            targetWeight = best > DarkRadius ? 0f : (float)GameMath.Clamp(1 - (best - 3) / (DarkRadius - 3), 0, 1);
        }

        static void LerpTick(float dt)
        {
            if (dark == null) return;
            curWeight += GameMath.Clamp(targetWeight - curWeight, -dt, dt);
            dark.SceneBrightness.Weight = curWeight;
            dark.FogBrightness.Weight = curWeight;
            dark.AmbientColor.Weight = curWeight * 0.8f;
        }

        // ---------- Warped Bottle ----------
        public static void TransitionSpeedPostfix(InventoryBase __instance, EnumTransitionType transType, ItemStack stack, ref float __result)
        {
            if (transType != EnumTransitionType.Perish || stack == null) return;
            if (stack.Collectible?.Code != null && stack.Collectible.Code.Equals(BottleCode)) return;
            if (HasBottle(__instance)) { __result *= RotMul; return; }
            // A player's hotbar and backpack count as one inventory.
            if (__instance is InventoryBasePlayer pinv && pinv.Player?.InventoryManager != null)
            {
                var im = pinv.Player.InventoryManager;
                if (HasBottle(im.GetOwnInventory(GlobalConstants.hotBarInvClassName) as InventoryBase)
                    || HasBottle(im.GetOwnInventory(GlobalConstants.backpackInvClassName) as InventoryBase))
                    __result *= RotMul;
            }
        }

        static bool HasBottle(InventoryBase inv)
        {
            if (inv == null) return false;
            int n = inv.Count;
            for (int i = 0; i < n; i++)
            {
                var st = inv[i]?.Itemstack;
                if (st?.Collectible?.Code != null && st.Collectible.Code.Path == "warpedbottle" && st.Collectible.Code.Domain == LostRelicsMod.Domain) return true;
            }
            return false;
        }
    }
}
