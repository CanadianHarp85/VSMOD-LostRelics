using System;
using System.Collections.Generic;
using System.Reflection;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace LostRelics
{
    public class BlockEntityEffigy : BlockEntity
    {
        public string Kind => Block?.Variant["type"] ?? "drifter";

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api);
            if (api.Side == EnumAppSide.Server) Effigies.Add(Pos, Kind);
            else RegisterGameTickListener(ClientTick, 250);
        }

        void ClientTick(float dt)
        {
            if (Kind != "seraph") return;
            if (Api.World.Rand.NextDouble() < 0.6)
            {
                Fx.Sparkle(Api.World, Pos.ToVec3d().Add(0.5, 1.1, 0.5), ColorUtil.ToRgba(255, 140, 240, 255), 1, 0.4f);
            }
        }

        public override void OnBlockRemoved() { base.OnBlockRemoved(); if (Api?.Side == EnumAppSide.Server) Effigies.Remove(Pos); }
        public override void OnBlockUnloaded() { base.OnBlockUnloaded(); if (Api?.Side == EnumAppSide.Server) Effigies.Remove(Pos); }
    }

    public static class Effigies
    {
        static ICoreServerAPI sapi;
        static readonly Dictionary<BlockPos, string> effigies = new Dictionary<BlockPos, string>();
        static int tickCount;

        public const float AttractRange = 32f;
        public const float RepelRange = 15f;

        public static void StartServer(ICoreServerAPI api)
        {
            sapi = api;
            effigies.Clear();
            api.Event.RegisterGameTickListener(OnTick, 1000);
        }

        public static void Add(BlockPos pos, string kind) { effigies[pos.Copy()] = kind; }
        public static void Remove(BlockPos pos) { effigies.Remove(pos); }

        /// <summary>True if <paramref name="pos"/> is inside a Valkoyev Effigy's protected zone.</summary>
        public static bool InRepelZone(Vec3d pos)
        {
            foreach (var kv in effigies)
            {
                if (kv.Value != "valkoyev") continue;
                if (pos.DistanceTo(kv.Key.X + 0.5, kv.Key.InternalY + 0.5, kv.Key.Z + 0.5) <= RepelRange) return true;
            }
            return false;
        }

        static bool IsDrifter(Entity e) => e != null && e.Alive && (e.Code?.Path?.StartsWith("drifter") ?? false);

        static void OnTick(float dt)
        {
            if (effigies.Count == 0) return;
            tickCount++;
            var list = new List<KeyValuePair<BlockPos, string>>(effigies);
            foreach (var kv in list)
            {
                var center = new Vec3d(kv.Key.X + 0.5, kv.Key.InternalY + 0.5, kv.Key.Z + 0.5);
                switch (kv.Value)
                {
                    case "seraph": Seraph(center, kv.Key.dimension); break;
                    case "valkoyev": Repel(center, kv.Key.dimension); break;
                    case "drifter": if (tickCount % 3 == 0) Attract(center, kv.Key.dimension); break;
                }
            }
        }

        static void Seraph(Vec3d center, int dimension)
        {
            foreach (var e in sapi.World.GetEntitiesAround(center, 2.5f, 2.5f, e => e is EntityPlayer && e.Alive && e.Pos.Dimension == dimension))
            {
                // "within 1 block": the player's feet are within ~1.5 blocks of the effigy's centre.
                double dx = e.Pos.X - center.X, dz = e.Pos.Z - center.Z, dy = e.Pos.InternalY - (center.Y - 0.5);
                if (dx * dx + dz * dz > 1.5 * 1.5 || Math.Abs(dy) > 1.6) continue;
                var health = e.GetBehavior<EntityBehaviorHealth>();
                if (health == null || health.Health >= health.MaxHealth) continue;
                e.ReceiveDamage(new DamageSource { Source = EnumDamageSource.Internal, Type = EnumDamageType.Heal }, 0.25f);
                Fx.Sparkle(sapi.World, e.Pos.XYZ.Add(0, 1, 0), ColorUtil.ToRgba(255, 140, 240, 255), 4, 0.4f);
            }
        }

        static void Repel(Vec3d center, int dimension)
        {
            foreach (var e in sapi.World.GetEntitiesAround(center, RepelRange, RepelRange, e => IsDrifter(e) && e.Pos.Dimension == dimension))
            {
                double dist = e.Pos.XYZ.DistanceTo(center);
                if (dist > RepelRange) continue;
                var ai = e.GetBehavior<EntityBehaviorTaskAI>();
                if (ai?.PathTraverser == null) continue;
                double dx = e.Pos.X - center.X, dz = e.Pos.Z - center.Z;
                double len = Math.Sqrt(dx * dx + dz * dz);
                if (len < 0.01) { dx = 1; dz = 0; len = 1; }
                var target = new Vec3d(center.X + dx / len * (RepelRange + 6), e.Pos.InternalY, center.Z + dz / len * (RepelRange + 6));
                ai.TaskManager.StopTasks();
                ai.PathTraverser.WalkTowards(target, 0.04f, 1f, () => { }, () => { });
            }
        }

        static void Attract(Vec3d center, int dimension)
        {
            foreach (var e in sapi.World.GetEntitiesAround(center, AttractRange, 12, e => IsDrifter(e) && e.Pos.Dimension == dimension))
            {
                double dist = e.Pos.XYZ.DistanceTo(center);
                if (dist < 3 || dist > AttractRange) continue;
                if (InRepelZone(e.Pos.XYZ)) continue;
                var ai = e.GetBehavior<EntityBehaviorTaskAI>();
                if (ai?.PathTraverser == null) continue;
                // Curious, not hypnotised: only wander over when not busy chasing something.
                if (IsBusy(ai)) continue;
                var r = sapi.World.Rand;
                var target = center.AddCopy(r.NextDouble() * 3 - 1.5, 0, r.NextDouble() * 3 - 1.5);
                ai.PathTraverser.NavigateTo_Async(target, 0.025f, 2f, () => { }, () => { }, null, 2000);
            }
        }

        static bool IsBusy(EntityBehaviorTaskAI ai)
        {
            try
            {
                foreach (var task in ai.TaskManager.ActiveTasksBySlot)
                {
                    if (task == null) continue;
                    string n = task.GetType().Name;
                    if (n.Contains("Melee") || n.Contains("Seek") || n.Contains("Throw") || n.Contains("Flee")) return true;
                }
            }
            catch { }
            return false;
        }
    }

    // ---------------------------------------------------------------- ancient tablet

    public class BlockEntityAncientTablet : BlockEntity
    {
        static FieldInfo bloomUntil, bloomStart, bloomBurning;
        double lastHours = double.NaN;

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api);
            if (api.Side != EnumAppSide.Server) return;
            if (bloomUntil == null)
            {
                var t = typeof(BlockEntityBloomery);
                var f = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                bloomUntil = t.GetField("burningUntilTotalDays", f);
                bloomStart = t.GetField("burningStartTotalDays", f);
                bloomBurning = t.GetField("burning", f);
            }
            RegisterGameTickListener(OnTick, 2000);
        }

        void OnTick(float dt)
        {
            double now = Api.World.Calendar.TotalHours;
            if (double.IsNaN(lastHours)) { lastHours = now; return; }
            double elapsed = now - lastHours;
            lastHours = now;
            if (elapsed <= 0 || elapsed > 24) return;

            var above = Api.World.BlockAccessor.GetBlockEntity(Pos.UpCopy());
            if (above is BlockEntityBarrel barrel)
            {
                if (barrel.Sealed && barrel.SealedSinceTotalHours > 0)
                {
                    // Pretend twice as much time has passed.
                    barrel.SealedSinceTotalHours -= elapsed;
                    barrel.MarkDirty();
                }
            }
            else if (above is BlockEntityBloomery bloomery && bloomUntil != null)
            {
                bool burning = bloomBurning != null && (bool)bloomBurning.GetValue(bloomery);
                if (burning)
                {
                    double days = elapsed / Api.World.Calendar.HoursPerDay;
                    bloomUntil.SetValue(bloomery, (double)bloomUntil.GetValue(bloomery) - days);
                    if (bloomStart != null) bloomStart.SetValue(bloomery, (double)bloomStart.GetValue(bloomery) - days);
                    bloomery.MarkDirty();
                }
            }
            else return;

            if (Api.World.Rand.NextDouble() < 0.5)
            {
                Fx.Sparkle(Api.World, Pos.ToVec3d().Add(0.5, 1.05, 0.5), ColorUtil.ToRgba(255, 90, 200, 255), 3, 0.5f);
            }
        }
    }
}
