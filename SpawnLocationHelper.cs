using System;
using System.Threading;
using Rage;

namespace ApexCommon
{
    /// <summary>
    /// Bounded, non-destructive nearby street spawn search for LSPDFR callouts.
    /// Original implementation; no external library dependency or entity deletion.
    /// Only call on an RPH game fiber where world queries are permitted.
    /// </summary>
    public static class SpawnLocationHelper
    {
        /// <summary>
        /// Finds a street point within the requested distance envelope.
        /// A failed search returns false and a reason; it never spins indefinitely.
        /// </summary>
        public static bool TryFindStreetSpawn(Vector3 origin, float minDistance, float maxDistance,
            int attempts, out Vector3 location, out string reason)
        {
            location = Vector3.Zero;
            reason = null;
            if (float.IsNaN(origin.X) || float.IsNaN(origin.Y) || float.IsNaN(origin.Z) ||
                float.IsInfinity(origin.X) || float.IsInfinity(origin.Y) || float.IsInfinity(origin.Z))
            {
                reason = "invalid origin";
                return false;
            }
            if (minDistance < 0f || maxDistance <= minDistance ||
                float.IsNaN(minDistance) || float.IsNaN(maxDistance) ||
                float.IsInfinity(minDistance) || float.IsInfinity(maxDistance))
            {
                reason = "invalid distance range";
                return false;
            }

            // Bound expensive world queries independently of plugin-provided settings.
            attempts = Math.Max(1, Math.Min(32, attempts));
            float minSq = minDistance * minDistance;
            float maxSq = maxDistance * maxDistance;
            string lastFailure = "no eligible street point";
            for (int i = 0; i < attempts; i++)
            {
                // Distribute probes across a ring and distance bands, avoiding
                // a single random draw that may land on an inaccessible road.
                double angle = (i * 2.399963229728653) + 0.37;
                float fraction = (i % 5) / 4f;
                float radius = minDistance + (maxDistance - minDistance) * (0.30f + fraction * 0.60f);
                Vector3 candidate = new Vector3(
                    origin.X + (float)Math.Cos(angle) * radius,
                    origin.Y + (float)Math.Sin(angle) * radius,
                    origin.Z);
                Vector3 point;
                try
                {
                    point = World.GetNextPositionOnStreet(candidate);
                }
                catch (ThreadAbortException) { throw; }
                catch (Exception ex)
                {
                    lastFailure = "street lookup threw " + ex.GetType().Name;
                    continue;
                }
                if (point == Vector3.Zero)
                {
                    lastFailure = "street lookup returned zero";
                    continue;
                }
                float distanceSq = Vector3.DistanceSquared(origin, point);
                if (distanceSq < minSq || distanceSq > maxSq)
                {
                    lastFailure = "street point outside distance range";
                    continue;
                }
                location = point;
                reason = "street point found on attempt " + (i + 1);
                return true;
            }

            reason = lastFailure + " after " + attempts + " attempts";
            return false;
        }
    }
}
