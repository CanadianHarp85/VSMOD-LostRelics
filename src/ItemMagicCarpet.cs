using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

namespace LostRelics
{
    public class ItemMagicCarpet : ItemBoat
    {
        public override void OnHeldInteractStart(ItemSlot slot, EntityAgent agent, BlockSelection block,
            EntitySelection entity, bool firstEvent, ref EnumHandHandling handling)
        {
            if (block == null || !firstEvent || agent is not EntityPlayer ep) return;
            var world = agent.World;
            if (world.BlockAccessor.GetBlock(block.Position) is BlockGenieLamp { Lit: true } lamp)
            {
                lamp.OnBlockInteractStart(world, ep.Player, block);
                handling = EnumHandHandling.PreventDefault;
                return;
            }

            var at = block.DidOffset ? block.Position : block.Position.AddCopy(block.Face);
            if (!world.Claims.TryAccess(ep.Player, at, EnumBlockAccessFlags.BuildOrBreak)
                || world.BlockAccessor.GetBlock(at).CollisionBoxes?.Length > 0) return;
            handling = EnumHandHandling.PreventDefault;
            if (world.Side != EnumAppSide.Server || slot.Empty) return;
            var type = world.GetEntityType(Code);
            if (type == null || world.ClassRegistry.CreateEntity(type) is not EntityMagicCarpet carpet) return;
            carpet.Pos.SetPos(at.X + .5, at.Y, at.Z + .5);
            carpet.Pos.Dimension = at.dimension;
            carpet.Pos.Yaw = ep.Pos.Yaw;
            carpet.ServerPos.SetFrom(carpet.Pos);
            carpet.PositionBeforeFalling.Set(carpet.Pos.X, carpet.Pos.Y, carpet.Pos.Z);
            carpet.Attributes.SetString("origin", "playerplaced");
            world.SpawnEntity(carpet);
            if (ep.Player.WorldData.CurrentGameMode != EnumGameMode.Creative)
            {
                slot.TakeOut(1);
                slot.MarkDirty();
            }
        }
    }
}
