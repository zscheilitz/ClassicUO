// SPDX-License-Identifier: BSD-2-Clause

using System;

using ClassicUO.Configuration;
using ClassicUO.Game.Data;

namespace ClassicUO.Game.Managers
{
    /// <summary>
    /// Whether the server has put this session into staff god view, and what the
    /// client unlocks when it has.
    ///
    /// There is deliberately no new packet and no new shard-rule key behind this. The
    /// server already owns World.ClientViewRange over 0xC8, the inbound handler applies
    /// whatever it is told with no clamp, and World.Update evicts entities past it. A
    /// value above Constants.MAX_VIEW_RANGE can only have come from a server that meant
    /// it, so it IS the signal -- a repurposed existing field rather than a new one,
    /// which is what the shard's client-mod rules ask for.
    ///
    /// Gating the zoom on the same field is also the honest gate: zooming out without a
    /// wide push just shows empty ground with nothing standing on it, so the thing that
    /// makes the zoom worth having is exactly the thing that unlocks it.
    /// </summary>
    internal static class GodView
    {
        /// <summary>The stock ceiling, and what the camera goes back to.</summary>
        public const float NormalMaxZoom = 2.5f;

        public const float NormalMinZoom = 0.5f;
        public const float ZoomStep = 0.1f;

        /// <summary>
        /// A coarser step while god view is on. At the stock 0.1 it takes 35 wheel
        /// clicks to cross 0.5x-4.0x; at 0.25 it takes 14, which is the difference
        /// between a usable control and a chore.
        /// </summary>
        public const float GodZoomStep = 0.25f;

        private static bool _active;

        // The shard's own step delays, as ShardRules left them, so god view can put
        // them back rather than guessing at the OSI defaults.
        private static bool _speedSaved;
        private static int _wasWalk, _wasRun, _wasMountWalk, _wasMountRun;

        public static bool Active => _active;

        /// <summary>
        /// Called after the 0xC8 handler assigns World.ClientViewRange.
        /// </summary>
        public static void ApplyViewRange(World world)
        {
            Refresh(world != null && world.ClientViewRange > Constants.MAX_VIEW_RANGE);
        }

        /// <summary>
        /// Also called on logout, so a god session cannot leak its camera limits into
        /// the next character the way a stale profile value would.
        /// </summary>
        public static void Reset()
        {
            Refresh(false);
        }

        /// <summary>
        /// Re-apply the current state, for when the ceiling itself changed under us.
        /// </summary>
        public static void Reapply()
        {
            Refresh(_active);
        }

        /// <summary>
        /// A god crossing a 255-tile view at the walking pace of a townsperson is not
        /// a viewer, so god view shortens the client's own per-tile throttle to match
        /// the server's God.StepDelayMs. The server defers anything faster than its
        /// own figure, so the client must not be the quicker of the two.
        /// </summary>
        private static void ApplySpeed(bool active)
        {
            if (active)
            {
                if (!_speedSaved)
                {
                    _wasWalk = MovementSpeed.STEP_DELAY_WALK;
                    _wasRun = MovementSpeed.STEP_DELAY_RUN;
                    _wasMountWalk = MovementSpeed.STEP_DELAY_MOUNT_WALK;
                    _wasMountRun = MovementSpeed.STEP_DELAY_MOUNT_RUN;
                    _speedSaved = true;
                }

                var run = Math.Max(20, ProfileManager.CurrentProfile?.GodStepDelay ?? Profile.DefaultGodStepDelay);

                MovementSpeed.STEP_DELAY_RUN = run;
                MovementSpeed.STEP_DELAY_MOUNT_RUN = run;
                MovementSpeed.STEP_DELAY_WALK = run * 2;
                MovementSpeed.STEP_DELAY_MOUNT_WALK = run * 2;
            }
            else if (_speedSaved)
            {
                MovementSpeed.STEP_DELAY_WALK = _wasWalk;
                MovementSpeed.STEP_DELAY_RUN = _wasRun;
                MovementSpeed.STEP_DELAY_MOUNT_WALK = _wasMountWalk;
                MovementSpeed.STEP_DELAY_MOUNT_RUN = _wasMountRun;
                _speedSaved = false;
            }
        }

        private static void Refresh(bool active)
        {
            _active = active;

            var camera = Client.Game?.Scene?.Camera;

            if (camera == null)
            {
                return;
            }

            var max = NormalMaxZoom;

            if (active)
            {
                var profile = ProfileManager.CurrentProfile;

                max = Math.Max(NormalMaxZoom, profile?.GodMaxZoom ?? Profile.DefaultGodMaxZoom);
            }

            // SetZoomLimits re-clamps the current Zoom, which is what pulls the camera
            // back inside 2.5x when god mode ends.
            camera.SetZoomLimits(NormalMinZoom, max, active ? GodZoomStep : ZoomStep);

            ApplySpeed(active);
        }
    }
}
