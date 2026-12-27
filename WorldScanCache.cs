using System;
using System.Collections.Generic;
using System.Linq;
using Rage;

namespace ApexCommon
{
    /// <summary>
    /// Shared, throttled world entity pool scanner for the Apex LSPDFR suite.
    /// Prevents multiple plugins (ApexTactics, ApexELS32, ApexScene, IntersectionCalmHelper)
    /// from hammering World.GetEntities() independently on the same frame.
    /// </summary>
    public static class WorldScanCache
    {
        // Null means no successful scan. An empty array is a valid cached result.
        private static Vehicle[] _cachedGroundVehicles;
        private static Ped[] _cachedPeds;
        private static Rage.Object[] _cachedProps;

        private static Vector3 _lastVehOrigin;
        private static float _lastVehRadius;
        private static uint _lastVehScanTime;

        private static Vector3 _lastPedOrigin;
        private static float _lastPedRadius;
        private static uint _lastPedScanTime;

        private static Vector3 _lastPropOrigin;
        private static float _lastPropRadius;
        private static uint _lastPropScanTime;

        /// <summary>
        /// Adaptive refresh interval in milliseconds (automatically stretches when FPS drops below 26).
        /// </summary>
        public static uint BaseRefreshIntervalMs { get; set; } = 240;

        public static bool IsUnderFramePressure
        {
            get
            {
                float fps = Game.FrameRate;
                return fps > 1f && fps < 26f;
            }
        }

        private static uint EffectiveIntervalMs => IsUnderFramePressure ? BaseRefreshIntervalMs * 2u : BaseRefreshIntervalMs;

        /// <summary>
        /// Returns nearby ground vehicles within radius of origin, reusing cached results when queried
        /// within the refresh window and spatial coverage envelope.
        /// </summary>
        public static Vehicle[] GetNearbyVehicles(Vector3 origin, float radius, bool includePlayerVehicle = false)
        {
            uint now = Game.GameTime;
            float fetchRadius = Math.Max(radius, 120f);

            bool cacheValid = _cachedGroundVehicles != null &&
                              (now - _lastVehScanTime) < EffectiveIntervalMs &&
                              (Vector3.Distance(origin, _lastVehOrigin) + radius) <= _lastVehRadius;

            Vehicle[] nearby = cacheValid ? _cachedGroundVehicles : Array.Empty<Vehicle>();
            if (!cacheValid)
            {
                SafeExecution.TryInvoke("WorldScanCache.Vehicles", delegate
                {
                    var raw = World.GetEntities(origin, fetchRadius, GetEntitiesFlags.ConsiderGroundVehicles);
                    nearby = raw?.OfType<Vehicle>().ToArray() ?? Array.Empty<Vehicle>();
                    _lastVehScanTime = now;
                    _lastVehOrigin = origin;
                    _lastVehRadius = fetchRadius;
                    _cachedGroundVehicles = nearby;
                });
            }

            Ped player = Game.LocalPlayer.Character;
            Vehicle playerVeh = (!includePlayerVehicle && SafeExecution.IsValidEntity(player)) ? NativeSafe.GetSeatedCruiserSafe(player, allowFrontPassenger: true) : null;
            float radiusSq = radius * radius;

            List<Vehicle> filtered = new List<Vehicle>(nearby.Length);
            for (int i = 0; i < nearby.Length; i++)
            {
                Vehicle v = nearby[i];
                if (!SafeExecution.IsValidEntity(v)) continue;
                if (!includePlayerVehicle && playerVeh != null && v == playerVeh) continue;

                if (Vector3.DistanceSquared(origin, v.Position) <= radiusSq)
                {
                    filtered.Add(v);
                }
            }

            return filtered.ToArray();
        }

