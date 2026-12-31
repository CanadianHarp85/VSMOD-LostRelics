using System;
using System.Collections.Generic;
using HarmonyLib;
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
    public class LostRelicsMod : ModSystem
    {
        public const string Domain = "lostrelics";
        public const string JewelryAttr = "lostrelicsJewelry";
        public const string HarmonyId = "lostrelics.patches";

        /// <summary>Item path -> flag name written to the wearer's WatchedAttributes.</summary>
        public static readonly Dictionary<string, string> RelicFlags = new Dictionary<string, string>
        {
            { "ring-aqueri", "aqueri" },
            { "ring-riftwalker", "riftwalker" },
            { "ring-impact", "impact" },
            { "ring-owleyes", "owleyes" },
            { "necklace-fortuna", "fortuna" },
            { "necklace-animalism", "animalism" },
            { "necklace-procurement", "procurement" },
            { "necklace-skulls", "skulls" },
            { "gauntlet-fire", "fire" },
            { "belt-lifting", "lifting" },
            { "belt-light", "light" },
            { "necklace-respiration", "respiration" },
            { "necklace-reclamation", "reclamation" },
            { "belt-bells", "bells" },
            { "belt-anchors", "anchors" },
            { "circlet-enoch", "enoch" },
            { "circlet-awareness", "awareness" },
            { "circlet-minerology", "minerology" },
            { "belt-manythings", "manythings" },
            { "circlet-manythoughts", "manythoughts" },
            { "cloak-valkoyev", "valkoyevcloak" },
            { "cloak-whimsy", "whimsy" },
            { "cloak-dashing", "dashing" },
            { "cloak-carrying", "carrying" },
            { "cloak-sailing", "sailing" },
        };

        static readonly string[] FortunaStats = { "animalLootDropRate", "forageDropRate", "oreDropRate", "wildCropDropRate", "vesselContentsDropRate" };

        public static LostRelicsMod ServerInstance;
        public static LostRelicsMod ClientInstance;

        public ICoreAPI Api;
        ICoreServerAPI sapi;
        ICoreClientAPI capi;
        Harmony harmony;

        // Server: one jewelry inventory per online player.
        readonly Dictionary<string, InventoryJewelry> serverInvs = new Dictionary<string, InventoryJewelry>();
        // Server: entity id -> ElapsedMilliseconds until which fall damage is ignored (Scroll of Ascendance).
        public readonly Dictionary<long, long> NoFallUntil = new Dictionary<long, long>();

        // Client: own jewelry inventory.
        public InventoryJewelry ClientInv;
        string clientLiftSignature = "";

        public static bool Worn(Entity e, string flag)
        {
            return e is EntityPlayer && e.WatchedAttributes.GetBool("lostrelics:" + flag);
        }

        public override void Start(ICoreAPI api)
        {
            Api = api;
            Factions.Reset(api.Side);
            api.RegisterItemClass("LostRelicsJewelry", typeof(ItemJewelry));
            api.RegisterItemClass("LostRelicsCarpetItem", typeof(ItemMagicCarpet));
            api.RegisterItemClass("LostRelicsScroll", typeof(ItemRelicScroll));
            api.RegisterItemClass("LostRelicsSpellbinding", typeof(ItemSpellbinding));
            api.RegisterBlockClass("LostRelicsGenieLamp", typeof(BlockGenieLamp));
            api.RegisterBlockEntityClass("LostRelicsGenieLamp", typeof(BEGenieLamp));
            api.RegisterItemClass("LostRelicsGliderFrame", typeof(ItemGliderFrame));
            api.RegisterItemClass("LostRelicsTempPick", typeof(ItemTempPickaxe));
            api.RegisterItemClass("LostRelicsHephaestusHammer", typeof(ItemHephaestusHammer));
            api.RegisterItemClass("LostRelicsTongs", typeof(ItemLemnosTongs));
            api.RegisterItemClass("LostRelicsBook", typeof(ItemRelicBook));
            api.RegisterBlockEntityClass("LostRelicsAncientChest", typeof(BlockEntityAncientChest));
            api.RegisterBlockEntityClass("LostRelicsEffigy", typeof(BlockEntityEffigy));
            api.RegisterBlockClass("LostRelicsFigurine", typeof(BlockCalmingFigurine));
            api.RegisterBlockEntityClass("LostRelicsFigurine", typeof(BlockEntityCalmingFigurine));
            api.RegisterBlockEntityClass("LostRelicsTablet", typeof(BlockEntityAncientTablet));
            api.RegisterEntity("LostRelicsMagicCarpet", typeof(EntityMagicCarpet));
            api.RegisterEntity("LostRelicsThunderlordEcho", typeof(EntityThunderlordEcho));

            if (!Harmony.HasAnyPatches(HarmonyId))
            {
                harmony = new Harmony(HarmonyId);
                Patches.Apply(harmony, api);
            }
        }

        public override void Dispose()
        {
            harmony?.UnpatchAll(HarmonyId);
            harmony = null;
            if (ServerInstance == this) ServerInstance = null;
            if (ClientInstance == this) ClientInstance = null;
        }

        // ------------------------------------------------------------------ server

        public override void StartServerSide(ICoreServerAPI api)
        {
            Smiting.StartServer(api);
            sapi = api;
            ServerInstance = this;
            api.Event.PlayerJoin += OnPlayerJoin;
            api.Event.PlayerDisconnect += OnPlayerLeave;
            api.Event.RegisterGameTickListener(OnServerTick1s, 1000);
            Effigies.StartServer(api);
            CalmingFigurines.Start(api);
            Animalism.StartServer(api);
            Reclamation.StartServer(api);
            Minerology.StartServer(api);
            Warding.StartServer(api);
            Cloaks.StartServer(api);
            Rigidity.StartServer(api);
            Binding.StartServer(api);
            ResoluteCompat.StartServer(api);
            ThunderlordRitual.StartServer(api);
            Nightmare.StartServer(api);
        }

        public override void AssetsFinalize(ICoreAPI api)
        {
            if (api.Side == EnumAppSide.Server) Everform.RegisterRecipes((ICoreServerAPI)api);
        }

        void OnPlayerJoin(IServerPlayer player)
        {
            var inv = new InventoryJewelry(player.PlayerUID, sapi);
            inv.FromTreeAttributes(player.Entity.WatchedAttributes.GetTreeAttribute(JewelryAttr));
            inv.SlotModified += slotId => OnServerJewelryChanged(player);
            serverInvs[player.PlayerUID] = inv;
            player.InventoryManager.OpenInventory(inv);
            UpdateFlags(player, inv);
            // No player-data broadcast here: the client isn't spawned yet, and an inventory-less
            // player data packet makes it build its HUD with no mouse inventory (crash on join).
            // Vanilla sends the full player data packet (with inventories) right after this event.
            ReloadBackpack(player, broadcast: false);

            var health = player.Entity.GetBehavior<EntityBehaviorHealth>();
            if (health != null)
            {
                var ent = player.Entity;
                health.onDamaged += (dmg, src) => OnPlayerDamaged(ent, dmg, src);
            }
        }

        void OnPlayerLeave(IServerPlayer player)
        {
            if (serverInvs.TryGetValue(player.PlayerUID, out var inv))
            {
                SaveJewelry(player, inv);
                serverInvs.Remove(player.PlayerUID);
            }
            if (player.Entity != null) NoFallUntil.Remove(player.Entity.EntityId);
        }

        public InventoryJewelry GetServerInv(string uid)
        {
            return uid != null && serverInvs.TryGetValue(uid, out var inv) ? inv : null;
        }

        void OnServerJewelryChanged(IServerPlayer player)
        {
            if (!serverInvs.TryGetValue(player.PlayerUID, out var inv)) return;
            SaveJewelry(player, inv);
            UpdateFlags(player, inv);
            ReloadBackpack(player);
        }

        public void DropJewelryOnDeath(IPlayer player)
        {
            Reclamation.TryTrigger(player);
            if (!serverInvs.TryGetValue(player.PlayerUID, out var inv) || inv.Empty) return;
            // Vanilla drops backpacks whole with their contents; the extra bag does the same here,
            // so nothing is duplicated.
            var pos = player.Entity.Pos.XYZ;
            foreach (var slot in inv)
            {
                if (slot.Itemstack == null) continue;
                // The Necklace of Reclamation stays on you (user's decision).
                if (slot.Itemstack.Collectible.Code.Domain == Domain && slot.Itemstack.Collectible.Code.Path == "necklace-reclamation") continue;
                sapi.World.SpawnItemEntity(slot.Itemstack, pos);
                slot.Itemstack = null;
            }
            if (player is IServerPlayer sp) OnServerJewelryChanged(sp);
        }

        public void SaveJewelry(IPlayer player)
        {
            if (player != null && serverInvs.TryGetValue(player.PlayerUID, out var inv)) SaveJewelry(player, inv);
        }

        void SaveJewelry(IPlayer player, InventoryJewelry inv)
        {
            if (player?.Entity == null) return;
            var tree = new TreeAttribute();
            inv.ToTreeAttributes(tree);
            player.Entity.WatchedAttributes[JewelryAttr] = tree;
            player.Entity.WatchedAttributes.MarkPathDirty(JewelryAttr);
        }

        void UpdateFlags(IPlayer player, InventoryJewelry inv)
        {
            var e = player.Entity;
            if (e == null) return;
            foreach (var kv in RelicFlags)
            {
                bool on = inv.Wears(kv.Key);
                if (e.WatchedAttributes.GetBool("lostrelics:" + kv.Value) != on)
                {
                    e.WatchedAttributes.SetBool("lostrelics:" + kv.Value, on);
                }
            }

            bool fortuna = inv.Wears("necklace-fortuna");
            foreach (var stat in FortunaStats)
            {
                if (fortuna) e.Stats.Set(stat, "lostrelics-fortuna", 0.2f, false);
                else e.Stats.Remove(stat, "lostrelics-fortuna");
            }
            if (inv.Wears("ring-impact")) e.Stats.Set("fallDamageFactor", "lostrelics-impact", -0.6f, false);
            else e.Stats.Remove("fallDamageFactor", "lostrelics-impact");
        }

        static void ReloadBackpack(IPlayer player, bool broadcast = true)
        {
            var bp = player.InventoryManager.GetOwnInventory(GlobalConstants.backpackInvClassName) as InventoryBase;
            if (bp == null || bp.Count == 0) return;
            bp.AfterBlocksLoaded(player.Entity.World);
            if (broadcast && player is IServerPlayer sp && sp.ConnectionState == EnumClientState.Playing) sp.BroadcastPlayerData(true);
        }

        float OnPlayerDamaged(EntityPlayer ent, float dmg, DamageSource src)
        {
            if (src == null) return dmg;
            if (src.Source == EnumDamageSource.Fall && NoFallUntil.TryGetValue(ent.EntityId, out long until))
            {
                if (sapi.World.ElapsedMilliseconds < until) return 0;
                NoFallUntil.Remove(ent.EntityId);
            }
            if (src.Source == EnumDamageSource.Fall && Worn(ent, "whimsy")) return 0;
            if (src.Source == EnumDamageSource.Fall && Worn(ent, "anchors") && (ent.FeetInLiquid || ent.Swimming || ent.Swimming)) return 0;
            if (src.Type is EnumDamageType.Fire or EnumDamageType.Lava && Worn(ent, "fire")) dmg *= 0.9f;
            return dmg;
        }

        void OnServerTick1s(float dt)
        {
            if (NoFallUntil.Count == 0) return;
            long now = sapi.World.ElapsedMilliseconds;
            var done = new List<long>();
            foreach (var kv in NoFallUntil) if (now > kv.Value) done.Add(kv.Key);
            foreach (var id in done) NoFallUntil.Remove(id);
        }

        // ------------------------------------------------------------------ client

        public override void StartClientSide(ICoreClientAPI api)
        {
            Smiting.StartClient(api);
            capi = api;
            ClientInstance = this;
            api.Event.LevelFinalize += OnClientLevelFinalize;
            JewelryTab.Setup(api, this);
            ClientEffects.Start(api);
            var owlEyes = new OwlEyes(api);
            api.Event.RegisterRenderer(owlEyes, EnumRenderStage.Before, "lostrelics-owleyes");
            api.Event.RegisterRenderer(owlEyes, EnumRenderStage.Done, "lostrelics-owleyes-restore");
            DrifterSenses.Start(api);
            Nightmare.StartClient(api);
        }

        void OnClientLevelFinalize()
        {
            var plr = capi.World.Player;
            ClientInv = new InventoryJewelry(plr.PlayerUID, capi);
            ClientInv.FromTreeAttributes(plr.Entity.WatchedAttributes.GetTreeAttribute(JewelryAttr));
            plr.InventoryManager.OpenInventory(ClientInv);
            plr.Entity.WatchedAttributes.RegisterModifiedListener(JewelryAttr, OnClientJewelryAttr);
            HotbarBagSlot.Start(capi, this);
            clientLiftSignature = LiftSignature();
        }

        void OnClientJewelryAttr()
        {
            var plr = capi.World.Player;
            if (ClientInv == null || plr?.Entity == null) return;
            ClientInv.FromTreeAttributes(plr.Entity.WatchedAttributes.GetTreeAttribute(JewelryAttr));
            JewelryTab.RefreshIfNeeded();
            HotbarBagSlot.Refresh();
            string sig = LiftSignature();
            if (sig != clientLiftSignature)
            {
                clientLiftSignature = sig;
                var bp = plr.InventoryManager.GetOwnInventory(GlobalConstants.backpackInvClassName) as InventoryBase;
                if (bp != null && bp.Count > 0)
                {
                    bp.AfterBlocksLoaded(capi.World);
                    bp.DidModifyItemSlot(bp[0]);
                }
            }
        }

        string LiftSignature()
        {
            if (ClientInv == null) return "";
            var bag = ClientInv[InventoryJewelry.LiftBagSlot].Itemstack;
            return ClientInv.HasExtraBag + "|" + (bag?.Collectible.Code.ToString() ?? "-");
        }
    }
}
