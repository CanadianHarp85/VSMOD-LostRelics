using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;

namespace LostRelics
{
    /// <summary>
    /// Necklace of Animalism: animals near the wearer behave as generation 10 (fully domesticated).
    /// The real generation is remembered and restored once no wearer is around.
    /// </summary>
    public static class Animalism
    {
        const string OrigKey = "lostrelicsOrigGeneration";
        const float Range = 16f;
        const float ReleaseRange = 24f;
        const int TameGeneration = 10;

        static ICoreServerAPI sapi;
        static readonly HashSet<long> boosted = new HashSet<long>();

        public static void StartServer(ICoreServerAPI api)
        {
            sapi = api;
            boosted.Clear();
            api.Event.RegisterGameTickListener(OnTick, 2000);
            api.Event.OnEntityLoaded += Restore;
        }

        static bool IsAnimal(Entity e)
        {
            if (e == null || e is EntityPlayer || !(e is EntityAgent) || !e.Alive) return false;
            if (Factions.Has(e, "rust-creature")) return false;
            return e.HasBehavior("multiply") || e.HasBehavior("grow") || e.HasBehavior("milkable")
                || e.HasBehavior("ropetieable") || e.HasBehavior("pettable") || e.HasBehavior("multiplybase");
        }

        static void OnTick(float dt)
        {
            var wearers = new List<Entity>();
            foreach (var p in sapi.World.AllOnlinePlayers)
            {
                if (p.Entity is { Alive: true } && LostRelicsMod.Worn(p.Entity, "animalism")) wearers.Add(p.Entity);
            }

            foreach (var w in wearers)
            {
                foreach (var e in sapi.World.GetEntitiesAround(w.Pos.XYZ, Range, 8, e => e.Pos.Dimension == w.Pos.Dimension && IsAnimal(e) && e.Pos.SquareDistanceTo(w.Pos) <= Range * Range))
                {
                    var wa = e.WatchedAttributes;
                    if (!wa.HasAttribute(OrigKey))
                    {
                        int gen = wa.GetInt("generation", 0);
                        if (gen >= TameGeneration) continue;
                        wa.SetInt(OrigKey, gen);
                        wa.SetInt("generation", TameGeneration);
                    }
                    boosted.Add(e.EntityId);
                }
            }

            if (boosted.Count == 0) return;
            var release = new List<long>();
            foreach (var id in boosted)
            {
                var e = sapi.World.GetEntityById(id);
                if (e == null) { release.Add(id); continue; }
                bool near = false;
                foreach (var w in wearers)
                {
                    if (w.Pos.Dimension == e.Pos.Dimension && w.Pos.SquareDistanceTo(e.Pos.XYZ) < ReleaseRange * ReleaseRange) { near = true; break; }
                }
                if (!near) { Restore(e); release.Add(id); }
            }
            foreach (var id in release) boosted.Remove(id);
        }

        static void Restore(Entity e)
        {
            var wa = e?.WatchedAttributes;
            if (wa == null || !wa.HasAttribute(OrigKey)) return;
            int orig = wa.GetInt(OrigKey, 0);
            // If it bred while tamed the generation may have moved on; only undo our own bump.
            if (wa.GetInt("generation", 0) == TameGeneration) wa.SetInt("generation", orig);
            wa.RemoveAttribute(OrigKey);
        }
    }
}
