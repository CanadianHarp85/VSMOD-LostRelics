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
        public static void Launch(double blocks, int apexHoverMs = 0)
        {
            var e = capi?.World.Player?.Entity;
            if (e == null) return;
            launchTargetY = e.Pos.Y + blocks;
            launchUntilMs = capi.World.ElapsedMilliseconds + 3000;
            apexHover = apexHoverMs;
        }

        static int apexHover;
        static long hoverUntilMs;

        static void OnTick(float dt)
        {
            Movement.Tick(capi, dt);
            var pe = capi.World.Player?.Entity;
            if (pe != null && capi.World.ElapsedMilliseconds < hoverUntilMs)
            {
                pe.Pos.Motion.Y = 0;
                return;
            }
            if (double.IsNaN(launchTargetY)) return;
            var e = capi.World.Player?.Entity;
            if (e == null || capi.World.ElapsedMilliseconds > launchUntilMs || e.Pos.Y >= launchTargetY)
            {
                if (e != null && e.Pos.Motion.Y > 0.15) e.Pos.Motion.Y = 0.15;
                launchTargetY = double.NaN;
                if (e != null && apexHover > 0) { hoverUntilMs = capi.World.ElapsedMilliseconds + apexHover; e.Pos.Motion.Y = 0; }
                apexHover = 0;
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
