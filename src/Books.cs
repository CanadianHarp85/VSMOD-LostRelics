using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace LostRelics
{
    /// <summary>Book of Bounding and Book of Warding: held relics with unlimited uses.</summary>
    public class ItemRelicBook : Item
    {
        public const string BoundReadyAttr = "lostrelics:boundReady";
        const int BoundCooldownMs = 2000;

        string Kind => Variant["type"] ?? Code.Path.Replace("book-", "");

        /// <summary>Books that spend uses: the Tome of Rituals, its two shrine forms and the Binding of Binds.</summary>
        bool HasUses => Kind is "thunderlord" or "rotted" or "blessed" or "binding";

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            dsc.AppendLine(Lang.Get("lostrelics:desc-" + Code.Path));
            if (HasUses) dsc.AppendLine(Lang.Get("lostrelics:ritual-uses", RitualUses.Left(inSlot.Itemstack, world), RitualUses.Max));
        }

        public override string GetHeldTpUseAnimation(ItemSlot activeHotbarSlot, Entity forEntity)
        {
            return Kind is "warding" or "binding" ? "interactstatic" : base.GetHeldTpUseAnimation(activeHotbarSlot, forEntity);
        }

        public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
        {
            if (!(byEntity is EntityPlayer ep) || !firstEvent)
            {
                base.OnHeldInteractStart(slot, byEntity, blockSel, entitySel, firstEvent, ref handling);
                return;
            }
            handling = EnumHandHandling.PreventDefault;

            if (Kind == "bounding" || Kind == "soaring")
            {
                long now = Reclamation.NowMs;
                if (now < ep.WatchedAttributes.GetLong(BoundReadyAttr)) return;
                // Bounding needs solid ground under your feet; Soaring also works in the air, but weaker.
                bool grounded = ep.OnGround || ep.FeetInLiquid;
                if (Kind == "bounding" && !grounded && api.Side == EnumAppSide.Client) return; // the client decides; server position can lag
                if (api.Side == EnumAppSide.Client)
                {
                    // The server sets the cooldown; mirror it locally so a quick double click can't fire twice.
                    ep.WatchedAttributes.SetLong(BoundReadyAttr, now + BoundCooldownMs);
                    if (Kind == "bounding") Movement.StartBound((ICoreClientAPI)api, 12, 16, true);
                    else if (grounded) Movement.StartBound((ICoreClientAPI)api, 8, 16, false);
                    else Movement.StartBound((ICoreClientAPI)api, 3, 12, false);
                    api.World.PlaySoundAt(new AssetLocation("game:sounds/effect/swoosh"), ep, null, true, 24, 1f);
                }
                else
                {
                    ep.WatchedAttributes.SetLong(BoundReadyAttr, now + BoundCooldownMs);
                    var mod = LostRelicsMod.ServerInstance;
                    if (mod != null) mod.NoFallUntil[ep.EntityId] = api.World.ElapsedMilliseconds + 8000;
                    Warding.AddSprintHunger(ep, 2.5f);
                }
                return;
            }

            if (Kind == "warding")
            {
                if (api.Side == EnumAppSide.Client) Movement.WardingActive = true;
                else
                {
                    if (ResoluteCompat.IsValkoyev(entitySel?.Entity)) ResoluteCompat.SendAway(entitySel.Entity);
                    Warding.Begin(ep);
                }
            }

            if (Kind == "thunderlord")
            {
                if (api.Side != EnumAppSide.Server || blockSel == null || ep.Player is not IServerPlayer ritualist)
                    return;
                if (ShrineRituals.TryConvert(ritualist, slot, blockSel.Position)) return;
                if (ThunderlordRitual.TrySummonOffering(ritualist, blockSel.Position))
                    return;
                if (ThunderlordRitual.TryCharge(ritualist, blockSel.Position)) RitualUses.Spend(ep, slot, true);
                return;
            }

            if (Kind is "rotted" or "blessed")
            {
                if (api.Side == EnumAppSide.Server && blockSel != null && ep.Player is IServerPlayer keeper &&
                    ShrineRituals.TryRaise(keeper, blockSel.Position, Kind)) RitualUses.Spend(ep, slot, true);
                return;
            }

            if (Kind == "binding")
            {
                UseBinding(slot, ep, blockSel, entitySel);
                return;
            }

            if (Kind == "valois")
            {
                long now = Reclamation.NowMs;
                if (now < ep.WatchedAttributes.GetLong(Valois.ReadyAttr)) return;
                ep.WatchedAttributes.SetLong(Valois.ReadyAttr, now + Valois.CooldownMs);
                if (api.Side == EnumAppSide.Server) Valois.Fire(ep, entitySel);
            }
        }

        /// <summary>
        /// Sitting is for rituals: banish a creature, charge a beacon or raise a shrine.
        /// Standing, a creature in sight is bound with those around it, and anything else wards like the Book of Warding.
        /// </summary>
        void UseBinding(ItemSlot slot, EntityPlayer ep, BlockSelection blockSel, EntitySelection entitySel)
        {
            bool server = api.Side == EnumAppSide.Server;
            var player = ep.Player as IServerPlayer;
            var target = Binding.Aim(ep, entitySel, blockSel);
            int left = RitualUses.Left(slot.Itemstack, api.World);
            if (ep.Controls.FloorSitting)
            {
                if (!server || player == null) return;
                if (target != null) { Binding.Banish(target); return; }
                if (blockSel == null || ThunderlordRitual.TrySummonOffering(player, blockSel.Position)) return;
                if (left <= 0) ShrineRituals.Tell(player, "lostrelics:ritual-spent");
                else if (ShrineRituals.TryRaise(player, blockSel.Position, null) || ThunderlordRitual.TryCharge(player, blockSel.Position))
                    RitualUses.Spend(ep, slot, false);
                return;
            }
            if (target != null && Binding.AnyLoose(target))
            {
                if (left > 0)
                {
                    if (server && Binding.Bind(target) > 0) RitualUses.Spend(ep, slot, false);
                    return;
                }
                if (server) ShrineRituals.Tell(player, "lostrelics:ritual-spent");
            }
            if (server) Warding.Begin(ep);
            else Movement.WardingActive = true;
        }

        public override void OnBeforeRender(ICoreClientAPI capi, ItemStack itemstack, EnumItemRenderTarget target, ref ItemRenderInfo renderinfo)
        {
            base.OnBeforeRender(capi, itemstack, target, ref renderinfo);
            if (Kind == "valois" && target == EnumItemRenderTarget.Gui) Valois.ApplyOverlay(capi, ref renderinfo);
        }

        public override bool OnHeldInteractStep(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
        {
            if (Kind is not ("warding" or "binding") || !(byEntity is EntityPlayer ep)) return false;
            if (Kind == "binding" && !(api.Side == EnumAppSide.Client ? Movement.WardingActive : Warding.IsWarding(ep))) return false;
            if (api.Side == EnumAppSide.Client)
            {
                Movement.WardingActive = true;
                ep.Controls.Sprint = false;
                ep.Controls.Jump = false;
            }
            else Warding.Step(ep);
            return true;
        }

        public override void OnHeldInteractStop(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
        {
            End(byEntity);
        }

        public override bool OnHeldInteractCancel(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, EnumItemUseCancelReason cancelReason)
        {
            End(byEntity);
            return true;
        }

        void End(EntityAgent byEntity)
        {
            if (Kind is not ("warding" or "binding")) return;
            if (api.Side == EnumAppSide.Client) Movement.WardingActive = false;
            else if (byEntity is EntityPlayer ep) Warding.End(ep);
        }
    }

    /// <summary>
    /// Server side of the Book of Warding. Works like a Temporal Field idol, but only in front of you:
    /// a 4-block field centred 2 blocks ahead pushes creatures away from you, turns projectiles back,
    /// stops rift creatures spawning inside it and gives off sky-blue light.
    /// </summary>
    public static class Warding
    {
        public const string ActiveAttr = "lostrelics:wardUntil";
        const double Radius = 4, Ahead = 2, VRadius = 3;
        const double MinPush = 0.03, MaxPush = 0.12; // same as the Temporal Field idols

        static readonly Dictionary<long, long> nextTick = new Dictionary<long, long>();
        static readonly HashSet<EntityPlayer> active = new HashSet<EntityPlayer>();
        static readonly string[] ignore = { "eidolon", "erel", "armorstand", "strawdummy", "mannequin" };
        static readonly string[] riftCreatures = { "drifter", "locust", "bowtorn", "shiver", "bell" };

        public static void StartServer(ICoreServerAPI api)
        {
            nextTick.Clear();
            active.Clear();
            api.Event.OnTrySpawnEntity += OnTrySpawnEntity;
        }

        public static bool IsWarding(Entity e) => e is EntityPlayer && e.WatchedAttributes.GetLong(ActiveAttr) > Reclamation.NowMs;

        public static void Begin(EntityPlayer ep)
        {
            active.Add(ep);
            Refresh(ep, true);
        }

        public static void End(EntityPlayer ep)
        {
            active.Remove(ep);
            if (ep.WatchedAttributes.GetLong(ActiveAttr) != 0) ep.WatchedAttributes.SetLong(ActiveAttr, 0);
        }

        static void Refresh(EntityPlayer ep, bool force)
        {
            long now = Reclamation.NowMs;
            // Sync sparingly: the light and spawn check read this timestamp.
            if (force || ep.WatchedAttributes.GetLong(ActiveAttr) - now < 400) ep.WatchedAttributes.SetLong(ActiveAttr, now + 1000);
        }

        public static void Step(EntityPlayer ep)
        {
            var world = ep.World;
            long now = world.ElapsedMilliseconds;
            if (nextTick.TryGetValue(ep.EntityId, out long at) && now < at) return;
            nextTick[ep.EntityId] = now + 100;
            active.Add(ep);
            Refresh(ep, false);

            Vec3d me = ep.Pos.XYZ;
            Vec3d fwd = Forward(ep);
            Vec3d center = me.AddCopy(fwd.X * Ahead, 0, fwd.Z * Ahead);
            var ents = world.GetEntitiesAround(center, (float)Radius + 1, (float)VRadius, e => e != ep && e.Pos != null);
            if (ents == null) return;
            foreach (var e in ents)
            {
                double dx = e.Pos.X - center.X, dz = e.Pos.Z - center.Z;
                if (dx * dx + dz * dz > Radius * Radius) continue;
                double px = e.Pos.X - me.X, pz = e.Pos.Z - me.Z;
                if (px * fwd.X + pz * fwd.Z < 0) continue; // only the half in front of you
                double dist = Math.Sqrt(px * px + pz * pz);
                double nx, nz;
                if (dist < 0.05) { nx = fwd.X; nz = fwd.Z; dist = 0.05; }
                else { nx = px / dist; nz = pz / dist; }

                if (IsProjectile(e))
                {
                    var m = e.Pos.Motion;
                    double inward = -(m.X * nx + m.Z * nz);
                    if (inward <= 0) continue;
                    double speed = Math.Sqrt(m.X * m.X + m.Z * m.Z) * 0.6;
                    m.X = nx * speed; m.Z = nz * speed; m.Y = Math.Max(m.Y, 0.02);
                    continue;
                }
                if (!e.Alive || !(e is EntityAgent) || e is EntityPlayer || Ignored(e)) continue;
                // Valkoyev are pushed like anything else; only a direct click with the book sends one away.

                double t = 1.0 - Math.Min(1, dist / (Ahead + Radius));
                double push = MinPush + (MaxPush - MinPush) * t;
                var mo = e.Pos.Motion;
                mo.X += nx * push;
                mo.Z += nz * push;
                if (e.CollidedHorizontally && e.OnGround) mo.Y = Math.Max(mo.Y, 0.12);
            }
        }

        static Vec3d Forward(Entity e)
        {
            var v = e.Pos.GetViewVector();
            double len = Math.Sqrt(v.X * v.X + v.Z * v.Z);
            return len < 1e-4 ? new Vec3d(0, 0, 1) : new Vec3d(v.X / len, 0, v.Z / len);
        }

        static bool Ignored(Entity e)
        {
            string p = e.Code?.Path ?? "";
            foreach (var i in ignore) if (p.StartsWith(i)) return true;
            return false;
        }

        // Same name check as the Temporal Field mod (no hard dependency on projectile classes).
        static bool IsProjectile(Entity e)
        {
            for (Type t = e.GetType(); t != null && t != typeof(Entity); t = t.BaseType)
            {
                if (t.Name.Contains("Projectile") || t.Name.Contains("Thrown")) return true;
            }
            return false;
        }

        static bool OnTrySpawnEntity(IBlockAccessor ba, ref EntityProperties properties, Vec3d pos, long herdId)
        {
            if (active.Count == 0 || properties?.Code == null) return true;
            string p = properties.Code.Path;
            bool rift = false;
            foreach (var r in riftCreatures) if (p.StartsWith(r)) { rift = true; break; }
            if (!rift) return true;
            active.RemoveWhere(ep => ep == null || !ep.Alive || !IsWarding(ep));
            foreach (var ep in active)
            {
                var fwd = Forward(ep);
                double cx = ep.Pos.X + fwd.X * Ahead, cz = ep.Pos.Z + fwd.Z * Ahead;
                double dx = pos.X - cx, dz = pos.Z - cz;
                if (Math.Abs(pos.Y - ep.Pos.InternalY) <= VRadius && dx * dx + dz * dz <= Radius * Radius) return false;
            }
            return true;
        }

        static readonly FieldInfo movementPenalty = AccessTools.Field(typeof(EntityBehaviorHunger), "movementPenalty");

        /// <summary>Extra satiety a second of sprinting costs over walking: vanilla's 2.22 - 0.72.</summary>
        const float SprintSatietyPerSecond = 1.5f;

        /// <summary>Counts as <paramref name="seconds"/> of sprinting for hunger.</summary>
        public static void AddSprintHunger(EntityPlayer ep, float seconds)
        {
            var h = ep.GetBehavior<EntityBehaviorHunger>();
            if (h == null || movementPenalty == null) return;
            float speed = ep.World.Calendar.SpeedOfTime * ep.World.Calendar.CalendarSpeedMul / 30f;
            movementPenalty.SetValue(h, (float)movementPenalty.GetValue(h) + SprintSatietyPerSecond * seconds * speed);
        }
    }

    /// <summary>Server checks for the cloak-slot relics.</summary>
    public static class Cloaks
    {
        public static readonly Dictionary<long, long> DashUntil = new Dictionary<long, long>();
        static readonly Dictionary<long, bool> prevFwd = new Dictionary<long, bool>();
        static readonly Dictionary<long, long> lastTap = new Dictionary<long, long>();
        static ICoreServerAPI sapi;

        public static void StartServer(ICoreServerAPI api)
        {
            sapi = api;
            DashUntil.Clear(); prevFwd.Clear(); lastTap.Clear();
            api.Event.RegisterGameTickListener(OnTick, 50);
        }

        static void OnTick(float dt)
        {
            long now = sapi.World.ElapsedMilliseconds;
            foreach (IServerPlayer p in sapi.World.AllOnlinePlayers)
            {
                var e = p.Entity;
                if (e == null) continue;
                var c = e.ServerControls;
                long id = e.EntityId;

                // Valkoyev cloak jump: no fall damage from it
                if (LostRelicsMod.Worn(e, "valkoyevcloak") && c.Sneak && c.Jump)
                {
                    var mod = LostRelicsMod.ServerInstance;
                    if (mod != null) mod.NoFallUntil[id] = now + 4000;
                }

                // Cape of Dashing: double-tap forward opens a short window where your hits do double damage
                if (LostRelicsMod.Worn(e, "dashing"))
                {
                    bool fwd = c.Forward && !c.Backward;
                    prevFwd.TryGetValue(id, out bool was);
                    if (fwd && !was)
                    {
                        if (lastTap.TryGetValue(id, out long t) && now - t < 350) { DashUntil[id] = now + 900; lastTap.Remove(id); }
                        else lastTap[id] = now;
                    }
                    prevFwd[id] = fwd;
                }
            }
        }

        public static bool Dashing(Entity e)
        {
            return e != null && DashUntil.TryGetValue(e.EntityId, out long until) && e.World.ElapsedMilliseconds < until;
        }
    }
}

namespace LostRelics
{
    /// <summary>Book of Rigidity: while held, creatures within 8 blocks stop walking and can't walk.</summary>
    public static class Rigidity
    {
        public const double Radius = 8;
        /// <summary>Entity ids held in place right now (server).</summary>
        public static readonly HashSet<long> Frozen = new HashSet<long>();
        static ICoreServerAPI sapi;

        public static void StartServer(ICoreServerAPI api)
        {
            sapi = api;
            Frozen.Clear();
            api.Event.RegisterGameTickListener(OnTick, 100);
        }

        static bool Holds(EntityPlayer ep)
        {
            bool Is(ItemSlot s) => s?.Itemstack?.Collectible is ItemRelicBook && s.Itemstack.Collectible.Code.Path == "book-rigidity";
            return Is(ep.RightHandItemSlot) || Is(ep.LeftHandItemSlot);
        }

        static void OnTick(float dt)
        {
            var now = new HashSet<long>();
            foreach (IServerPlayer p in sapi.World.AllOnlinePlayers)
            {
                var ep = p.Entity;
                if (ep == null || !ep.Alive || !Holds(ep)) continue;
                var ents = sapi.World.GetEntitiesAround(ep.Pos.XYZ, (float)Radius, (float)Radius,
                    e => e is EntityAgent && !(e is EntityPlayer) && e.Alive && e.Pos.DistanceTo(ep.Pos.XYZ) <= Radius);
                if (ents == null) continue;
                foreach (var e in ents)
                {
                    now.Add(e.EntityId);
                    var agent = (EntityAgent)e;
                    if (!Frozen.Contains(e.EntityId))
                    {
                        agent.GetBehavior<EntityBehaviorTaskAI>()?.PathTraverser?.Stop();
                        if (sapi.World.Rand.NextDouble() < 0.5) Fx.Sparkle(sapi.World, e.Pos.XYZ.Add(0, e.SelectionBox.Y2, 0), ColorUtil.ToRgba(200, 150, 170, 200), 3, 0.3f);
                    }
                    agent.Controls.WalkVector.Set(0, 0, 0);
                    agent.Pos.Motion.X = 0;
                    agent.Pos.Motion.Z = 0;
                }
            }
            Frozen.Clear();
            Frozen.UnionWith(now);
        }
    }
}
