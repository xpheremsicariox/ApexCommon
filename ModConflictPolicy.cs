using System;
using System.Collections.Generic;

namespace ApexCommon
{
    /// <summary>
    /// Shared, game-agnostic interpretation of explicitly configured OpenIV overlaps.
    /// This does not inspect RPF archives, alter gameplay, or infer overrides from ASIs.
    /// </summary>
    public static class ModConflictPolicy
    {
        // bit 0 accuracy, 1 law vehicle, 2 intersections, 3 officer equipment
        public static int Evaluate(bool enabled, bool respectCombat, bool combatInstalled,
            bool respectHandling, bool handlingInstalled,
            bool respectAIHandling, bool aiHandlingInstalled,
            bool respectJunctions, bool junctionsInstalled,
            bool respectLoadouts, bool loadoutsInstalled)
        {
            if (!enabled) return 0;
            int flags = 0;
            if (respectCombat && combatInstalled) flags |= 1;
            if ((respectHandling && handlingInstalled) ||
                (respectAIHandling && aiHandlingInstalled)) flags |= 2;
            if (respectJunctions && junctionsInstalled) flags |= 4;
            if (respectLoadouts && loadoutsInstalled) flags |= 8;
            return flags;
        }
    }

    /// <summary>
    /// Reusable FPS pressure check and per-cycle entity task budget.
    /// One instance per consuming plugin; never shares task slots across plugins.
    /// Caller owns entity validation, task execution and cleanup.
    /// </summary>
    public sealed class FrameTaskBudget
    {
        private readonly HashSet<uint> claimed = new HashSet<uint>();
        private readonly HashSet<uint> touched = new HashSet<uint>();

        public static bool IsUnderPressure(bool enabled, float fps, float threshold)
        {
            return enabled && fps > 1f && fps < threshold;
        }

        public static float PressureMultiplier(bool enabled, float fps, float threshold)
        {
            return IsUnderPressure(enabled, fps, threshold) ? 2f : 1f;
        }

        public void BeginCycle() { claimed.Clear(); }

        public bool TryClaim(uint entityHandle, bool enabled, int maxPerCycle)
        {
            if (!enabled) return true;
            if (entityHandle == 0 || claimed.Contains(entityHandle)) return false;
            if (claimed.Count >= Math.Max(1, maxPerCycle)) return false;
            claimed.Add(entityHandle);
            touched.Add(entityHandle);
            return true;
        }

        public uint[] TakeManagedAndReset()
        {
            uint[] result = new uint[touched.Count];
            touched.CopyTo(result);
            touched.Clear();
            claimed.Clear();
            return result;
        }
    }
}
