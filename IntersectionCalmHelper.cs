using System;
using System.Collections.Generic;
using Rage;
using Rage.Native;

namespace ApexCommon
{
    /// <summary>
    /// Shared traffic-light &amp; stopped-queue calm helper for the Apex plugin suite.
    /// Prevents GTA V's native IsSirenOn / Stage 3 intersection panic bug where boxed-in NPCs
    /// floor the accelerator into red lights, cross-traffic, or adjacent lanes when an officer
    /// stops or creeps behind them with Stage 3 lights active.
    /// </summary>
    public static class IntersectionCalmHelper
    {
        private static readonly HashSet<uint> CalmedVehicleHandles = new HashSet<uint>();
        private static uint _lastPulseGameTime;
        private static bool _backgroundDaemonRunning;

        private const float MpsToMph = 2.23694f;

        /// <summary>
        /// Global toggle allowing any Apex plugin (ApexTactics, ApexELS32, ApexScene) to enable or disable
        /// automatic Stage 3 red-light anti-panic calming.
        /// </summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>
        /// Maximum officer speed (MPH) under which stopped NPCs ahead are calmed instead of panic-evading.
        /// </summary>
        public static float OfficerLowSpeedThresholdMph { get; set; } = 16.0f;

        /// <summary>
        /// Forward cone length (meters) ahead of the officer's front bumper to hold stopped red-light traffic.
        /// </summary>
        public static float ForwardCalmDistanceMeters { get; set; } = 28.0f;

        /// <summary>
        /// Starts a single shared background daemon in ApexCommon so even if multiple Apex plugins call
        /// EnsureActive(), only ONE fiber ever ticks in GTA V.
        /// </summary>
        public static void EnsureActive()
        {
            if (_backgroundDaemonRunning) return;
            _backgroundDaemonRunning = true;

            PolicingRedefinedBridge.Initialize();

            SafeExecution.RunSafeFiberLoop("ApexCommon.IntersectionCalm", () => _backgroundDaemonRunning, Tick);
            Game.LogTrivial("[ApexCommon] IntersectionCalmHelper active (Stage 3 red-light anti-panic enabled).");
        }

        public static void StopDaemon()
        {
            _backgroundDaemonRunning = false;
            ReleaseAllCalmedVehicles();
        }

