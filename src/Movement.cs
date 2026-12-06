using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace LostRelics
{
    /// <summary>
    /// Client-side movement relics (the local player's physics run on the client):
    /// Cloak of Valkoyev (sneak + jump: 4 blocks up, 0.5 s hang at the top),
    /// Cloak of Whimsy (spin your view in circles to float up; slow fall after 20 blocks of falling),
    /// Cape of Dashing (double-tap forward: dash 6 blocks),
    /// Book of Bounding (12 up and 16 forward, then a 3-block bounce on landing),
    /// Book of Warding (no running or jumping while held up).
    /// </summary>
    public static class Movement
    {
        // Valkoyev cloak
        static long cloakReadyMs;

        // Whimsy
        static float lastYaw = float.NaN;
        static double spinAccum; // radians turned recently (decays)
        static double fallStartY = double.NaN;

        // Dashing
        static bool prevForward;
        static long lastForwardTapMs;
        static Vec3d dashStart, dashDir;
        static long dashUntilMs;

        // Bounding
        static int boundPhase; // 0 idle, 1 rising, 2 gliding/falling, 3 bounced
        static Vec3d boundStart, boundDir;
        static long boundSafetyMs;
        static double boundUp = 12, boundForward = 16;
        static bool boundBounce = true;

        public static bool WardingActive;

        public static void Tick(ICoreClientAPI capi, float dt)
        {
            var e = capi.World.Player?.Entity;
            if (e == null || !e.Alive) { boundPhase = 0; dashUntilMs = 0; return; }
            long now = capi.World.ElapsedMilliseconds;
            var c = e.Controls;

            // ---- Book of Warding: hold your ground
            if (WardingActive)
            {
                c.Sprint = false;
                c.Jump = false;
            }

            // ---- Cloak of Valkoyev
            if (LostRelicsMod.Worn(e, "valkoyevcloak") && e.OnGround && c.Sneak && c.Jump && now > cloakReadyMs && e.MountedOn == null)
            {
                cloakReadyMs = now + 1200;
                ClientEffects.Launch(4, 500);
                Fx.Burst(capi.World, e.Pos.XYZ, ColorUtil.ToRgba(220, 230, 230, 255), 12);
            }

            // ---- Cloak of Whimsy
            if (LostRelicsMod.Worn(e, "whimsy") && e.MountedOn == null)
            {
                float yaw = e.Pos.Yaw;
                if (!float.IsNaN(lastYaw)) spinAccum += Math.Abs(GameMath.AngleRadDistance(lastYaw, yaw));
                lastYaw = yaw;
                spinAccum *= Math.Pow(0.35, dt); // forget old turning within a couple of seconds
                bool spinning = spinAccum > Math.PI * 1.2; // about a full turn per ~1.5 s
                if (spinning)
                {
                    e.Pos.Motion.Y = Math.Max(e.Pos.Motion.Y, 0.035);
                    fallStartY = double.NaN;
                    if (capi.World.Rand.NextDouble() < 0.3) Fx.Sparkle(capi.World, e.Pos.XYZ, ColorUtil.ToRgba(200, 255, 180, 240), 1, 0.6f);
                }
                else if (!e.OnGround && e.Pos.Motion.Y < 0)
                {
                    if (double.IsNaN(fallStartY)) fallStartY = e.Pos.Y;
                    if (fallStartY - e.Pos.Y > 20) e.Pos.Motion.Y = Math.Max(e.Pos.Motion.Y, -0.06);
                }
                else fallStartY = double.NaN;
            }
            else { lastYaw = float.NaN; spinAccum = 0; fallStartY = double.NaN; }

            // ---- Cape of Dashing
            bool fwd = c.Forward && !c.Backward;
            if (LostRelicsMod.Worn(e, "dashing") && e.MountedOn == null)
            {
                if (fwd && !prevForward)
                {
                    if (now - lastForwardTapMs < 300 && now > dashUntilMs + 400)
                    {
                        dashStart = e.Pos.XYZ;
                        dashDir = Horizontal(e);
                        dashUntilMs = now + 600;
                        lastForwardTapMs = 0;
                        capi.World.PlaySoundAt(new AssetLocation("game:sounds/effect/swoosh"), e, null, true, 16, 0.8f);
                    }
                    else lastForwardTapMs = now;
                }
            }
            prevForward = fwd;
            if (now < dashUntilMs && dashDir != null)
            {
                double gone = Dist2D(e.Pos.XYZ, dashStart);
                if (gone >= 6 || e.CollidedHorizontally) dashUntilMs = 0;
                else
                {
                    e.Pos.Motion.X = dashDir.X * 0.45;
                    e.Pos.Motion.Z = dashDir.Z * 0.45;
                    if (capi.World.Rand.NextDouble() < 0.5) Fx.Sparkle(capi.World, e.Pos.XYZ.Add(0, 1, 0), ColorUtil.ToRgba(200, 255, 240, 200), 1, 0.3f);
                }
            }

            // ---- Book of Bounding
            if (boundPhase > 0)
            {
                if (now > boundSafetyMs) { boundPhase = 0; return; }
                double gone = Dist2D(e.Pos.XYZ, boundStart);
                bool pushForward = gone < boundForward && !e.CollidedHorizontally;
                if (pushForward)
                {
                    e.Pos.Motion.X = boundDir.X * 0.16;
                    e.Pos.Motion.Z = boundDir.Z * 0.16;
                }
                if (boundPhase == 1)
                {
                    double remaining = boundStart.Y + boundUp - e.Pos.Y;
                    if (remaining <= 0 || e.CollidedVertically && e.Pos.Motion.Y <= 0 && !e.OnGround) boundPhase = 2;
                    else e.Pos.Motion.Y = Math.Min(0.5, Math.Max(0.12, remaining * 0.06 + 0.08));
                }
                else if (boundPhase == 2 && e.OnGround)
                {
                    boundPhase = 0;
                    if (boundBounce) ClientEffects.Launch(3);
                    Fx.Burst(capi.World, e.Pos.XYZ, ColorUtil.ToRgba(200, 120, 220, 255), 16);
                }
                if (capi.World.Rand.NextDouble() < 0.4) Fx.Sparkle(capi.World, e.Pos.XYZ, ColorUtil.ToRgba(200, 120, 220, 255), 1, 0.4f);
            }
        }

        public static void StartBound(ICoreClientAPI capi, double up, double forward, bool bounce)
        {
            boundUp = up; boundForward = forward; boundBounce = bounce;
            var e = capi.World.Player?.Entity;
            if (e == null) return;
            boundStart = e.Pos.XYZ;
            boundDir = Horizontal(e);
            boundPhase = 1;
            boundSafetyMs = capi.World.ElapsedMilliseconds + 8000;
        }

        static Vec3d Horizontal(Entity e)
        {
            var v = e.Pos.GetViewVector();
            double len = Math.Sqrt(v.X * v.X + v.Z * v.Z);
            return len < 1e-4 ? new Vec3d(0, 0, 1) : new Vec3d(v.X / len, 0, v.Z / len);
        }

        static double Dist2D(Vec3d a, Vec3d b)
        {
            double dx = a.X - b.X, dz = a.Z - b.Z;
            return Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
