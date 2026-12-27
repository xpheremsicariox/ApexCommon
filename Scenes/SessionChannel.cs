using System;
using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Threading;

namespace ApexCommon
{
    // RPH plugins can run in different AppDomains. Named memory is shared only
    // for this GTA process and disappears when its last handle closes.
    internal sealed class SessionChannel
    {
        private readonly Mutex gate;
        private readonly MemoryMappedFile memory;
        internal readonly MemoryMappedViewAccessor View;

        internal SessionChannel(string feature, int capacity)
        {
            string name;
            using (var process = Process.GetCurrentProcess())
                name = @"Local\ApexCommon.v1." + process.Id + "." + feature;
#if NET8_0_OR_GREATER
            if (OperatingSystem.IsWindows())
#else
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
#endif
            {
                gate = new Mutex(false, name + ".Lock");
                memory = MemoryMappedFile.CreateOrOpen(name, capacity);
            }
            else
            {
                // The portable test runner has a single application domain.
                gate = new Mutex(false);
                memory = MemoryMappedFile.CreateNew(null, capacity);
            }
            View = memory.CreateViewAccessor(0, capacity);
        }

        // Never run plugin code or yield a fiber while the mutex is held.
        internal bool Enter(int timeoutMs)
        {
            try { return gate.WaitOne(timeoutMs); }
            catch (AbandonedMutexException) { return true; }
        }

        internal void Exit() => gate.ReleaseMutex();
    }
}
