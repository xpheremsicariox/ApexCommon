using System;

namespace ApexCommon
{
    public static class ApexSuiteBus
    {
        public static int ActiveElsStage { get; set; }
        public static bool IsPursuitActive { get; set; }
        public static bool PlayerHoldsPrimary { get; set; }
        public static bool PitAuthorized { get; set; }
        public static bool SceneTrafficHoldActive { get; set; }
        public static bool CustodyAlertActive { get; set; }
        public static bool IsRadioPttActive { get; set; }
        public static string ActiveVoiceDispatchName { get; set; } = "None";

        public static event Action<int> OnElsStageChanged;
        public static event Action<bool> OnPursuitStateChanged;
        public static event Action<bool> OnRadioPttStateChanged;

        public static void SetElsStage(int stage)
        {
            if (ActiveElsStage == stage) return;
            ActiveElsStage = stage;
            OnElsStageChanged?.Invoke(stage);
        }

        public static void SetPursuitActive(bool active)
        {
            if (IsPursuitActive == active) return;
            IsPursuitActive = active;
            OnPursuitStateChanged?.Invoke(active);
        }

        public static void SetRadioPttActive(bool active)
        {
            if (IsRadioPttActive == active) return;
            IsRadioPttActive = active;
            OnRadioPttStateChanged?.Invoke(active);
        }
    }
}
