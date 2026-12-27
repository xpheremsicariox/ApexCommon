using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Rage;
using Rage.Native;

namespace ApexCommon
{
    /// <summary>
    /// Reusable HUD coordinate controller supporting 6 screen presets and live Arrow-Key nudging.
    /// </summary>
    public sealed class HudPlacementState
    {
        public string Name { get; }
        public float X { get; set; }
        public float Y { get; set; }
        public bool IsEditMode { get; set; }
        public int PresetIndex { get; private set; }

        private uint? _lastLayoutCheck;
        private bool _sharedPositionApplied;
        private float _sharedX, _sharedY, _localX, _localY;

        private static readonly float[,] ScreenPresets = new float[,]
        {
            { 0.015f, 0.765f }, // #1 Above Minimap
            { 0.825f, 0.815f }, // #2 Bottom Right (SirenBox default)
            { 0.825f, 0.035f }, // #3 Top Right
            { 0.425f, 0.025f }, // #4 Top Center
            { 0.165f, 0.915f }, // #5 Right of Minimap
            { 0.165f, 0.845f }  // #6 BLR / GrammarPolice Safe Zone (Clears bottom status & PLD)
        };

        public HudPlacementState(string name, float initialX, float initialY)
        {
            Name = name ?? "HUD";
            X = Clamp(initialX, 0.005f, 0.90f);
            Y = Clamp(initialY, 0.005f, 0.95f);
        }

        public void CyclePreset()
        {
            PresetIndex = (PresetIndex + 1) % 6;
            X = ScreenPresets[PresetIndex, 0];
            Y = ScreenPresets[PresetIndex, 1];
        }

        public bool ProcessPlacementInput(
            Keys editModifier,
            Keys toggleEditKey,
            Keys presetModifier,
            Keys cyclePresetKey,
            Action<float, float> onSave = null)
        {
            if (!IsEditMode) CheckSharedLayout();

            if (InputHelper.IsKeyComboJustPressed(Name + "_Preset", presetModifier, cyclePresetKey, 260))
            {
                CyclePreset();
                SaveLocalPosition(onSave);
                NotificationHelper.DisplayStatus(Name, $"~g~HUD Preset #{PresetIndex + 1} Saved ({X:0.000}, {Y:0.000})");
                return true;
            }

            if (InputHelper.IsKeyComboJustPressed(Name + "_EditToggle", editModifier, toggleEditKey, 280))
            {
                IsEditMode = !IsEditMode;
                if (!IsEditMode)
                {
                    SaveLocalPosition(onSave);
                    NotificationHelper.DisplayStatus(Name, $"~g~HUD Position Saved ({X:0.000}, {Y:0.000})");
                }
                else
                {
                    NotificationHelper.DisplayStatus(Name, "~y~HUD EDIT MODE: Arrow Keys to move, Enter to save");
                }
                return true;
            }

            if (!IsEditMode) return false;

            NativeSafe.DisableControlThisFrame(27);
            NativeSafe.DisableControlThisFrame(172);
            NativeSafe.DisableControlThisFrame(173);
            NativeSafe.DisableControlThisFrame(174);
            NativeSafe.DisableControlThisFrame(175);

            float step = Game.IsKeyDownRightNow(Keys.LShiftKey) ? 0.012f : 0.004f;
            if (InputHelper.IsKeyComboJustPressed(Name + "_Left", Keys.None, Keys.Left, 75))
                X = Clamp(X - step, 0.005f, 0.90f);
            if (InputHelper.IsKeyComboJustPressed(Name + "_Right", Keys.None, Keys.Right, 75))
                X = Clamp(X + step, 0.005f, 0.90f);
            if (InputHelper.IsKeyComboJustPressed(Name + "_Up", Keys.None, Keys.Up, 75))
                Y = Clamp(Y - step, 0.005f, 0.95f);
            if (InputHelper.IsKeyComboJustPressed(Name + "_Down", Keys.None, Keys.Down, 75))
                Y = Clamp(Y + step, 0.005f, 0.95f);

            if (InputHelper.IsKeyComboJustPressed(Name + "_SaveEnter", Keys.None, Keys.Enter, 240))
            {
                IsEditMode = false;
                SaveLocalPosition(onSave);
                NotificationHelper.DisplayStatus(Name, $"~g~HUD Position Saved ({X:0.000}, {Y:0.000})");
            }

            return true;
        }

        private void SaveLocalPosition(Action<float, float> onSave)
        {
            if (_sharedPositionApplied)
            {
                _localX = X;
                _localY = Y;
            }
            onSave?.Invoke(X, Y);
        }

        private void CheckSharedLayout()
        {
            uint now = Game.GameTime;
            if (_lastLayoutCheck.HasValue && now - _lastLayoutCheck.Value < 1000u) return;
            _lastLayoutCheck = now;

            if (SharedHudLayout.TryGet(Name, out float x, out float y))
            {
                if (!_sharedPositionApplied)
                {
                    _localX = X;
                    _localY = Y;
                }
                if (!_sharedPositionApplied || x != _sharedX || y != _sharedY)
                {
                    _sharedPositionApplied = true;
                    _sharedX = x;
                    _sharedY = y;
                    X = Clamp(x, 0.005f, 0.90f);
                    Y = Clamp(y, 0.005f, 0.95f);
                }
            }
            else if (_sharedPositionApplied)
            {
                _sharedPositionApplied = false;
                X = _localX;
                Y = _localY;
            }
            SuiteDiagnostics.Publish("HUD position", Name, FormattableString.Invariant($"{X:0.000}, {Y:0.000}"));
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }

