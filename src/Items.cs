using System;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace LostRelics
{
    /// <summary>Rings, necklaces, gauntlet and belts. Effects come from the jewelry tab.</summary>
    public class ItemJewelry : Item
    {
        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            string slot = Attributes?["jewelrySlot"].AsString();
            if (slot != null) dsc.AppendLine(Lang.Get("lostrelics:wear-in", Lang.Get("lostrelics:slot-" + slot)));
            dsc.AppendLine(Lang.Get("lostrelics:desc-" + Code.Path));
            if (Code.Path == "necklace-reclamation") dsc.AppendLine(Reclamation.ChargeText(inSlot.Itemstack));
        }
    }

    public class ItemRelicScroll : Item
    {
        const float UseTime = 1f;

        protected virtual string KindFor(ItemStack stack) => Variant["type"] ?? Code.Path.Replace("scroll-", "");
        protected virtual bool Reusable => false;
        protected virtual int CooldownMs => 0;
        const string LastCast = "lostrelics:spellbindingLastCast";
        bool Ready(EntityAgent player) => !Reusable || CooldownMs <= 0 ||
            player.World.ElapsedMilliseconds >= player.WatchedAttributes.GetLong(LastCast) + CooldownMs;
        static bool Castable(string kind) => kind != null && kind != "everform";

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            dsc.AppendLine(Lang.Get("lostrelics:desc-" + Code.Path));
        }

        public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
        {
            if (!Castable(KindFor(slot.Itemstack)) || !Ready(byEntity) || !firstEvent || !(byEntity is EntityPlayer))
            {
                base.OnHeldInteractStart(slot, byEntity, blockSel, entitySel, firstEvent, ref handling);
                return;
            }
            handling = EnumHandHandling.PreventDefault;
            if (api.Side == EnumAppSide.Client)
            {
                api.World.PlaySoundAt(new AssetLocation("game:sounds/effect/translocate-idle"), byEntity, null, true, 16, 0.4f);
            }
        }

        public override bool OnHeldInteractStep(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
        {
            string kind = KindFor(slot.Itemstack);
            if (!Castable(kind)) return false;
            if (api.Side == EnumAppSide.Client && api.World.Rand.NextDouble() < 0.5)
            {
                Fx.Sparkle(api.World, byEntity.Pos.XYZ.Add(0, 1, 0), ColorFor(kind), 3, 0.6f);
            }
            return secondsUsed < UseTime;
        }

        public override void OnHeldInteractStop(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
        {
            string kind = KindFor(slot.Itemstack);
            if (!Castable(kind) || !Ready(byEntity) || secondsUsed < UseTime - 0.05f) return;
            var eplr = byEntity as EntityPlayer;
            if (eplr == null) return;

            if (api.Side == EnumAppSide.Client)
            {
                if (kind == "ascendance") ClientEffects.Launch(25);
                return;
            }

            var splr = eplr.Player as IServerPlayer;
            if (splr == null || !Cast((ICoreServerAPI)api, eplr, splr, kind, Reusable)) return;
            if (Reusable && CooldownMs > 0) eplr.WatchedAttributes.SetLong(LastCast, api.World.ElapsedMilliseconds);
            if (!Reusable && splr.WorldData.CurrentGameMode != EnumGameMode.Creative)
            {
                slot.TakeOut(1);
                slot.MarkDirty();
            }
        }

        public static bool Cast(ICoreServerAPI api, EntityPlayer eplr, IServerPlayer splr, string kind, bool reusable)
        {
            switch (kind)
            {
                case "avaloy":
                    var spawn = splr?.GetSpawnPosition(false);
                    if (spawn == null) return false;
                    Fx.Burst(api.World, eplr.Pos.XYZ.Add(0, 1, 0), ColorFor(kind), 40);
                    api.World.PlaySoundAt(new AssetLocation("game:sounds/effect/translocate-breakdimension"), eplr, null, true, 24, 0.8f);
                    eplr.TeleportToDouble(spawn.X, spawn.Y, spawn.Z);
                    break;

                case "valkoyev":
                    // With Stand Resolute installed, the scroll calls a Valkoyev to fight beside you for 3 minutes.
                    if (ResoluteCompat.Enabled(api))
                    {
                        if (reusable && ResoluteCompat.HasBookSummon(eplr)) return false;
                        if (ResoluteCompat.Summon(eplr, reusable)) break;
                    }
                    int hits = 0;
                    var center = eplr.Pos.XYZ;
                    foreach (var e in api.World.GetEntitiesAround(center, 10, 10, IsRustCreature))
                    {
                        if (e.Pos.XYZ.DistanceTo(center) > 10) continue;
                        e.ReceiveDamage(new DamageSource
                        {
                            Source = EnumDamageSource.Player,
                            SourceEntity = eplr,
                            CauseEntity = eplr,
                            Type = EnumDamageType.Injury,
                            DamageTier = 3
                        }, 15f);
                        Fx.Burst(api.World, e.Pos.XYZ.Add(0, 1, 0), ColorFor(kind), 20);
                        hits++;
                    }
                    Fx.Ring(api.World, center.Add(0, 0.2, 0), 10, ColorFor(kind));
                    api.World.PlaySoundAt(new AssetLocation("game:sounds/effect/swoosh"), eplr, null, true, 32, 1f);
                    break;

                case "ascendance":
                    LostRelicsMod.ServerInstance.NoFallUntil[eplr.EntityId] = api.World.ElapsedMilliseconds + 20000;
                    Fx.Burst(api.World, eplr.Pos.XYZ, ColorFor(kind), 30);
                    api.World.PlaySoundAt(new AssetLocation("game:sounds/effect/swoosh"), eplr, null, true, 24, 1f);
                    break;

                case "reconstruction":
                    int repaired = Reconstruct(api.World, eplr.Pos.AsBlockPos, 10);
                    Fx.Ring(api.World, eplr.Pos.XYZ.Add(0, 0.2, 0), 10, ColorFor(kind));
                    splr?.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(splr.LanguageCode, "lostrelics:reconstruct-done", repaired), EnumChatType.Notification);
                    break;

                case "smiting": return Smiting.Cast(api, eplr, splr);
                default: return false;
            }
            return true;
        }

        public static bool IsRustCreature(Entity e)
        {
            if (e == null || !e.Alive || e is EntityPlayer) return false;
            string p = e.Code?.Path ?? "";
            return p.StartsWith("drifter") || p.StartsWith("bowtorn") || p.StartsWith("shiver");
        }

        static int Reconstruct(IWorldAccessor world, BlockPos center, int r)
        {
            int count = 0;
            var ba = world.BlockAccessor;
            var pos = new BlockPos(center.dimension);
            for (int dx = -r; dx <= r; dx++)
            for (int dy = -r; dy <= r; dy++)
            for (int dz = -r; dz <= r; dz++)
            {
                if (dx * dx + dy * dy + dz * dz > r * r) continue;
                pos.Set(center.X + dx, center.Y + dy, center.Z + dz);
                var be = ba.GetBlockEntity(pos);
                if (be == null) continue;
                var shape = be.GetBehavior<BEBehaviorShapeFromAttributes>();
                if (shape == null || shape.reparability <= 0 || shape.repairState >= 1f) continue;
                shape.repairState = 1f;
                be.MarkDirty(true);
                count++;
                Fx.Burst(world, pos.ToVec3d().Add(0.5, 0.5, 0.5), ColorFor("reconstruction"), 8);
            }
            return count;
        }

        public static int ColorFor(string kind)
        {
            switch (kind)
            {
                case "smiting": return ColorUtil.ToRgba(255, 165, 190, 255);
                case "avaloy": return ColorUtil.ToRgba(255, 120, 200, 255);
                case "valkoyev": return ColorUtil.ToRgba(255, 255, 70, 50);
                case "ascendance": return ColorUtil.ToRgba(255, 255, 240, 170);
                case "reconstruction": return ColorUtil.ToRgba(255, 120, 255, 140);
                default: return ColorUtil.ToRgba(255, 230, 220, 255);
            }
        }

        public override WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot)
        {
            if (!Castable(KindFor(inSlot.Itemstack))) return base.GetHeldInteractionHelp(inSlot);
            return new[] { new WorldInteraction { ActionLangCode = "lostrelics:heldhelp-readscroll", MouseButton = EnumMouseButton.Right } };
        }
    }

    // ---------------------------------------------------------------- glider frame

    public class ItemSlotGliderOnly : ItemSlot
    {
        public ItemSlotGliderOnly(InventoryBase inv) : base(inv) { }
        public override int MaxSlotStackSize => 1;
        public override bool CanHold(ItemSlot sourceSlot) => sourceSlot?.Itemstack?.Collectible is ItemGlider;
        public override bool CanTakeFrom(ItemSlot sourceSlot, EnumMergePriority priority = EnumMergePriority.AutoMerge)
            => CanHold(sourceSlot) && base.CanTakeFrom(sourceSlot, priority);
    }

    public class ItemGliderFrame : Item
    {
        public static ItemStack GetGlider(ItemStack frame, IWorldAccessor world)
        {
            var st = frame?.Attributes.GetItemstack("glider");
            if (st != null && !st.ResolveBlockOrItem(world)) return null;
            return st;
        }

        public static bool HasGlider(ItemStack frame) => frame?.Attributes.HasAttribute("glider") == true;

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            dsc.AppendLine(Lang.Get("lostrelics:desc-gliderframe"));
            var g = GetGlider(inSlot.Itemstack, world);
            dsc.AppendLine(g == null ? Lang.Get("lostrelics:gliderframe-empty") : Lang.Get("lostrelics:gliderframe-holds", g.GetName()));
        }

        public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
        {
            var eplr = byEntity as EntityPlayer;
            if (!firstEvent || eplr?.Player == null) return;

            if (byEntity.Controls.ShiftKey)
            {
                handling = EnumHandHandling.PreventDefault;
                OpenFrameInventory(slot, eplr.Player);
                return;
            }

            if (!HasGlider(slot.Itemstack)) return;
            handling = EnumHandHandling.PreventDefault;
            if (api.Side != EnumAppSide.Client) return;

            // Toggle gliding.
            var c = byEntity.Controls;
            if (c.Gliding)
            {
                c.Gliding = false;
                if (eplr.Player.WorldData.CurrentGameMode != EnumGameMode.Creative || !eplr.Player.WorldData.FreeMove) c.IsFlying = false;
                eplr.WalkPitch = 0;
            }
            else if (!byEntity.OnGround && !byEntity.Swimming)
            {
                c.Gliding = true;
                c.IsFlying = true;
            }
            byEntity.MarkShapeModified();
        }

        void OpenFrameInventory(ItemSlot frameSlot, IPlayer player)
        {
            var inv = new InventoryGeneric(1, "lostrelicsgliderframe", player.PlayerUID, api, (id, self) => new ItemSlotGliderOnly(self));
            inv[0].Itemstack = GetGlider(frameSlot.Itemstack, api.World);
            var frameStack = frameSlot.Itemstack;
            inv.SlotModified += id =>
            {
                if (frameSlot.Itemstack != frameStack) return; // frame was moved; don't write into something else
                var g = inv[0].Itemstack;
                if (g == null) frameStack.Attributes.RemoveAttribute("glider");
                else frameStack.Attributes.SetItemstack("glider", g.Clone());
                if (api.Side == EnumAppSide.Server) frameSlot.MarkDirty();
            };
            player.InventoryManager.OpenInventory(inv);

            if (api is ICoreClientAPI capi)
            {
                new GuiDialogGliderFrame(capi, inv).TryOpen();
            }
        }

        public override WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot)
        {
            return new[]
            {
                new WorldInteraction { ActionLangCode = "lostrelics:heldhelp-toggleglide", MouseButton = EnumMouseButton.Right },
                new WorldInteraction { ActionLangCode = "lostrelics:heldhelp-openframe", MouseButton = EnumMouseButton.Right, HotKeyCode = "shift" }
            };
        }
    }

    public class GuiDialogGliderFrame : GuiDialogGeneric
    {
        readonly InventoryGeneric inv;

        public GuiDialogGliderFrame(ICoreClientAPI capi, InventoryGeneric inv) : base(Lang.Get("lostrelics:gliderframe-title"), capi)
        {
            this.inv = inv;
            var bg = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
            bg.BothSizing = ElementSizing.FitToChildren;
            var slotBounds = ElementStdBounds.SlotGrid(EnumDialogArea.None, 0, 30, 1, 1);
            var textBounds = ElementBounds.Fixed(60, 40, 170, 40);
            bg.WithChildren(slotBounds, textBounds);
            var dlgBounds = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
            SingleComposer = capi.Gui.CreateCompo("lostrelics-gliderframe", dlgBounds)
                .AddShadedDialogBG(bg)
                .AddDialogTitleBar(DialogTitle, () => TryClose())
                .BeginChildElements(bg)
                    .AddItemSlotGrid(inv, p => capi.Network.SendPacketClient(p), 1, new[] { 0 }, slotBounds, "slot")
                    .AddStaticText(Lang.Get("lostrelics:gliderframe-hint"), CairoFont.WhiteDetailText(), textBounds)
                .EndChildElements()
                .Compose();
        }

        public override string ToggleKeyCombinationCode => null;

        public override void OnGuiClosed()
        {
            base.OnGuiClosed();
            SingleComposer.GetSlotGrid("slot")?.OnGuiClosed(capi);
            capi.World.Player.InventoryManager.CloseInventoryAndSync(inv);
        }
    }
}
