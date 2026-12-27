using System;
using Rage;

namespace ApexCommon
{
    /// <summary>Owns scene resources. Dispose on a game fiber, including cancellation and error paths.</summary>
    public sealed class SceneCleanup : IDisposable
    {
        private readonly PluginLifetime lifetime = new PluginLifetime("ApexCommon.Scene");

        /// <summary>Registers a scene-owned entity for dismissal. Custody and escorted peds are left alone.</summary>
        public T Track<T>(T entity) where T : Entity
        {
            if (entity == null) throw new ArgumentNullException(nameof(entity));
            lifetime.OnDispose(() =>
            {
                if (!SafeExecution.IsValidEntity(entity)) return;
                if (entity is Ped ped)
                {
                    if (!CustodyBridge.CanDismiss(ped)) return;
                    ped.BlockPermanentEvents = false;
                }
                entity.Dismiss();
            });
            return entity;
        }

        /// <summary>Registers an owned blip for deletion, including its route.</summary>
        public Blip TrackBlip(Blip blip)
        {
            if (blip == null) throw new ArgumentNullException(nameof(blip));
            lifetime.OnDispose(() => { if (blip.Exists()) blip.Delete(); });
            return blip;
        }

        /// <summary>Disables a route on a borrowed blip without deleting the blip.</summary>
        public void TrackRoute(Blip blip)
        {
            if (blip == null) throw new ArgumentNullException(nameof(blip));
            lifetime.OnDispose(() => { if (blip.Exists()) blip.DisableRoute(); });
        }

        /// <summary>Adds custom cleanup work. Last registered runs first.</summary>
        public void OnDispose(Action action) => lifetime.OnDispose(action);

        /// <summary>Releases tracked resources once, even if an individual action fails.</summary>
        public void Dispose() => lifetime.Dispose();
    }
}