    /// <summary>
    /// Centralized zero-dependency RPH Script-Fiber HUD dispatcher and dark-glass tactical UI renderer.
    /// Executes DRAW_RECT and text natives on a dedicated per-tick GameFiber so RPH never rejects native UI calls.
    /// </summary>
    public static class ApexHudRenderer
    {
        private static readonly Dictionary<string, Action> RegisteredLayers = new Dictionary<string, Action>(StringComparer.OrdinalIgnoreCase);
        private static readonly object LayerLock = new object();
        private static int _activeFiberSession;
        private static bool _renderFiberRunning;

        public static void RegisterLayer(string layerId, Action renderCallback)
        {
            if (string.IsNullOrWhiteSpace(layerId) || renderCallback == null) return;

            lock (LayerLock)
            {
                RegisteredLayers[layerId] = renderCallback;
                var assembly = renderCallback.Method.DeclaringType?.Assembly;
                SuiteDiagnostics.Publish("HUD layer", layerId, $"Registered | {assembly?.GetName().Name} {assembly?.GetName().Version}");
                if (!_renderFiberRunning)
                {
                    _renderFiberRunning = true;
                    int sessionToken = Interlocked.Increment(ref _activeFiberSession);
                    GameFiber.StartNew(() => RenderFiberLoop(sessionToken), "ApexCommon.HudRenderFiber");
                }
            }
        }

        public static void UnregisterLayer(string layerId)
        {
            if (string.IsNullOrWhiteSpace(layerId)) return;

            lock (LayerLock)
            {
                if (RegisteredLayers.Remove(layerId)) SuiteDiagnostics.Publish("HUD layer", layerId, "Unregistered");
                if (RegisteredLayers.Count == 0)
                {
                    _renderFiberRunning = false;
                    Interlocked.Increment(ref _activeFiberSession);
                }
            }
        }

        private static void RenderFiberLoop(int mySession)
        {
            try
            {
                while (true)
                {
                    GameFiber.Yield();

                    Action[] snapshot;
                    lock (LayerLock)
                    {
                        if (!_renderFiberRunning || mySession != _activeFiberSession || RegisteredLayers.Count == 0)
                        {
                            if (mySession == _activeFiberSession)
                            {
                                _renderFiberRunning = false;
                            }
                            return;
                        }
                        snapshot = new Action[RegisteredLayers.Count];
                        RegisteredLayers.Values.CopyTo(snapshot, 0);
                    }

                    for (int i = 0; i < snapshot.Length; i++)
                    {
                        SafeExecution.TryInvoke("ApexHudRenderer", snapshot[i]);
                    }
                }
            }
            catch (ThreadAbortException)
            {
                lock (LayerLock)
                {
                    if (mySession == _activeFiberSession)
                    {
                        _renderFiberRunning = false;
                    }
                }
            }
        }

        public static void DrawRectTopLeft(float x, float y, float width, float height, int r, int g, int b, int a = 210)
        {
            NativeFunction.Natives.DRAW_RECT(x + (width * 0.5f), y + (height * 0.5f), width, height, r, g, b, a);
        }

        public static void DrawRectTopLeft(float x, float y, float width, float height, Color color)
        {
            DrawRectTopLeft(x, y, width, height, color.R, color.G, color.B, color.A);
        }

        public static void DrawText(string text, float x, float y, float scale = 0.30f, int r = 240, int g = 245, int b = 255, int a = 245, int font = 4)
        {
            NativeFunction.Natives.SET_TEXT_FONT(font);
            NativeFunction.Natives.SET_TEXT_SCALE(scale, scale);
            NativeFunction.Natives.SET_TEXT_COLOUR(r, g, b, a);
            NativeFunction.Natives.SET_TEXT_OUTLINE();
            NativeFunction.Natives.BEGIN_TEXT_COMMAND_DISPLAY_TEXT("STRING");
            NativeFunction.Natives.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME(text ?? string.Empty);
            NativeFunction.Natives.END_TEXT_COMMAND_DISPLAY_TEXT(x, y);
        }

        public static void DrawTacticalCard(float x, float y, float width, float height, string headerTitle = null, int accentR = 40, int accentG = 150, int accentB = 255)
        {
            DrawRectTopLeft(x, y, width, height, 12, 16, 24, 215);
            DrawRectTopLeft(x, y, width, 0.004f, accentR, accentG, accentB, 240);

            if (!string.IsNullOrEmpty(headerTitle))
            {
                DrawText(headerTitle, x + 0.006f, y + 0.005f, 0.26f, 185, 218, 255);
            }
        }

        public static void DrawStatusBadge(float x, float y, float width, string text, int textR, int textG, int textB, bool highlightBorder = false)
        {
            DrawRectTopLeft(x, y, width, 0.028f, 12, 16, 22, 188);
            if (highlightBorder)
            {
                DrawRectTopLeft(x, y, 0.003f, 0.028f, textR, textG, textB, 245);
            }
            DrawText(text, x + 0.006f, y + 0.002f, 0.33f, textR, textG, textB);
        }

        public static void DrawStatusPill(float x, float y, float width, float height, string label, bool active, int activeR, int activeG, int activeB, float textScale = 0.22f)
        {
            DrawRectTopLeft(x, y, width, height, active ? activeR : 32, active ? activeG : 38, active ? activeB : 48, active ? 228 : 165);
            DrawText(
                label,
                x + 0.005f,
                y + 0.0015f,
                textScale,
                active ? 15 : 165,
                active ? 18 : 175,
                active ? 24 : 190
            );
        }
    }
}