        /// <summary>
        /// Can be called manually per tick or run automatically via EnsureActive().
        /// Deduplicates ticks via GameTime so multiple callers never double-execute.
        /// </summary>
        public static void Tick()
        {
            if (!Enabled)
            {
                if (CalmedVehicleHandles.Count > 0) ReleaseAllCalmedVehicles();
                return;
            }

            uint now = Game.GameTime;
            if (now - _lastPulseGameTime < 220) return;
            _lastPulseGameTime = now;

            Ped player = Game.LocalPlayer.Character;
            if (!SafeExecution.IsValidEntity(player))
            {
                ReleaseAllCalmedVehicles();
                return;
            }

            Vehicle playerVeh = NativeSafe.GetSeatedCruiserSafe(player, allowFrontPassenger: false);
            if (!SafeExecution.IsValidEntity(playerVeh) || !playerVeh.HasSiren)
            {
                ReleaseAllCalmedVehicles();
                return;
            }

            bool stage3Active = playerVeh.IsSirenOn || ApexSuiteBus.ActiveElsStage >= 3;
            float playerSpeedMph = playerVeh.Speed * MpsToMph;

            // Only calm queued/stopped cars when Stage 3 / native siren is active at low intersection approach speeds
            if (!stage3Active || playerSpeedMph > OfficerLowSpeedThresholdMph)
            {
                ReleaseAllCalmedVehicles();
                return;
            }

            Vector3 origin = playerVeh.Position;
            Vector3 forward = playerVeh.ForwardVector;
            Vector3 scanCenter = origin + (forward * (ForwardCalmDistanceMeters * 0.5f));
            float scanRadius = Math.Max(14f, ForwardCalmDistanceMeters * 0.65f);

            Vehicle[] nearby = WorldScanCache.GetNearbyVehicles(scanCenter, scanRadius, includePlayerVehicle: false);

            HashSet<uint> stillInsideZone = new HashSet<uint>();

            if (nearby != null)
            {
                foreach (Vehicle civVeh in nearby)
                {
                    if (!SafeExecution.IsValidEntity(civVeh) || civVeh.HasSiren || civVeh.IsSirenOn) continue;

                    Ped driver = civVeh.Driver;
                    if (!SafeExecution.IsValidEntity(driver) || driver.IsPlayer || driver.IsDead) continue;

                    // Verify vehicle is in front of officer and traveling roughly the same lane heading
                    Vector3 toCiv = civVeh.Position - origin;
                    float dist = toCiv.Length();
                    if (dist < 1.5f || dist > ForwardCalmDistanceMeters) continue;

                    toCiv.Normalize();
                    float forwardDot = Vector3.Dot(forward, toCiv);
                    float headingDot = Vector3.Dot(forward, civVeh.ForwardVector);

                    // Must be ahead of bumper (cone) and facing same traffic direction (not cross-traffic)
                    if (forwardDot < 0.45f || headingDot < 0.55f) continue;

                    float civSpeedMph = civVeh.Speed * MpsToMph;
                    bool alreadyCalmed = CalmedVehicleHandles.Contains(civVeh.Handle.Value);

                    // Catch NPCs that are stopped/creeping at the light (< 6.5 mph) before they floor it in panic
                    if (civSpeedMph <= 6.5f || alreadyCalmed)
                    {
                        uint handle = civVeh.Handle.Value;
                        stillInsideZone.Add(handle);
                        CalmedVehicleHandles.Add(handle);

                        // Hold NPC calmly in their lane with brake applied and panic-flee events suppressed
                        if (!PolicingRedefinedBridge.TryStopTraffic(civVeh.Position, 6.0f))
                        {
                            NativeFunction.Natives.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS(driver, true);
                            NativeFunction.Natives.SET_DRIVER_AGGRESSIVENESS(driver, 0.0f);
                            NativeFunction.Natives.SET_DRIVE_TASK_MAX_CRUISE_SPEED(driver, 0.0f);
                            NativeFunction.Natives.TASK_VEHICLE_TEMP_ACTION(driver, civVeh, 27, 450);
                        }
                    }
                }
            }

            // Release any vehicle the officer drove around or left behind
            List<uint> toRelease = new List<uint>();
            foreach (uint handle in CalmedVehicleHandles)
            {
                if (!stillInsideZone.Contains(handle))
                {
                    ReleaseSingleVehicle(handle);
                    toRelease.Add(handle);
                }
            }

            foreach (uint handle in toRelease)
            {
                CalmedVehicleHandles.Remove(handle);
            }
        }

        public static void ReleaseAllCalmedVehicles()
        {
            if (CalmedVehicleHandles.Count == 0) return;

            foreach (uint handle in CalmedVehicleHandles)
            {
                ReleaseSingleVehicle(handle);
            }
            CalmedVehicleHandles.Clear();
        }

        private static void ReleaseSingleVehicle(uint handle)
        {
            SafeExecution.TryInvoke("IntersectionCalm.Release", delegate
            {
                Vehicle veh = World.GetEntityByHandle<Vehicle>(new PoolHandle(handle));
                if (SafeExecution.IsValidEntity(veh) && SafeExecution.IsValidEntity(veh.Driver) && !veh.Driver.IsPlayer)
                {
                    NativeFunction.Natives.SET_BLOCKING_OF_NON_TEMPORARY_EVENTS(veh.Driver, false);
                    NativeFunction.Natives.SET_DRIVER_AGGRESSIVENESS(veh.Driver, 0.5f);
                    NativeFunction.Natives.SET_DRIVE_TASK_MAX_CRUISE_SPEED(veh.Driver, 25.0f);
                }
            });
        }
    }
}
