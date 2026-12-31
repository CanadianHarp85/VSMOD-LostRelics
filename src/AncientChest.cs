using System;
using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace LostRelics
{
    public class BlockEntityAncientChest : BlockEntityGenericTypedContainer
    {
        public const double BombChance = 0.15;

        /// <summary>Everything an Ancient Chest can hold (one of these, picked evenly).</summary>
        public static readonly string[] ResoluteOnlyPool = { "book-valois" };

        public static readonly string[] RelicPool =
        {
            "ring-aqueri", "ring-riftwalker", "ring-impact", "ring-owleyes",
            "necklace-fortuna", "necklace-animalism", "necklace-procurement", "necklace-skulls",
            "gauntlet-fire", "belt-lifting", "belt-light",
            "necklace-respiration", "necklace-reclamation", "belt-bells", "belt-anchors",
            "circlet-enoch", "circlet-awareness", "circlet-minerology", "hephaestushammer",
            "belt-manythings", "circlet-manythoughts", "cloak-valkoyev", "cloak-whimsy", "cloak-dashing", "cloak-carrying", "cloak-sailing", "book-bounding", "book-soaring", "book-rigidity", "book-warding",
            "gliderframe", "magiccarpet",
            "scroll-everform", "scroll-avaloy", "scroll-valkoyev", "scroll-ascendance", "scroll-reconstruction", "scroll-smiting", "book-spellbinding",
            "effigy-drifter", "effigy-valkoyev", "effigy-seraph", "figurine-bear", "figurine-wolf", "figurine-dragon", "ancienttablet",
            "game:gear-temporal"
        };

        bool rolled;
        bool bomb;
        bool fusing;

        /// <summary>One slot, holding exactly one item; players can take it but never put anything in.</summary>
        public override void InitInventory(Block block)
        {
            base.InitInventory(block);
            if (Inventory != null) Inventory.PutLocked = true;
        }

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api);
            if (api.Side == EnumAppSide.Server && !rolled)
            {
                rolled = true;
                bomb = api.World.Rand.NextDouble() < BombChance;
                if (!bomb) PutRelic();
                MarkDirty(false);
            }
        }

        void PutRelic()
        {
            // The Book of Valois only turns up when Stand Resolute is installed too.
            var pool = new System.Collections.Generic.List<string>(RelicPool);
            if (ResoluteCompat.Enabled(Api)) pool.AddRange(ResoluteOnlyPool);
            if (ThunderlordRitual.Available(Api) || Api.ModLoader.IsModEnabled("retrotale")) pool.Add("book-thunderlord");
            if (Api.ModLoader.IsModEnabled("retrotale")) pool.Add("tongsoflemnos");
            var code = pool[Api.World.Rand.Next(pool.Count)];
            var loc = code.Contains(":") ? new AssetLocation(code) : new AssetLocation(LostRelicsMod.Domain, code);
            ItemStack stack = null;
            var item = Api.World.GetItem(loc);
            if (item != null) stack = new ItemStack(item);
            else
            {
                // Blocks with variants: effigy-x and the tablet.
                var block = Api.World.GetBlock(loc);
                if (block != null) stack = new ItemStack(block);
            }
            if (stack == null) return;
            stack.StackSize = 1;
            var first = Inventory[0];
            first.Itemstack = stack;
            first.MarkDirty();
        }

        public override bool OnPlayerRightClick(IPlayer byPlayer, BlockSelection blockSel)
        {
            if (!bomb) return base.OnPlayerRightClick(byPlayer, blockSel);
            if (Api.Side == EnumAppSide.Server && !fusing) StartFuse(byPlayer);
            return true;
        }

        void StartFuse(IPlayer byPlayer)
        {
            fusing = true;
            var center = Pos.ToVec3d().Add(0.5, 0.5, 0.5);
            Api.World.PlaySoundAt(new AssetLocation("game:sounds/effect/fuse"), center.X, center.Y, center.Z, null, true, 24, 1f);
            (byPlayer as IServerPlayer)?.SendIngameError("lostrelics-bomb", Lang.GetL((byPlayer as IServerPlayer).LanguageCode, "lostrelics:bomb-hiss"));
            long id = RegisterGameTickListener(dt => Fx.Smoke(Api.World, Pos.ToVec3d().Add(0.5, 0.7, 0.5), 3), 200);
            Api.Event.RegisterCallback(dt =>
            {
                UnregisterGameTickListener(id);
                Explode();
            }, 3000);
        }

        void Explode()
        {
            var world = Api.World;
            if (world.BlockAccessor.GetBlockEntity(Pos) != this) return;
            var center = Pos.ToVec3d().Add(0.5, 0.5, 0.5);
            world.PlaySoundAt(new AssetLocation("game:sounds/effect/smallexplosion"), center.X, center.Y, center.Z, null, false, 32, 1f);
            Fx.Fire(world, center, 60);
            Fx.Smoke(world, center, 30);

            const double radius = 5;
            foreach (var e in world.GetEntitiesAround(center, (float)radius, (float)radius, e => e.Alive && e is EntityAgent))
            {
                double d = e.Pos.XYZ.Add(0, e.SelectionBox.Y2 / 2, 0).DistanceTo(center);
                if (d > radius) continue;
                float dmg = (float)Math.Max(1, 8 * (1 - d / radius));
                e.ReceiveDamage(new DamageSource
                {
                    Source = EnumDamageSource.Explosion,
                    Type = EnumDamageType.BluntAttack,
                    SourcePos = center,
                    DamageTier = 1
                }, dmg);
            }

            // The chest is destroyed (nothing drops); surrounding blocks are untouched.
            world.BlockAccessor.SetBlock(0, Pos);
        }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            base.ToTreeAttributes(tree);
            tree.SetBool("lrRolled", rolled);
            tree.SetBool("lrBomb", bomb);
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
        {
            base.FromTreeAttributes(tree, worldForResolving);
            rolled = tree.GetBool("lrRolled");
            bomb = tree.GetBool("lrBomb");
        }

        public override void GetBlockInfo(IPlayer forPlayer, StringBuilder dsc)
        {
            dsc.AppendLine(Lang.Get("lostrelics:ancientchest-info"));
        }
    }

    /// <summary>Swaps 4% of chests placed by worldgen structures (ruins etc.) for Ancient Chests.</summary>
    public static class AncientChestWorldgen
    {
        public const double ReplaceChance = 0.04;
        static Block[] ancientBySide;

        static Block Ancient(IWorldAccessor world, string side)
        {
            if (ancientBySide == null)
            {
                ancientBySide = new Block[4];
                string[] sides = { "north", "east", "south", "west" };
                for (int i = 0; i < 4; i++) ancientBySide[i] = world.GetBlock(new AssetLocation(LostRelicsMod.Domain, "ancientchest-" + sides[i]));
            }
            switch (side)
            {
                case "north": return ancientBySide[0];
                case "east": return ancientBySide[1];
                case "south": return ancientBySide[2];
                default: return ancientBySide[3];
            }
        }

        static bool IsPlainChest(Block block)
        {
            var c = block?.Code;
            if (c == null || c.Domain != "game" || !c.Path.StartsWith("chest-")) return false;
            // chest-north/east/south/west only: skips trunks and labeled chests.
            string rest = c.Path.Substring(6);
            return rest == "north" || rest == "east" || rest == "south" || rest == "west";
        }

        public static void AfterSchematicPlaced(BlockSchematic schematic, IBlockAccessor ba, IWorldAccessor world, BlockPos startPos)
        {
            if (!(ba is IWorldGenBlockAccessor) || schematic?.BlockEntities == null || schematic.BlockEntities.Count == 0) return;
            var pos = new BlockPos(startPos.dimension);
            foreach (var key in schematic.BlockEntities.Keys)
            {
                pos.Set((int)(key & 0x3FF) + startPos.X, (int)((key >> 20) & 0x3FF) + startPos.Y, (int)((key >> 10) & 0x3FF) + startPos.Z);
                if (!ba.IsValidPos(pos)) continue;
                var block = ba.GetBlock(pos, BlockLayersAccess.Solid);
                if (!IsPlainChest(block)) continue;
                if (world.Rand.NextDouble() >= ReplaceChance) continue;
                var ancient = Ancient(world, block.Variant["side"]);
                if (ancient == null) return;

                float angle = (ba.GetBlockEntity(pos) as BlockEntityGenericTypedContainer)?.MeshAngle ?? 0;
                var chunk = ba.GetChunkAtBlockPos(pos);
                chunk?.BlockEntities?.Remove(pos.ToIndex3d());
                ba.SetBlock(ancient.BlockId, pos);
                if (ba.GetBlockEntity(pos) == null) ba.SpawnBlockEntity(ancient.EntityClass, pos);
                if (ba.GetBlockEntity(pos) is BlockEntityAncientChest be) be.MeshAngle = angle;
            }
        }
    }
}
