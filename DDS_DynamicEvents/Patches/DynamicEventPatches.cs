using DDS_DynamicEvents.Core;
using HarmonyLib;

namespace DDS_DynamicEvents.Patches
{
    [HarmonyPatch]
    internal static class DynamicEventPatches
    {
        // --- Native GameEvents integration (shows active dynamic events in PhoneEventsUI & EventFestivalHud) ---

        [HarmonyPatch(typeof(GameEvents), nameof(GameEvents.Hidden))]
        [HarmonyPostfix]
        private static void PostfixEventHidden(GameEventDef d, ref bool __result)
        {
            if (d == null || !DynamicEventManager.IsDynamicEventId(d.id)) return;
            var active = DynamicEventManager.ActiveEvent;
            __result = active == null || active.Id != d.id;
        }

        [HarmonyPatch(typeof(GameEvents), nameof(GameEvents.IsActive))]
        [HarmonyPostfix]
        private static void PostfixEventIsActive(GameEventDef d, ref bool __result)
        {
            if (d == null || !DynamicEventManager.IsDynamicEventId(d.id)) return;
            var active = DynamicEventManager.ActiveEvent;
            __result = active != null && active.Id == d.id;
        }

        [HarmonyPatch(typeof(GameEvents), nameof(GameEvents.HoursLeft))]
        [HarmonyPostfix]
        private static void PostfixEventHoursLeft(GameEventDef d, ref float __result)
        {
            if (d == null || !DynamicEventManager.IsDynamicEventId(d.id)) return;
            var active = DynamicEventManager.ActiveEvent;
            __result = (active != null && active.Id == d.id) ? DynamicEventManager.HoursRemaining : 0f;
        }

        // --- Trash Day bonus during Mega Trash Night ---

        [HarmonyPatch(typeof(TrashDay), nameof(TrashDay.Active), MethodType.Getter)]
        [HarmonyPostfix]
        private static void PostfixTrashDayActive(ref bool __result)
        {
            if (!__result && DynamicEventManager.ActiveEvent != null && DynamicEventManager.ActiveEvent.CountsAsTrashDay)
            {
                __result = true;
            }
        }

        // --- Citywide Blackout power outage hook ---

        [HarmonyPatch(typeof(TaxSystem), nameof(TaxSystem.KindBlocked))]
        [HarmonyPostfix]
        private static void PostfixKindBlocked(BillKind k, ref bool __result)
        {
            if (__result) return;
            var active = DynamicEventManager.ActiveEvent;
            if (active != null && active.CausesPowerOutage && (k == BillKind.Power || k == BillKind.DepotPower))
            {
                __result = true;
            }
        }

        // --- Dynamic Weather override ---

        [HarmonyPatch(typeof(HavaDurumu), nameof(HavaDurumu.Tahmin))]
        [HarmonyPostfix]
        private static void PostfixWeatherForecast(int gun, int dilim, ref HavaTuru __result)
        {
            var active = DynamicEventManager.ActiveEvent;
            var tod = TimeOfDay.Instance;
            if (active != null && active.OverrideWeather && tod != null && gun == tod.Day && dilim == HavaDurumu.Dilim(tod.CurrentHour))
            {
                __result = active.Weather;
            }
        }
    }
}
