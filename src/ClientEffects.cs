using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace LostRelics
{
    /// <summary>Client-side helpers (the local player's physics run on the client).</summary>
    public static class ClientEffects
    {
        static ICoreClientAPI capi;
        static double launchTargetY = double.NaN;
        static long launchUntilMs;

        public static void Start(ICoreClientAPI api)
        {
            capi = api;
            api.Event.RegisterGameTickListener(OnTick, 20);
        }

        /// <summary>Scroll of Ascendance: push the local player straight up by <paramref name="blocks"/>.</summary>
        public static void Launch(double blocks)
        {
            var e = capi?.World.Player?.Entity;
            if (e == null) return;
            launchTargetY = e.Pos.Y + blocks;
            launchUntilMs = capi.World.ElapsedMilliseconds + 3000;
        }

        static void OnTick(float dt)
        {
            if (double.IsNaN(launchTargetY)) return;
            var e = capi.World.Player?.Entity;
            if (e == null || capi.World.ElapsedMilliseconds > launchUntilMs || e.Pos.Y >= launchTargetY)
            {
                if (e != null && e.Pos.Motion.Y > 0.15) e.Pos.Motion.Y = 0.15;
                launchTargetY = double.NaN;
                return;
            }
            double remaining = launchTargetY - e.Pos.Y;
            e.Pos.Motion.Y = Math.Min(0.55, Math.Max(0.12, remaining * 0.08 + 0.1));
            if (capi.World.Rand.NextDouble() < 0.5)
            {
                Fx.Sparkle(capi.World, e.Pos.XYZ, ItemRelicScroll.ColorFor("ascendance"), 2, 0.4f);
            }
        }
    }
}
