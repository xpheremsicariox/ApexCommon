using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using Rage;

namespace ApexCommon
{
    public enum PrTrafficResult
    {
        Unavailable, ExistingZone, Requested, Unknown, InvalidPosition
    }

    /// <summary>
    /// Optional PR traffic and partner bridge. PR owns its traffic area and its size/speed.
    /// Never clears or replaces an already active area.
    /// </summary>
    public static class PolicingRedefinedBridge
    {
        private static bool _isAvailable, _probed;
        private static uint _lastProbeMs;
        private static MethodInfo _isActive, _slowAtPosition, _stopAtPosition;
        private static Func<Ped, bool> _isPedPartner, _isPedBackupPed;
        private static int _busy;

        public static bool IsAvailable
        {
            get
            {
                uint now = Game.GameTime;
                if (!_probed || (!_isAvailable && unchecked(now - _lastProbeMs) >= 4000))
                    Initialize();
                return _isAvailable;
            }
        }

        public static void Initialize()
        {
            if (_isAvailable && _isPedPartner != null) return;
            _lastProbeMs = Game.GameTime;
            _probed = true;
            _isActive = _slowAtPosition = _stopAtPosition = null;
            _isPedPartner = _isPedBackupPed = null;
            try
            {
                Assembly pr = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
                    string.Equals(a.GetName().Name, "PolicingRedefined", StringComparison.OrdinalIgnoreCase));
                // Preserve the existing namespace candidate; only exact documented signatures are accepted.
                // A second explicit class-name candidate handles versions exposing TrafficControlAPI.
                Type api = pr?.GetType("PolicingRedefined.API.TrafficAPI", false)
                    ?? pr?.GetType("PolicingRedefined.API.TrafficControlAPI", false);
                if (api != null)
                {
                    _isActive = Bind(api, "IsActive", typeof(bool), Type.EmptyTypes);
                    _slowAtPosition = Bind(api, "SlowAtPosition", typeof(void), new[] { typeof(bool), typeof(Vector3) });
                    _stopAtPosition = Bind(api, "StopAtPosition", typeof(void), new[] { typeof(bool), typeof(Vector3) });
                }

                Type backupApi = pr?.GetType("PolicingRedefined.API.BackupAPI", false);
                MethodInfo partnerMethod = backupApi != null
                    ? Bind(backupApi, "IsPedPartner", typeof(bool), new[] { typeof(Ped) })
                    : null;
                if (partnerMethod != null)
                    _isPedPartner = (Func<Ped, bool>)partnerMethod.CreateDelegate(typeof(Func<Ped, bool>));

                Type pedApi = pr?.GetType("PolicingRedefined.API.PedAPI", false);
                MethodInfo backupPedMethod = pedApi != null
                    ? Bind(pedApi, "IsPedBackupPed", typeof(bool), new[] { typeof(Ped) })
                    : null;
                if (backupPedMethod != null)
                    _isPedBackupPed = (Func<Ped, bool>)backupPedMethod.CreateDelegate(typeof(Func<Ped, bool>));

                _isAvailable = _isActive != null && (_slowAtPosition != null || _stopAtPosition != null);
                SuiteDiagnostics.SetIntegrationStatus("ApexCommon", "Policing Redefined traffic",
                    _isAvailable ? "Exact signatures available; explicit area requests only" : "API unavailable");
                SuiteDiagnostics.SetIntegrationStatus("ApexCommon", "Policing Redefined partner",
                    _isPedPartner != null ? "BackupAPI.IsPedPartner bound" : "API unavailable");
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception ex)
            {
                _isAvailable = false;
                Game.LogTrivial("[ApexCommon] PR bridge probe: " + ex.GetType().Name);
            }
        }

        private static MethodInfo Bind(Type api, string name, Type result, Type[] args)
        {
            MethodInfo method = api.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, args, null);
            return method != null && method.ReturnType == result ? method : null;
        }

        /// <summary>True if Policing Redefined is loaded and reports this ped as a current partner of the player.</summary>
        public static bool IsPedPartner(Ped ped)
        {
            if (!SafeExecution.IsValidEntity(ped)) return false;
            uint now = Game.GameTime;
            if (!_probed || (_isPedPartner == null && unchecked(now - _lastProbeMs) >= 4000))
                Initialize();
            Func<Ped, bool> fn = _isPedPartner;
            if (fn == null) return false;
            try { return fn(ped); }
            catch (ThreadAbortException) { throw; }
            catch { return false; }
        }

        /// <summary>True if Policing Redefined is loaded and manages this ped as a backup officer.</summary>
        public static bool IsPedBackupPed(Ped ped)
        {
            if (!SafeExecution.IsValidEntity(ped)) return false;
            uint now = Game.GameTime;
            if (!_probed || (_isPedBackupPed == null && unchecked(now - _lastProbeMs) >= 4000))
                Initialize();
            Func<Ped, bool> fn = _isPedBackupPed;
            if (fn == null) return false;
            try { return fn(ped); }
            catch (ThreadAbortException) { throw; }
            catch { return false; }
        }

        /// <summary>Legacy custom-radius operation is not expressible in the documented PR API.</summary>
        public static bool TrySlowTraffic(Vector3 position, float radius, float speedMps) { return false; }
        /// <summary>Legacy custom-radius operation is not expressible in the documented PR API.</summary>
        public static bool TryStopTraffic(Vector3 position, float radius) { return false; }

        // Explicit opt-in: caller accepts PR's area defaults, with audio off unless requested.
        public static PrTrafficResult RequestSlowArea(Vector3 position, bool dispatchAudio = false)
        {
            if (!IsAvailable) return PrTrafficResult.Unavailable;
            return RequestArea(_slowAtPosition, position, dispatchAudio);
        }

        public static PrTrafficResult RequestStopArea(Vector3 position, bool dispatchAudio = false)
        {
            if (!IsAvailable) return PrTrafficResult.Unavailable;
            return RequestArea(_stopAtPosition, position, dispatchAudio);
        }

        private static PrTrafficResult RequestArea(MethodInfo method, Vector3 position, bool dispatchAudio)
        {
            if (!Finite(position.X) || !Finite(position.Y) || !Finite(position.Z))
                return PrTrafficResult.InvalidPosition;
            if (method == null || _isActive == null) return PrTrafficResult.Unavailable;
            if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0) return PrTrafficResult.Unknown;
            try
            {
                if ((bool)_isActive.Invoke(null, null)) return PrTrafficResult.ExistingZone;
                method.Invoke(null, new object[] { dispatchAudio, position });
                return PrTrafficResult.Requested;
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception ex)
            {
                _isAvailable = false;
                Game.LogTrivial("[ApexCommon] PR traffic outcome unknown: " + ex.GetType().Name);
                return PrTrafficResult.Unknown;
            }
            finally { Interlocked.Exchange(ref _busy, 0); }
        }

        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
    }
}
