using Rage;

namespace ApexCommon
{
    /// <summary>On-foot checks in meters. Call from a game fiber.</summary>
    public static class SmartInteraction
    {
        /// <summary>Uses vehicle bounds, a seated person's side window, or direct pedestrian distance.</summary>
        public static bool InRange(Ped player, Entity target, float meters)
        {
            if (!(meters > 0) || float.IsInfinity(meters) ||
                !SafeExecution.IsValidEntity(player) || !SafeExecution.IsValidEntity(target) ||
                player.IsDead || player.IsInAnyVehicle(false)) return false;

            Vector3 position = player.Position;
            if (Vector3.DistanceSquared(position, target.Position) <= meters * meters) return true;

            var occupant = target as Ped;
            Vehicle car = target as Vehicle ?? occupant?.CurrentVehicle;
            if (!SafeExecution.IsValidEntity(car)) return false;

            Vector3 local = car.GetPositionOffset(position);
            car.Model.GetDimensions(out Vector3 min, out Vector3 max);
            Vector3 contact;
            if (occupant == null)
                contact = Vector3.Clamp(local, min, max);
            else
            {
                Vector3 seat = car.GetPositionOffset(occupant.Position);
                contact = new Vector3(seat.X < 0 ? min.X : max.X, seat.Y, seat.Z);
            }
            return Vector3.DistanceSquared(local, contact) <= meters * meters;
        }
    }
}
