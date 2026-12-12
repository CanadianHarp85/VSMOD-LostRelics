using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace LostRelics
{
    public class BlockGenieLamp : Block, IIgnitable
    {
        public bool Lit => Code.Path == "genielamp-lit";
        const float IgniteSeconds = 1;
        public override bool DisplacesLiquids(IBlockAccessor accessor, BlockPos pos) => false;

        internal static bool CanUse(IPlayer player, BlockPos pos)
            => player != null && player.Entity.World.Claims.TryAccess(player, pos, EnumBlockAccessFlags.Use);

        public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer player, BlockSelection sel)
        {
            var pos = sel.Position;
            var lamp = world.BlockAccessor.GetBlockEntity(pos) as BEGenieLamp;
            var slot = player.InventoryManager.ActiveHotbarSlot;
            var code = slot?.Itemstack?.Collectible?.Code;
            bool flower = code?.Domain == "game" && code.Path.StartsWith("flower-", StringComparison.Ordinal);
            bool carpet = code?.Domain == "lostrelics" && code.Path == "magiccarpet";
            bool sneakEmpty = code == null && player.Entity.Controls.Sneak;
            if (lamp == null || !(flower || (Lit && carpet) || sneakEmpty)) return base.OnBlockInteractStart(world, player, sel);
            if (world.Side != EnumAppSide.Server || !CanUse(player, pos)) return true;

            if (sneakEmpty)
            {
                if (Lit) lamp.SetLit(false);
                else lamp.ReturnFlowers(player);
            }
            else if (flower && !Lit && lamp.Count < 2) lamp.Add(slot);
            else if (Lit && carpet) lamp.TryLaunch(player as IServerPlayer, slot);
            return true;
        }

        public EnumIgniteState OnTryIgniteBlock(EntityAgent byEntity, BlockPos pos, float secondsIgniting)
        {
            if (Lit || byEntity.World.BlockAccessor.GetBlockEntity(pos) is not BEGenieLamp lamp || lamp.Count != 2)
                return EnumIgniteState.NotIgnitablePreventDefault;
            return secondsIgniting >= IgniteSeconds ? EnumIgniteState.IgniteNow : EnumIgniteState.Ignitable;
        }

        public void OnTryIgniteBlockOver(EntityAgent agent, BlockPos pos, float seconds, ref EnumHandling handling)
        {
            handling = EnumHandling.PreventDefault;
            if (seconds < IgniteSeconds || Lit || agent.World.Side != EnumAppSide.Server
                || agent is not EntityPlayer ep || !CanUse(ep.Player, pos)) return;
            if (agent.World.BlockAccessor.GetBlockEntity(pos) is BEGenieLamp lamp && lamp.Count == 2
                && !lamp.SetLit(true)) LampRegistry.Notice(ep.Player as IServerPlayer, "lamp-third");
        }

        public EnumIgniteState OnTryIgniteStack(EntityAgent byEntity, BlockPos pos, ItemSlot slot, float secondsIgniting)
            => EnumIgniteState.NotIgnitablePreventDefault;

        public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer player, float quantityMultiplier = 1)
        {
            var unlit = world.GetBlock(new AssetLocation("lostrelics", "genielamp"));
            var result = new List<ItemStack> { new ItemStack(unlit) };
            if (world.BlockAccessor.GetBlockEntity(pos) is BEGenieLamp lamp) result.AddRange(lamp.CopyFlowers());
            return result.ToArray();
        }
    }

    public class BEGenieLamp : BlockEntity
    {
        readonly ItemStack[] flowers = new ItemStack[2];
        internal int Count => flowers.Count(f => f != null);
        internal string Channel => Count == 2
            ? string.Join("|", flowers.Select(f => f.Collectible.Code.ToString()).OrderBy(x => x, StringComparer.Ordinal))
            : null;
        internal bool Lit => Block is BlockGenieLamp lamp && lamp.Lit;

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api);
            if (api.Side == EnumAppSide.Server && Lit)
                RegisterGameTickListener(_ =>
                {
                    if (Lit && (Channel == null || !LampRegistry.TryAdd(Channel, Pos))) SetLit(false);
                }, 1000);
        }

        internal void Add(ItemSlot source)
        {
            if (Lit || Count >= 2 || source.Empty) return;
            flowers[Array.FindIndex(flowers, stack => stack == null)] = source.TakeOut(1);
            source.MarkDirty();
            MarkDirty(true);
        }

        internal void ReturnFlowers(IPlayer player)
        {
            if (Lit) return;
            for (int i = 0; i < flowers.Length; i++)
            {
                var stack = flowers[i];
                flowers[i] = null;
                if (stack != null && !player.InventoryManager.TryGiveItemstack(stack))
                    Api.World.SpawnItemEntity(stack, Pos.ToVec3d().Add(0.5, 0.25, 0.5));
            }
            LampRegistry.Remove(Pos);
            MarkDirty(true);
        }

        internal IEnumerable<ItemStack> CopyFlowers() => flowers.Where(s => s != null).Select(s => s.Clone());

        internal bool SetLit(bool lit)
        {
            if (Block is not BlockGenieLamp lamp) return false;
            var next = Api.World.GetBlock(new AssetLocation("lostrelics", lit ? "genielamp-lit" : "genielamp"));
            if (next == null || (lit && (Channel == null || !LampRegistry.TryAdd(Channel, Pos)))) return false;
            if (!lit) LampRegistry.Remove(Pos);
            Api.World.BlockAccessor.ExchangeBlock(next.Id, Pos);
            MarkDirty(true);
            return true;
        }

        internal void TryLaunch(IServerPlayer player, ItemSlot slot)
        {
            if (player == null || slot.Empty) return;
            var peer = LampRegistry.Pair(Channel, Pos);
            if (peer == null || peer.dimension != Pos.dimension)
            {
                LampRegistry.Notice(player, "lamp-no-pair");
                return;
            }
            var type = Api.World.GetEntityType(new AssetLocation("lostrelics", "magiccarpet"));
            if (type == null || Api.World.ClassRegistry.CreateEntity(type) is not EntityMagicCarpet carpet) return;
            var above = Pos.UpCopy();
            if (!BlockGenieLamp.CanUse(player, above)
                || !EntityMagicCarpet.HasLandingClearance(Api.World.BlockAccessor, Pos)
                || Api.World.GetEntitiesAround(new Vec3d(Pos.X + .5, Pos.InternalY + .7, Pos.Z + .5), 1.2f, 1.1f,
                        e => e.Alive && e is EntityMagicCarpet && e.Pos.Dimension == Pos.dimension).Length != 0) return;
            carpet.Pos.SetPos(Pos.X + .5, Pos.Y + .75, Pos.Z + .5);
            carpet.Pos.Dimension = Pos.dimension;
            carpet.Pos.Yaw = player.Entity.Pos.Yaw;
            carpet.ServerPos.SetFrom(carpet.Pos);
            Api.World.SpawnEntity(carpet);
            carpet.SetAutopilot(peer, Channel);
            if (player.WorldData.CurrentGameMode != EnumGameMode.Creative)
            {
                slot.TakeOut(1);
                slot.MarkDirty();
            }
        }

        public override void OnBlockRemoved()
        {
            if (Api.Side == EnumAppSide.Server) LampRegistry.Remove(Pos);
            base.OnBlockRemoved();
        }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            base.ToTreeAttributes(tree);
            for (int i = 0; i < flowers.Length; i++)
                if (flowers[i] != null) tree.SetItemstack("flower" + i, flowers[i]);
                else tree.RemoveAttribute("flower" + i);
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor world)
        {
            base.FromTreeAttributes(tree, world);
            for (int i = 0; i < flowers.Length; i++)
            {
                flowers[i] = tree.GetItemstack("flower" + i);
                if (flowers[i] != null && !flowers[i].ResolveBlockOrItem(world)) flowers[i] = null;
            }
        }

        public override void GetBlockInfo(IPlayer player, System.Text.StringBuilder sb)
        {
            sb.AppendLine(Lang.Get("lostrelics:lamp-fuel", Count));
            foreach (var flower in flowers) if (flower != null) sb.AppendLine(flower.GetName());
        }
    }

    public sealed class LampRegistry : ModSystem
    {
        const int MaxActivePerChannel = 2;
        const string SaveKey = "lostrelics:genieLampsV2";
        static LampRegistry active;
        ICoreServerAPI api;
        bool loaded;
        List<Entry> entries = new();

        public class Entry
        {
            public string Channel { get; set; }
            public int X { get; set; }
            public int Y { get; set; }
            public int Z { get; set; }
            public int Dimension { get; set; }
            internal BlockPos Position => new BlockPos(X, Y, Z, Dimension);
        }

        public override void StartServerSide(ICoreServerAPI sapi)
        {
            active = this;
            api = sapi;
            sapi.Event.SaveGameLoaded += Load;
            sapi.Event.GameWorldSave += Save;
        }

        void Load()
        {
            entries = new();
            // Plain binary, no protobuf.
            try
            {
                var data = api.WorldManager.SaveGame.GetData(SaveKey);
                if (data != null)
                {
                    using var r = new System.IO.BinaryReader(new System.IO.MemoryStream(data));
                    int n = r.ReadInt32();
                    for (int i = 0; i < n; i++)
                        entries.Add(new Entry { Channel = r.ReadString(), X = r.ReadInt32(), Y = r.ReadInt32(), Z = r.ReadInt32(), Dimension = r.ReadInt32() });
                }
            }
            catch (Exception e) { api.Logger.Warning("[lostrelics] Could not read Genie's Lamp list, starting empty: {0}", e.Message); entries = new(); }
            entries = entries.Where(e => !string.IsNullOrEmpty(e.Channel))
                .DistinctBy(e => (e.X, e.Y, e.Z, e.Dimension)).GroupBy(e => (e.Channel, e.Dimension))
                .SelectMany(g => g.Take(MaxActivePerChannel)).ToList();
            loaded = true;
        }

        void Save()
        {
            if (!loaded) return;
            var ms = new System.IO.MemoryStream();
            using (var w = new System.IO.BinaryWriter(ms))
            {
                w.Write(entries.Count);
                foreach (var e in entries) { w.Write(e.Channel ?? ""); w.Write(e.X); w.Write(e.Y); w.Write(e.Z); w.Write(e.Dimension); }
            }
            api.WorldManager.SaveGame.StoreData(SaveKey, ms.ToArray());
        }

        bool IsValid(Entry e)
        {
            var pos = e.Position;
            var ba = api.World.BlockAccessor;
            // A chunk that is not loaded is not evidence the lamp was removed.
            if (ba.GetChunkAtBlockPos(pos) == null) return true;
            return ba.GetBlock(pos) is BlockGenieLamp b && b.Lit &&
                ba.GetBlockEntity(pos) is BEGenieLamp be && be.Channel == e.Channel;
        }

        internal static bool TryAdd(string channel, BlockPos pos)
        {
            if (active == null || !active.loaded) return false;
            var all = active.entries;
            all.RemoveAll(e => e.Channel == channel && !e.Position.Equals(pos) && !active.IsValid(e));
            if (all.Any(e => e.Channel == channel && e.Position.Equals(pos))) return true;
            if (all.Count(e => e.Channel == channel && e.Dimension == pos.dimension) >= MaxActivePerChannel) return false;
            Remove(pos);
            all.Add(new Entry { Channel = channel, X = pos.X, Y = pos.Y, Z = pos.Z, Dimension = pos.dimension });
            return true;
        }

        internal static void Remove(BlockPos pos) => active?.entries.RemoveAll(e => e.Position.Equals(pos));

        internal static BlockPos Pair(string channel, BlockPos pos) => active?.entries
            .FirstOrDefault(e => e.Channel == channel && e.Dimension == pos.dimension && !e.Position.Equals(pos) && active.IsValid(e))?.Position;

        internal static bool DestinationActive(BlockPos pos, string channel) => active?.entries
            .Any(e => e.Channel == channel && e.Position.Equals(pos) && active.IsValid(e)) == true;

        internal static void Notice(IServerPlayer p, string key)
        {
            if (p != null) p.SendMessage(GlobalConstants.GeneralChatGroup,
                Lang.GetL(p.LanguageCode, "lostrelics:" + key), EnumChatType.Notification);
        }

        public override void Dispose() { if (active == this) active = null; }
    }
}