        /// <summary>
        /// Convenience filter returning only active emergency/siren-capable cruisers within radius.
        /// </summary>
        public static Vehicle[] GetNearbyEmergencyVehicles(Vector3 origin, float radius, bool includePlayerVehicle = false)
        {
            Vehicle[] all = GetNearbyVehicles(origin, radius, includePlayerVehicle);
            List<Vehicle> cruisers = new List<Vehicle>();

            for (int i = 0; i < all.Length; i++)
            {
                Vehicle v = all[i];
                if (v.HasSiren || v.Model.IsEmergencyVehicle)
                {
                    cruisers.Add(v);
                }
            }

            return cruisers.ToArray();
        }

        /// <summary>
        /// Returns nearby human peds within radius of origin using the shared throttled cache.
        /// </summary>
        public static Ped[] GetNearbyPeds(Vector3 origin, float radius, bool includePlayer = false)
        {
            uint now = Game.GameTime;
            float fetchRadius = Math.Max(radius, 85f);

            bool cacheValid = _cachedPeds != null &&
                              (now - _lastPedScanTime) < EffectiveIntervalMs &&
                              (Vector3.Distance(origin, _lastPedOrigin) + radius) <= _lastPedRadius;

            Ped[] nearby = cacheValid ? _cachedPeds : Array.Empty<Ped>();
            if (!cacheValid)
            {
                SafeExecution.TryInvoke("WorldScanCache.Peds", delegate
                {
                    var raw = World.GetEntities(origin, fetchRadius, GetEntitiesFlags.ConsiderHumanPeds);
                    nearby = raw?.OfType<Ped>().ToArray() ?? Array.Empty<Ped>();
                    _lastPedScanTime = now;
                    _lastPedOrigin = origin;
                    _lastPedRadius = fetchRadius;
                    _cachedPeds = nearby;
                });
            }

            float radiusSq = radius * radius;
            List<Ped> filtered = new List<Ped>(nearby.Length);

            for (int i = 0; i < nearby.Length; i++)
            {
                Ped p = nearby[i];
                if (!SafeExecution.IsValidEntity(p)) continue;
                if (!includePlayer && p.IsPlayer) continue;

                if (Vector3.DistanceSquared(origin, p.Position) <= radiusSq)
                {
                    filtered.Add(p);
                }
            }

            return filtered.ToArray();
        }

        /// <summary>
        /// Returns nearby world objects/props (such as spike strips, cones, barriers) within radius.
        /// </summary>
        public static Rage.Object[] GetNearbyObjects(Vector3 origin, float radius)
        {
            uint now = Game.GameTime;
            float fetchRadius = Math.Max(radius, 40f);

            bool cacheValid = _cachedProps != null &&
                              (now - _lastPropScanTime) < EffectiveIntervalMs &&
                              (Vector3.Distance(origin, _lastPropOrigin) + radius) <= _lastPropRadius;

            Rage.Object[] nearby = cacheValid ? _cachedProps : Array.Empty<Rage.Object>();
            if (!cacheValid)
            {
                SafeExecution.TryInvoke("WorldScanCache.Objects", delegate
                {
                    var raw = World.GetEntities(origin, fetchRadius, GetEntitiesFlags.ConsiderAllObjects);
                    nearby = raw?.OfType<Rage.Object>().ToArray() ?? Array.Empty<Rage.Object>();
                    _lastPropScanTime = now;
                    _lastPropOrigin = origin;
                    _lastPropRadius = fetchRadius;
                    _cachedProps = nearby;
                });
            }

            float radiusSq = radius * radius;
            List<Rage.Object> filtered = new List<Rage.Object>();

            for (int i = 0; i < nearby.Length; i++)
            {
                Rage.Object obj = nearby[i];
                if (!SafeExecution.IsValidEntity(obj)) continue;

                if (Vector3.DistanceSquared(origin, obj.Position) <= radiusSq)
                {
                    filtered.Add(obj);
                }
            }

            return filtered.ToArray();
        }

        public static void Clear()
        {
            _cachedGroundVehicles = null;
            _cachedPeds = null;
            _cachedProps = null;
            _lastVehScanTime = 0;
            _lastPedScanTime = 0;
            _lastPropScanTime = 0;
        }
    }
}
