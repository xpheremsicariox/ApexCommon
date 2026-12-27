using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using Rage;

namespace ApexCommon
{
    /// <summary>Describes what is known about a backup request.</summary>
    public enum BackupRequestStatus
    {
        /// <summary>No supported provider was invoked. The caller may use its own fallback.</summary>
        Unavailable,

        /// <summary>The provider explicitly accepted the request.</summary>
        Accepted,

        /// <summary>The provider returned normally without an acknowledgement.</summary>
        Submitted,

        /// <summary>The provider returned false. The bridge does not issue a second request.</summary>
        Declined,

        /// <summary>The provider threw after invocation and may already have queued units.</summary>
        Unconfirmed
    }

    /// <summary>Routes police and medical backup to Policing Redefined in the current game domain.</summary>
    public static class BackupDispatchBridge
    {
        /// <summary>Requests Code 3 local patrol backup on a game fiber.</summary>
        public static BackupRequestStatus RequestPatrol(Vector3 destination, out string provider)
        {
            return Request(destination, "LocalPatrol", "Patrol backup", out provider);
        }

        /// <summary>Requests Code 3 ambulance backup on a game fiber.</summary>
        public static BackupRequestStatus RequestAmbulance(Vector3 destination, out string provider)
        {
            return Request(destination, "Ambulance", "Medical backup", out provider);
        }

        private static BackupRequestStatus Request(Vector3 destination, string prUnit,
            string integration, out string provider)
        {
            Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
            MethodInfo method = FindPolicingRedefinedRequest(FindAssembly(loaded, "PolicingRedefined"),
                prUnit, destination, out object[] arguments);
            provider = method == null ? null : "Policing Redefined";

            BackupRequestStatus status = method == null
                ? BackupRequestStatus.Unavailable
                : InvokeRequest(method, arguments, provider);

            SuiteDiagnostics.SetIntegrationStatus("ApexCommon", integration,
                provider == null ? status.ToString() : provider + ": " + status);
            SuiteDiagnostics.RecordBackup(integration, provider, status);
            return status;
        }

        private static MethodInfo FindPolicingRedefinedRequest(Assembly assembly, string unit,
            Vector3 destination, out object[] arguments)
        {
            arguments = null;
            if (assembly == null)
                return null;

            try
            {
                Type units = assembly.GetType("PolicingRedefined.API.EBackupUnit");
                Type codes = assembly.GetType("PolicingRedefined.Backup.Entities.EBackupResponseCode");
                Type api = assembly.GetType("PolicingRedefined.API.BackupAPI");
                if (units?.IsEnum != true || codes?.IsEnum != true ||
                    !Enum.IsDefined(units, unit) || !Enum.IsDefined(codes, "Code3"))
                    return null;

                MethodInfo method = api?.GetMethod("RequestBackup", BindingFlags.Public | BindingFlags.Static,
                    null, new[] { units, codes, typeof(Vector3), typeof(bool), typeof(bool), typeof(bool) }, null);
                if (method?.ReturnType != typeof(bool))
                    return null;

                arguments = new[] { Enum.Parse(units, unit), Enum.Parse(codes, "Code3"), (object)destination,
                    true, false, false };
                return method;
            }
            catch (ThreadAbortException)
            {
                throw;
            }
            catch (Exception exception)
            {
                LogError("Policing Redefined lookup", exception);
                return null;
            }
        }

        private static BackupRequestStatus InvokeRequest(MethodInfo method, object[] arguments, string provider)
        {
            try
            {
                object result = method.Invoke(null, arguments);
                if (result is bool accepted)
                    return accepted ? BackupRequestStatus.Accepted : BackupRequestStatus.Declined;

                return BackupRequestStatus.Submitted;
            }
            catch (ThreadAbortException)
            {
                throw;
            }
            catch (Exception exception)
            {
                LogError(provider + " request", exception);
                return BackupRequestStatus.Unconfirmed;
            }
        }

        private static Assembly FindAssembly(Assembly[] loaded, string name)
        {
            return loaded.FirstOrDefault(candidate =>
                string.Equals(candidate.GetName().Name, name, StringComparison.OrdinalIgnoreCase));
        }

        private static void LogError(string operation, Exception exception)
        {
            Game.LogTrivial("[ApexCommon] Backup dispatch " + operation + ": " +
                exception.GetBaseException().Message);
        }
    }
}
