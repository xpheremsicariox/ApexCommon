using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using Rage;

namespace ApexCommon
{
    /// <summary>Reads custody and escort state without loading optional plugin assemblies.</summary>
    public static class CustodyBridge
    {
        private static readonly Probe Lspdfr = new Probe("LSPD First Response", "LSPD_First_Response.Mod.API.Functions", "IsPedArrested");
        private static readonly Probe PrArrest = new Probe("PolicingRedefined", "PolicingRedefined.API.PedAPI", "IsPedArrested");
        private static readonly Probe PrEscort = new Probe("PolicingRedefined", "PolicingRedefined.API.PedAPI", "IsPedGrabbed");

        /// <summary>True if LSPDFR or Policing Redefined reports an arrest.</summary>
        public static bool IsArrested(Ped ped) =>
            SafeExecution.IsValidEntity(ped) && (Lspdfr.Read(ped) == true || PrArrest.Read(ped) == true);

        /// <summary>True if Policing Redefined reports an escort.</summary>
        public static bool IsEscorted(Ped ped) =>
            SafeExecution.IsValidEntity(ped) && PrEscort.Read(ped) == true;

        // On cleanup, leave the ped alone if a loaded provider failed to answer.
        internal static bool CanDismiss(Ped ped) =>
            Lspdfr.Read(ped) == false && PrArrest.Read(ped) == false && PrEscort.Read(ped) == false;

        private sealed class Probe
        {
            private readonly string assembly, type, method;
            private Func<Ped, bool> read;
            private uint? lastProbe;
            private bool failed;

            internal Probe(string assembly, string type, string method)
            {
                this.assembly = assembly;
                this.type = type;
                this.method = method;
            }

            internal bool? Read(Ped ped)
            {
                uint now = Game.GameTime;
                try
                {
                    if (read == null)
                    {
                        if (lastProbe.HasValue && unchecked(now - lastProbe.Value) < 5000)
                            return failed ? (bool?)null : false;
                        lastProbe = now;
                        var loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
                            string.Equals(a.GetName().Name, assembly, StringComparison.OrdinalIgnoreCase));
                        failed = false;
                        if (loaded == null) return false;
                        var info = loaded.GetType(type)?.GetMethod(method, BindingFlags.Public | BindingFlags.Static,
                            null, new[] { typeof(Ped) }, null);
                        if (info?.ReturnType != typeof(bool)) return false;
                        read = (Func<Ped, bool>)info.CreateDelegate(typeof(Func<Ped, bool>));
                    }
                    return read(ped);
                }
                catch (ThreadAbortException) { throw; }
                catch (Exception ex)
                {
                    read = null;
                    failed = true;
                    lastProbe = now;
                    SafeExecution.ReportFailure(assembly + "." + method, ex);
                    return null;
                }
            }
        }
    }
}
