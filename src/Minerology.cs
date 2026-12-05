using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace LostRelics
{
    /// <summary>
    /// Circlet of Minerology: stone and ore break twice as fast while the wearer is within 10 blocks
    /// of one of their own prospecting pick readings that showed a high (or better) deposit.
    /// </summary>
    public static class Minerology
    {
        public const string ActiveFlag = "minerologyActive";
        const double Range = 10;
        const double HighFactor = 3 / 7.5; // propick "high" density

        static ICoreServerAPI sapi;
        static OreMapLayer layer;

        public static void StartServer(ICoreServerAPI api)
        {
            sapi = api;
            layer = null;
            api.Event.RegisterGameTickListener(OnTick, 1000);
        }

        static OreMapLayer Layer()
        {
            if (layer != null) return layer;
            var wm = sapi.ModLoader.GetModSystem<WorldMapManager>();
            if (wm?.MapLayers == null) return null;
            foreach (var l in wm.MapLayers) if (l is OreMapLayer o) return layer = o;
            return null;
        }

        static void OnTick(float dt)
        {
            foreach (IServerPlayer plr in sapi.World.AllOnlinePlayers)
            {
                var e = plr.Entity;
                if (e == null) continue;
                bool active = false;
                if (LostRelicsMod.Worn(e, "minerology"))
                {
                    List<PropickReading> readings = null;
                    try { readings = Layer()?.getOrLoadReadings(plr); } catch { }
                    if (readings != null)
                    {
                        var pos = e.Pos.XYZ;
                        foreach (var r in readings)
                        {
                            if (r?.Position == null || r.Position.SquareDistanceTo(pos) > Range * Range) continue;
                            if (r.HighestReading >= HighFactor) { active = true; break; }
                        }
                    }
                }
                if (e.WatchedAttributes.GetBool("lostrelics:" + ActiveFlag) != active)
                {
                    e.WatchedAttributes.SetBool("lostrelics:" + ActiveFlag, active);
                }
            }
        }
    }
}
