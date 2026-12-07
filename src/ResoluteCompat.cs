using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace LostRelics
{
    /// <summary>
    /// Extras when Stand Resolute (modid standresolute) is installed too. No hard dependency:
    /// its Valkoyev is found by entity code and its methods by reflection.
    /// - Scroll of Valkoyev summons a Valkoyev for 3 minutes that never fights players and hunts rust creatures.
    /// - Book of Warding sends a Valkoyev away (it leaves after 2 seconds).
    /// </summary>
    public static class ResoluteCompat
    {
        public const string SummonAttr = "lostrelics:summonUntil";
        public static readonly AssetLocation ValkoyevCode = new AssetLocation("standresolute", "valkoyev");
        const int SummonMs = 3 * 60 * 1000;

        static ICoreServerAPI sapi;
        static readonly Dictionary<long, long> leaving = new Dictionary<long, long>(); // entity id -> die at (elapsed ms)

        public static bool Enabled(ICoreAPI api) => api?.ModLoader?.IsModEnabled("standresolute") == true;

        public static bool IsValkoyev(Entity e) => e?.Code != null && e.Code.Domain == "standresolute" && e.Code.Path == "valkoyev";

        public static bool IsSummoned(Entity e) => IsValkoyev(e) && e.WatchedAttributes.GetLong(SummonAttr) > 0;

        public static void StartServer(ICoreServerAPI api)
        {
            sapi = api;
            leaving.Clear();
            if (!Enabled(api)) return;
            api.Event.RegisterGameTickListener(OnTick, 500);
        }

        /// <summary>Harmony patches on Stand Resolute's EntityValkoyev, if it's loaded.</summary>
        public static void ApplyPatches(Harmony h, ILogger log)
        {
            var t = AccessTools.TypeByName("StandResolute.EntityValkoyev");
            if (t == null) return;
            try
            {
                var recv = AccessTools.Method(t, "ReceiveDamage");
                if (recv != null) h.Patch(recv, prefix: new HarmonyMethod(typeof(ResoluteCompat), nameof(ReceiveDamagePrefix)));
                var die = AccessTools.Method(t, "Die");
                if (die != null) h.Patch(die, prefix: new HarmonyMethod(typeof(ResoluteCompat), nameof(DiePrefix)));
            }
            catch (Exception e) { log.Warning("[lostrelics] Stand Resolute patches failed: {0}", e.Message); }
        }

        // A summoned Valkoyev can't be hurt by players, so it never turns on them.
        static bool ReceiveDamagePrefix(Entity __instance, DamageSource damageSource, ref bool __result)
        {
            if (!IsSummoned(__instance) || damageSource == null || damageSource.Type == EnumDamageType.Heal) return true;
            if (damageSource.GetCauseEntity() is EntityPlayer) { __result = false; return false; }
            return true;
        }

        // A summoned Valkoyev drops no loot: it fades away instead of dying normally.
        static void DiePrefix(Entity __instance, ref EnumDespawnReason reason)
        {
            if (reason == EnumDespawnReason.Death && IsSummoned(__instance)) reason = EnumDespawnReason.Expire;
        }

        const string BookSummonUntil = "lostrelics:bookSummonUntil";
        const string BookSummonId = "lostrelics:bookSummonId";

        public static bool HasBookSummon(EntityPlayer player)
        {
            if (player.WatchedAttributes.GetLong(BookSummonUntil) <= Reclamation.NowMs) return false;
            var existing = player.World.GetEntityById(player.WatchedAttributes.GetLong(BookSummonId));
            return existing == null || existing.Alive;
        }

        public static bool Summon(EntityPlayer byPlayer, bool fromBook = false)
        {
            var world = byPlayer.World;
            var type = world.GetEntityType(ValkoyevCode);
            if (type == null) return false;
            var e = world.ClassRegistry.CreateEntity(type);
            var at = byPlayer.Pos.XYZ;
            double a = world.Rand.NextDouble() * Math.PI * 2;
            e.Pos.SetPos(at.X + Math.Cos(a) * 2, at.Y + 0.5, at.Z + Math.Sin(a) * 2);
            e.Pos.Yaw = byPlayer.Pos.Yaw;
            e.WatchedAttributes.SetLong(SummonAttr, Reclamation.NowMs + SummonMs);
            e.Pos.Dimension = byPlayer.Pos.Dimension;
            world.SpawnEntity(e);
            if (fromBook)
            {
                byPlayer.WatchedAttributes.SetLong(BookSummonId, e.EntityId);
                byPlayer.WatchedAttributes.SetLong(BookSummonUntil, e.WatchedAttributes.GetLong(SummonAttr));
            }
            world.PlaySoundAt(new AssetLocation("game:sounds/effect/deepbell"), e, null, false, 32, 0.6f);
            Fx.Burst(world, e.Pos.XYZ.Add(0, 1, 0), ColorUtil.ToRgba(230, 255, 236, 150), 40);
            return true;
        }

        /// <summary>Book of Warding: the Valkoyev ascends and is gone 2 seconds later.</summary>
        public static void SendAway(Entity v)
        {
            if (v == null || !v.Alive || leaving.ContainsKey(v.EntityId)) return;
            leaving[v.EntityId] = v.World.ElapsedMilliseconds + 2000;
            try { AccessTools.Method(v.GetType(), "Ascend")?.Invoke(v, null); } catch { }
            Fx.Burst(v.World, v.Pos.XYZ.Add(0, 1, 0), ColorUtil.ToRgba(220, 240, 200, 110), 20);
        }

        static void OnTick(float dt)
        {
            long now = sapi.World.ElapsedMilliseconds;
            long unixNow = Reclamation.NowMs;
            foreach (var e in sapi.World.LoadedEntities.Values)
            {
                if (!e.Alive || !IsValkoyev(e)) continue;
                long until = e.WatchedAttributes.GetLong(SummonAttr);
                if (until > 0 && unixNow > until) SendAway(e);
            }
            if (leaving.Count == 0) return;
            var done = new List<long>();
            foreach (var kv in leaving)
            {
                if (now < kv.Value) continue;
                done.Add(kv.Key);
                var e = sapi.World.GetEntityById(kv.Key);
                if (e != null && e.Alive) e.Die(EnumDespawnReason.Expire);
            }
            foreach (var id in done) leaving.Remove(id);
        }
    }

    /// <summary>Book of Valois: fires the Valkoyev's sonic blast. 25 s cooldown, shown as a draining overlay on the icon.</summary>
    public static class Valois
    {
        public const string ReadyAttr = "lostrelics:valoisReady";
        public const int CooldownMs = 25000;
        const float Range = 18, Damage = 7, Knockback = 1.2f;
        const int Tier = 3;
        public const int OverlaySteps = 10;

        public static void Fire(EntityPlayer ep, EntitySelection entitySel)
        {
            var world = ep.World;
            var from = ep.Pos.XYZ.Add(0, ep.LocalEyePos.Y * 0.9, 0);
            var look = ep.Pos.GetViewVector().ToVec3d().Normalize();

            Entity target = entitySel?.Entity;
            if (target != null && (!target.Alive || target.Pos.DistanceTo(ep.Pos) > Range)) target = null;
            if (target == null)
            {
                double best = 0.96;
                foreach (var e in world.GetEntitiesAround(ep.Pos.XYZ, Range, Range, x => x != ep && x.Alive && x is EntityAgent))
                {
                    var to = e.Pos.XYZ.Add(0, e.SelectionBox.Y2 / 2, 0) - from;
                    double len = to.Length();
                    if (len < 0.5 || len > Range) continue;
                    double dot = (to.X * look.X + to.Y * look.Y + to.Z * look.Z) / len;
                    if (dot > best && ClearShot(world, from, e)) { best = dot; target = e; }
                }
            }

            Vec3d end = target != null ? target.Pos.XYZ.Add(0, target.SelectionBox.Y2 / 2, 0) : from + look * Range;
            Rings(world, from, end);
            world.PlaySoundAt(new AssetLocation("game:sounds/effect/deepbell"), ep, null, false, 32, 0.5f);
            world.PlaySoundAt(new AssetLocation("game:sounds/effect/swoosh"), end.X, end.Y, end.Z, null, true, 24, 1f);

            target?.ReceiveDamage(new DamageSource
            {
                Source = EnumDamageSource.Player,
                SourceEntity = ep,
                CauseEntity = ep,
                Type = EnumDamageType.BluntAttack,
                DamageTier = Tier,
                KnockbackStrength = Knockback
            }, Damage);
        }

        static bool ClearShot(IWorldAccessor world, Vec3d from, Entity t)
        {
            var to = t.Pos.XYZ.Add(0, t.SelectionBox.Y2 / 2, 0);
            var sel = world.InteresectionTester.GetSelectedBlock(from, to, (pos, block) =>
                block.CollisionBoxes != null && block.CollisionBoxes.Length > 0 && block.BlockMaterial != EnumBlockMaterial.Leaves);
            return sel == null;
        }

        // Same golden rings as Stand Resolute's Valkoyev sonic blast.
        static void Rings(IWorldAccessor world, Vec3d from, Vec3d to)
        {
            var dir = to - from;
            double len = dir.Length();
            if (len < 0.01) return;
            var n = dir / len;
            int rings = (int)Math.Max(3, len / 1.2);
            for (int i = 1; i <= rings; i++)
            {
                var p = from + n * (len * i / rings);
                var props = new SimpleParticleProperties(
                    8, 12, ColorUtil.ToRgba(220, 255, 236, 150),
                    p.AddCopy(-0.25, -0.25, -0.25), p.AddCopy(0.25, 0.25, 0.25),
                    new Vec3f((float)n.X * 0.6f - 0.4f, -0.4f, (float)n.Z * 0.6f - 0.4f),
                    new Vec3f((float)n.X * 0.6f + 0.4f, 0.4f, (float)n.Z * 0.6f + 0.4f),
                    0.5f, 0f, 0.3f, 0.6f, EnumParticleModel.Quad);
                props.VertexFlags = 220 & VertexFlags.GlowLevelBitMask;
                props.SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, 0.8f);
                props.OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, -200);
                world.SpawnParticles(props);
            }
        }

        // ---- cooldown overlay (client)
        static LoadedTexture[] overlays;

        public static void ApplyOverlay(ICoreClientAPI capi, ref ItemRenderInfo renderinfo)
        {
            var e = capi.World.Player?.Entity;
            long left = (e?.WatchedAttributes.GetLong(ReadyAttr) ?? 0) - Reclamation.NowMs;
            if (left <= 0) return;
            int step = (int)Math.Ceiling(left / (double)CooldownMs * OverlaySteps);
            step = GameMath.Clamp(step, 1, OverlaySteps);
            if (overlays == null) overlays = new LoadedTexture[OverlaySteps + 1];
            if (overlays[step] == null)
            {
                overlays[step] = new LoadedTexture(capi);
                capi.Render.GetOrLoadTexture(new AssetLocation(LostRelicsMod.Domain, "textures/gui/cooldown-" + step + ".png"), ref overlays[step]);
            }
            renderinfo.OverlayTexture = overlays[step];
            renderinfo.OverlayOpacity = 0.85f;
        }
    }
}
