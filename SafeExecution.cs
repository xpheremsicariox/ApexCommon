using System;
using System.Threading;
using System.Collections.Generic;
using Rage;

namespace ApexCommon
{
    /// <summary>
    /// Entity validation and guarded managed execution for Apex plugins.
    /// </summary>
    public static class SafeExecution
    {
        private static readonly object ErrorGate = new object();
        private static readonly Dictionary<string, uint> LastErrorByContext = new Dictionary<string, uint>();

        public static bool IsValidEntity(Entity entity)
        {
            try
            {
                return entity != null && entity.Exists() && entity.IsValid();
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception)
            {
                return false;
            }
        }

        public static void SafeDelete(Entity entity)
        {
            try
            {
                if (entity != null && entity.Exists())
                {
                    entity.IsPersistent = false;
                    entity.Delete();
                }
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception) { }
        }

        public static void TryInvoke(string contextTag, Action action)
        {
            if (action == null) return;
            try
            {
                action();
            }
            catch (ThreadAbortException)
            {
                throw;
            }
            catch (Exception ex)
            {
                ReportFailure(contextTag, ex);
            }
        }

        internal static void ReportFailure(string context, Exception error)
        {
            context = string.IsNullOrWhiteSpace(context) ? "ApexCommon" : context;
            uint now = Game.GameTime;
            lock (ErrorGate)
            {
                if (LastErrorByContext.TryGetValue(context, out uint previous) && now - previous < 3000u)
                    return;
                LastErrorByContext[context] = now;
            }
            SuiteDiagnostics.RecordError(context, error);
            Game.LogTrivial($"[{context}] Prevented non-fatal exception: {error.GetType().Name} - {error.Message}");
        }

        /// <summary>Resolves a current pool handle and validates the resulting entity.</summary>
        public static bool TryResolve<T>(uint handle, out T entity) where T : Entity
        {
            entity = null;
            if (handle == 0) return false;
            try
            {
                var candidate = World.GetEntityByHandle<T>(new PoolHandle(handle));
                if (!IsValidEntity(candidate)) return false;
                entity = candidate;
                return true;
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception) { return false; }
        }

        public static void RunSafeFiberLoop(string pluginName, Func<bool> shouldKeepRunning, Action tickAction)
        {
            GameFiber.StartNew(delegate
            {
                try
                {
                    while (shouldKeepRunning())
                    {
                        GameFiber.Yield();
                        if (!shouldKeepRunning()) break;
                        TryInvoke(pluginName, tickAction);
                    }
                }
                catch (ThreadAbortException)
                {
                    // Clean RPH fiber termination on plugin unload
                }
            }, $"{pluginName}.SafeFiber");
        }
    }
}
