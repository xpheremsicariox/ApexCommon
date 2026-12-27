using System;
using System.Threading;
using Rage;
using Rage.Native;

namespace ApexCommon
{
    /// <summary>
    /// Verified RAGE Plugin Hook native &amp; property wrappers for vehicles, sirens, extras, tires, and controls.
    /// Zero FiveM-only hashes or invalid string native lookups.
    /// </summary>
    public static class NativeSafe
    {
        /// <summary>
        /// Safely mutes or unmutes GTA V's built-in siren audio using RPH's verified Vehicle.IsSirenSilent property.
        /// </summary>
        public static void SetVanillaSirenMuted(Vehicle vehicle, bool muted = true)
        {
            if (!SafeExecution.IsValidEntity(vehicle)) return;
            try
            {
                if (vehicle.IsSirenSilent != muted)
                {
                    vehicle.IsSirenSilent = muted;
                }
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception) { }
        }

        /// <summary>
        /// Safely checks whether a vehicle extra (extra_1..extra_12) exists on the model.
        /// </summary>
        public static bool DoesExtraExist(Vehicle vehicle, int extraId)
        {
            if (!SafeExecution.IsValidEntity(vehicle)) return false;
            try
            {
                return NativeFunction.Natives.DOES_EXTRA_EXIST<bool>(vehicle, extraId);
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Safely checks whether a vehicle extra is currently turned on.
        /// </summary>
        public static bool IsExtraTurnedOn(Vehicle vehicle, int extraId)
        {
            if (!SafeExecution.IsValidEntity(vehicle)) return false;
            try
            {
                return NativeFunction.Natives.DOES_EXTRA_EXIST<bool>(vehicle, extraId) &&
                       NativeFunction.Natives.IS_VEHICLE_EXTRA_TURNED_ON<bool>(vehicle, extraId);
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Safely toggles a vehicle extra (extra_1..extra_12) using pure GTA V natives while preserving
        /// engine, body, and fuel tank health values.
        /// </summary>
        public static bool SetExtraNoRepair(Vehicle vehicle, int extraId, bool enabled)
        {
            if (!SafeExecution.IsValidEntity(vehicle)) return false;

            try
            {
                if (!NativeFunction.Natives.DOES_EXTRA_EXIST<bool>(vehicle, extraId)) return false;

                bool currentlyOn = NativeFunction.Natives.IS_VEHICLE_EXTRA_TURNED_ON<bool>(vehicle, extraId);
                if (currentlyOn == enabled) return true;

                float prevEngineHp = vehicle.EngineHealth;
                float prevBodyHp = NativeFunction.Natives.GET_VEHICLE_BODY_HEALTH<float>(vehicle);
                float prevTankHp = NativeFunction.Natives.GET_VEHICLE_PETROL_TANK_HEALTH<float>(vehicle);

                // GTA V SET_VEHICLE_EXTRA: disable = 0 turns extra ON, disable = 1 turns extra OFF
                NativeFunction.Natives.SET_VEHICLE_EXTRA(vehicle, extraId, enabled ? 0 : 1);

                if (vehicle.EngineHealth > prevEngineHp + 1f)
                {
                    vehicle.EngineHealth = prevEngineHp;
                }
                if (NativeFunction.Natives.GET_VEHICLE_BODY_HEALTH<float>(vehicle) > prevBodyHp + 1f)
                {
                    NativeFunction.Natives.SET_VEHICLE_BODY_HEALTH(vehicle, prevBodyHp);
                }
                if (NativeFunction.Natives.GET_VEHICLE_PETROL_TANK_HEALTH<float>(vehicle) > prevTankHp + 1f)
                {
                    NativeFunction.Natives.SET_VEHICLE_PETROL_TANK_HEALTH(vehicle, prevTankHp);
                }

                return true;
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// Safely toggles tire burst immunity (e.g., shielding pursuit convoys from friendly-fire spike strips).
        /// </summary>
        public static void SetTiresCanBurst(Vehicle vehicle, bool canBurst)
        {
            if (!SafeExecution.IsValidEntity(vehicle)) return;
            try
            {
                NativeFunction.Natives.SET_VEHICLE_TYRES_CAN_BURST(vehicle, canBurst);
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception) { }
        }

        /// <summary>
        /// Safely resolves an officer's current or front-seat cruiser without throwing mid-exit animation.
        /// </summary>
        public static Vehicle GetSeatedCruiserSafe(Ped ped, bool allowFrontPassenger = true)
        {
            if (!SafeExecution.IsValidEntity(ped)) return null;
            try
            {
                if (!ped.IsInAnyVehicle(false)) return null;
                Vehicle veh = ped.CurrentVehicle;
                if (!SafeExecution.IsValidEntity(veh)) return null;

                if (veh.Driver == ped) return veh;
                if (allowFrontPassenger && NativeFunction.Natives.GET_PED_IN_VEHICLE_SEAT<Ped>(veh, 0) == ped)
                {
                    return veh;
                }
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception) { }
            return null;
        }

        /// <summary>
        /// Safely blocks a GTA V control action for the current tick.
        /// </summary>
        public static void DisableControlThisFrame(int controlId, int inputGroup = 0)
        {
            try
            {
                NativeFunction.Natives.DISABLE_CONTROL_ACTION(inputGroup, controlId, true);
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception) { }
        }
    }
}
