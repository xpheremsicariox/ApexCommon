// Only the game-facing APIs used by the portable scene checks.
using System;
using System.Collections.Generic;
using System.Windows.Forms;

#if !NETFRAMEWORK
namespace System.Windows.Forms
{
    public enum Keys
    {
        None, E, G, Back, Escape, PageUp, PageDown, D0, NumPad0,
        Menu, LMenu, RMenu, ShiftKey, LShiftKey, RShiftKey, ControlKey, LControlKey, RControlKey
    }
}
namespace ApexCommon
{
    internal static class FriendlyKeys
    {
        public static string GetName(Keys key) => key.ToString();
        public static bool TryParseName(string name, out Keys key) => Enum.TryParse(name, out key);
    }
}
#endif
namespace ApexCommon
{
    public static class VoiceDispatchBridge
    {
        public static bool Transmitting;
        public static bool UpdatePttState() => Transmitting;
    }
}
namespace Rage
{
    public struct Vector3
    {
        public float X, Y, Z;
        public Vector3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static float DistanceSquared(Vector3 a, Vector3 b) =>
            Square(a.X - b.X) + Square(a.Y - b.Y) + Square(a.Z - b.Z);
        private static float Square(float n) => n * n;
        public static Vector3 Clamp(Vector3 v, Vector3 min, Vector3 max) => new Vector3(
            Math.Max(min.X, Math.Min(max.X, v.X)), Math.Max(min.Y, Math.Min(max.Y, v.Y)),
            Math.Max(min.Z, Math.Min(max.Z, v.Z)));
    }

    public class Entity
    {
        public Vector3 Position;
        public bool IsPersistent, Deleted, Dismissed;
        public bool Exists() => !Deleted;
        public bool IsValid() => !Deleted;
        public void Delete() => Deleted = true;
        public void Dismiss() => Dismissed = true;
    }

    public class Ped : Entity
    {
        public bool IsDead, BlockPermanentEvents, Arrested, Grabbed;
        public Vehicle CurrentVehicle;
        public bool IsInAnyVehicle(bool entering) => CurrentVehicle != null;
    }

    public class Vehicle : Entity
    {
        public Model Model = new Model();
        public Vector3 GetPositionOffset(Vector3 point) =>
            new Vector3(Position.Y - point.Y, point.X - Position.X, point.Z - Position.Z);
    }

    public class Model
    {
        public void GetDimensions(out Vector3 min, out Vector3 max)
        {
            min = new Vector3(-1f, -2.5f, -0.5f);
            max = new Vector3(1f, 2f, 1f);
        }
    }

    public class Blip : Entity
    {
        public bool Route = true;
        public void DisableRoute() => Route = false;
    }

    public static class Game
    {
        public static uint GameTime, FrameCount;
        public static bool Pad;
        public static Keys Key;
        public static HashSet<int> Buttons = new HashSet<int>();
        public static string Help;
        public static bool IsKeyDownRightNow(Keys key) => Key == key;
        public static void DisplayHelp(string text, int duration) => Help = text;
        public static void LogTrivial(string text) { }
    }

    public class PoolHandle { public PoolHandle(uint n) { } }
    public static class World { public static T GetEntityByHandle<T>(PoolHandle h) where T : Entity => null; }
    public static class GameFiber
    {
        public static void StartNew(Action action, string name) { }
        public static void Yield() { }
    }
}

namespace Rage.Native
{
    public static class NativeFunction
    {
        public static class Natives
        {
            public static bool IS_USING_KEYBOARD_AND_MOUSE<T>(int group) => !Game.Pad;
            public static bool IS_CONTROL_PRESSED<T>(int group, int button) => Game.Buttons.Contains(button);
            public static bool IS_DISABLED_CONTROL_PRESSED<T>(int group, int button) => false;
            public static float GET_CONTROL_NORMAL<T>(int group, int button) => 0;
            public static float GET_DISABLED_CONTROL_NORMAL<T>(int group, int button) => 0;
        }
    }
}
