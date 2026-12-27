using System;
using System.Collections.Generic;
using System.Threading;
using Rage;

namespace ApexCommon
{
    /// <summary>Tracks cleanup work for a plugin or duty session.</summary>
    public sealed class PluginLifetime : IDisposable
    {
        private readonly object gate = new object();
        private readonly Stack<Action> cleanup = new Stack<Action>();
        private readonly string name;

        /// <summary>Creates an independent lifetime for one session.</summary>
        public PluginLifetime(string name) { this.name = name; }

        /// <summary>True after cleanup begins. Use in a fiber's continuation predicate.</summary>
        public bool IsDisposed => disposed;
        private volatile bool disposed;

        /// <summary>Registers cleanup in reverse acquisition order.</summary>
        public void OnDispose(Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            lock (gate)
            {
                if (!IsDisposed)
                {
                    cleanup.Push(action);
                    return;
                }
            }
            SafeExecution.TryInvoke(name + ".Cleanup", action);
        }

        /// <summary>Runs registered cleanup once, even when an individual action fails.</summary>
        public void Dispose()
        {
            Action[] actions;
            lock (gate)
            {
                if (IsDisposed) return;
                disposed = true;
                actions = cleanup.ToArray();
                cleanup.Clear();
            }

            foreach (Action action in actions)
                SafeExecution.TryInvoke(name + ".Cleanup", action);
        }
    }

    /// <summary>Pauses repeatedly failing work, then permits it to retry.</summary>
    public sealed class TickBackoff
    {
        private readonly string context;
        private readonly uint cooldownMs;
        private uint? pausedAt;
        private int failures;

        /// <summary>Creates a guard for work running on one game fiber.</summary>
        public TickBackoff(string context, uint cooldownMs = 5000)
        {
            this.context = context;
            this.cooldownMs = cooldownMs;
        }

        /// <summary>Runs work when available. Three consecutive failures start the cooldown.</summary>
        public bool TryRun(Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            uint now = Game.GameTime;
            if (pausedAt.HasValue && now - pausedAt.Value < cooldownMs) return false;
            pausedAt = null;
            try
            {
                action();
                failures = 0;
                return true;
            }
            catch (ThreadAbortException) { throw; }
            catch (Exception ex)
            {
                SafeExecution.ReportFailure(context, ex);
                if (++failures >= 3)
                {
                    pausedAt = now;
                    failures = 0;
                }
                return false;
            }
        }
    }
}
