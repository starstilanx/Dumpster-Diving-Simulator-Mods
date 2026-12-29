using System.Collections.Generic;
using DDS.FirstPerson;
using DDS.Progression;
using DDS.Vehicles;
using DDS_ModFramework.Events;
using DDS_ModFramework.Modifiers;
using HarmonyLib;
using UnityEngine;

namespace DDS_ModFramework.Patches
{
    [HarmonyPatch]
    internal static class GameplayPatches
    {
        // --- Needs & Rummaging ---

        [HarmonyPatch(typeof(PlayerNeeds), nameof(PlayerNeeds.TickAwake))]
        [HarmonyPrefix]
        private static void PrefixTickAwake(ref float hours, float saat)
        {
            hours *= DDSModifiers.GetMultiplier(ModifierKeys.AwakeFatigueRate, 0.2f, 3f);
            if (saat < 6f || saat >= 22f)
            {
                hours *= DDSModifiers.GetMultiplier(ModifierKeys.NightFatigueRate, 0.2f, 3f);
            }
        }

        [HarmonyPatch(typeof(PlayerNeeds), nameof(PlayerNeeds.OnRummagedItem), typeof(float), typeof(float))]
        [HarmonyPrefix]
        private static void PrefixRummagedItem(ref float dirtMult, ref float fatigueMult)
        {
            dirtMult *= DDSModifiers.GetMultiplier(ModifierKeys.RummageDirt, 0.2f, 3f);
            fatigueMult *= DDSModifiers.GetMultiplier(ModifierKeys.RummageFatigue, 0.2f, 3f);
        }

        [HarmonyPatch(typeof(PlayerNeeds), nameof(PlayerNeeds.OnRummagedItem), typeof(float), typeof(float))]
        [HarmonyPostfix]
        private static void PostfixRummagedItem(float dirtMult, float fatigueMult)
        {
            DDSEvents.RaiseItemRummaged(dirtMult, fatigueMult);
        }

        [HarmonyPatch(typeof(PlayerNeeds), nameof(PlayerNeeds.OnWalked))]
        [HarmonyPrefix]
        private static void PrefixWalked(ref float meters)
        {
            float rawMeters = meters;
            if (rawMeters > 0f)
            {
                DDSEvents.RaiseDistanceWalked(rawMeters);
            }

            // Apply carry fatigue modifier when carrying anything heavy or a bag
            bool carrying = (HeavyCarrySystem.Instance != null && HeavyCarrySystem.Instance.Carried != null)
                            || ToteHold.IsHolding
                            || (BagSystem.Instance != null && BagSystem.Instance.Current != null && BagSystem.Instance.Current.Items.Count > 0);
            if (carrying)
            {
                meters *= DDSModifiers.GetMultiplier(ModifierKeys.CarryFatigue, 0.25f, 3f);
            }
        }

        [HarmonyPatch(typeof(PlayerNeeds), nameof(PlayerNeeds.AddFatigue))]
        [HarmonyPrefix]
        private static void PrefixAddFatigue(ref float amount)
        {
            amount *= DDSModifiers.GetMultiplier(ModifierKeys.FatigueRate, 0.2f, 3f);
        }

        [HarmonyPatch(typeof(PlayerNeeds), nameof(PlayerNeeds.AddDirt))]
        [HarmonyPrefix]
        private static void PrefixAddDirt(ref float amount)
        {
            amount *= DDSModifiers.GetMultiplier(ModifierKeys.DirtRate, 0.2f, 3f);
        }

        [HarmonyPatch(typeof(PlayerNeeds), nameof(PlayerNeeds.AddHunger))]
        [HarmonyPrefix]
        private static void PrefixAddHunger(ref float amount)
        {
            amount *= DDSModifiers.GetMultiplier(ModifierKeys.HungerRate, 0.2f, 3f);
        }

        [HarmonyPatch(typeof(PlayerNeeds), nameof(PlayerNeeds.Wound))]
        [HarmonyPrefix]
        private static void PrefixWound(ref float hours)
        {
            hours *= DDSModifiers.GetMultiplier(ModifierKeys.WoundDuration, 0.2f, 3f);
        }

        [HarmonyPatch(typeof(PlayerNeeds), nameof(PlayerNeeds.StartRegen))]
        [HarmonyPrefix]
        private static void PrefixStartRegen(ref float total, ref float hours)
        {
            float mult = DDSModifiers.GetMultiplier(ModifierKeys.RegenDuration, 0.5f, 3f);
            hours *= mult;
            total *= mult;
        }

        [HarmonyPatch(typeof(PlayerNeeds), nameof(PlayerNeeds.ShowerWash))]
        [HarmonyPostfix]
        private static void PostfixShowerWash()
        {
            float bonus = DDSModifiers.GetMultiplier(ModifierKeys.ShowerHeal, 0.5f, 3f) - 1f;
            if (bonus > 0.001f && PlayerNeeds.Dirt > 0f)
            {
                PlayerNeeds.Heal(PlayerNeeds.Dirt * Mathf.Clamp01(bonus * 0.25f));
            }
        }

        // --- Tools & Cleaning ---

        [HarmonyPatch(typeof(DepoGuclenme), nameof(DepoGuclenme.AletKorundu))]
        [HarmonyPostfix]
        private static void PostfixToolPreserved(ref bool __result)
        {
            if (!__result)
            {
                float extra = DDSModifiers.GetChance(ModifierKeys.ToolPreserveChance, 0.75f);
                if (extra > 0f && UnityEngine.Random.value < extra)
                {
                    __result = true;
                }
            }
        }

        [HarmonyPatch(typeof(WorkGloves), nameof(WorkGloves.ConsumeUse))]
        [HarmonyPrefix]
        private static void PrefixGloveConsume(out int __state)
        {
            __state = WorkGloves.UsesLeft;
        }

        [HarmonyPatch(typeof(WorkGloves), nameof(WorkGloves.ConsumeUse))]
        [HarmonyPostfix]
        private static void PostfixGloveConsume(int __state, bool __result)
        {
            if (__result && __state > 1 && WorkGloves.UsesLeft == __state - 1)
            {
                float chance = DDSModifiers.GetChance(ModifierKeys.GlovePreserveChance, 0.75f);
                if (chance > 0f && UnityEngine.Random.value < chance)
                {
                    WorkGloves.ApplySave(WorkGloves.Stock, __state);
                }
            }
        }

        [HarmonyPatch(typeof(CleaningCloth), nameof(CleaningCloth.Consume))]
        [HarmonyPrefix]
        private static bool PrefixClothConsume(ref bool __result)
        {
            DDSEvents.RaiseVehicleCleaned();
            float chance = DDSModifiers.GetChance(ModifierKeys.ClothPreserveChance, 0.75f);
            if (chance > 0f && UnityEngine.Random.value < chance)
            {
                __result = true;
                return false; // Preserved the cloth!
            }
            return true;
        }

        // --- Loot Luck ---

        [HarmonyPatch(typeof(LootLuck), nameof(LootLuck.Apply))]
        [HarmonyPrefix]
        private static void PrefixLootLuck()
        {
            int azOffset = Mathf.RoundToInt(DDSModifiers.GetOffset(ModifierKeys.UncommonPityOffset, 0f, 2f));
            int nadirOffset = Mathf.RoundToInt(DDSModifiers.GetOffset(ModifierKeys.RarePityOffset, 0f, 4f));
            if (azOffset > 0 || nadirOffset > 0)
            {
                int dryAz = LootLuck.DryAz;
                int dryNadir = LootLuck.DryNadir;
                bool bumped = false;
                if (azOffset > 0 && dryAz >= LootLuck.AzPity - azOffset && dryAz < LootLuck.AzPity)
                {
                    dryAz = LootLuck.AzPity;
                    bumped = true;
                }
                if (nadirOffset > 0 && dryNadir >= LootLuck.NadirPity - nadirOffset && dryNadir < LootLuck.NadirPity)
                {
                    dryNadir = LootLuck.NadirPity;
                    bumped = true;
                }
                if (bumped)
                {
                    LootLuck.ApplySave(LootLuck.FirstGiftDone, dryAz, dryNadir);
                }
            }
        }

        // --- Scrap & Economy ---

        [HarmonyPatch(typeof(ScrapMarket), nameof(ScrapMarket.TodayPrice))]
        [HarmonyPostfix]
        private static void PostfixScrapTodayPrice(ScrapMaterial m, ref float __result)
        {
            __result *= DDSModifiers.GetMultiplier(ModifierKeys.ScrapPrice, 0.5f, 3f);
            if (ScrapMarket.AdviceFor(m, ScrapMarket.Today) == ScrapMarket.Advice.Sell)
            {
                __result *= DDSModifiers.GetMultiplier(ModifierKeys.ScrapSellDayBonus, 0.5f, 3f);
            }
        }

        [HarmonyPatch(typeof(ScrapMarket), nameof(ScrapMarket.BlendedTodayPrice))]
        [HarmonyPostfix]
        private static void PostfixBlendedScrapPrice(ref float __result)
        {
            __result *= DDSModifiers.GetMultiplier(ModifierKeys.BlendedScrapPrice, 0.5f, 3f);
        }

        [HarmonyPatch(typeof(PlayerStats), nameof(PlayerStats.NoteIncome))]
        [HarmonyPostfix]
        private static void PostfixNoteIncome(string ledgerTitle, int amount)
        {
            if (amount > 0)
            {
                DDSEvents.RaiseIncomeEarned(ledgerTitle ?? "", amount);
            }
        }

        [HarmonyPatch(typeof(EvGuclenme), nameof(EvGuclenme.FaturaCarpani), MethodType.Getter)]
        [HarmonyPostfix]
        private static void PostfixUtilityBill(ref float __result)
        {
            __result *= DDSModifiers.GetMultiplier(ModifierKeys.UtilityBill, 0.4f, 2f);
        }

        // --- Vehicles ---

        private static readonly System.Reflection.FieldInfo _fuelLitersField = AccessTools.Field(typeof(VehicleFuelTank), "_liters");
        private static readonly System.Reflection.FieldInfo _fuelCarField = AccessTools.Field(typeof(VehicleFuelTank), "_car");
        private static float _drivenBuffer;

        [HarmonyPatch(typeof(VehicleFuelTank), "Update")]
        [HarmonyPrefix]
        private static void PrefixFuelUpdate(VehicleFuelTank __instance, out float __state)
        {
            __state = __instance.Liters;
        }

        [HarmonyPatch(typeof(VehicleFuelTank), "Update")]
        [HarmonyPostfix]
        private static void PostfixFuelUpdate(VehicleFuelTank __instance, float __state)
        {
            float burned = __state - __instance.Liters;
            if (burned > 0f && _fuelLitersField != null)
            {
                float mult = DDSModifiers.GetMultiplier(ModifierKeys.FuelBurn, 0.25f, 3f);
                var car = _fuelCarField?.GetValue(__instance) as Ezereal.EzerealCarController;
                float speedKmh = (car != null && car.vehicleRB != null) ? car.vehicleRB.linearVelocity.magnitude * 3.6f : 0f;

                if (speedKmh < 1.5f)
                {
                    mult *= DDSModifiers.GetMultiplier(ModifierKeys.IdleFuelBurn, 0.25f, 3f);
                }
                else
                {
                    _drivenBuffer += (speedKmh / 3.6f) * Time.deltaTime;
                    if (_drivenBuffer >= 250f)
                    {
                        DDSEvents.RaiseDistanceDriven(_drivenBuffer);
                        _drivenBuffer = 0f;
                    }
                }

                if (!Mathf.Approximately(mult, 1f))
                {
                    float adjustedBurn = burned * mult;
                    float newLiters = Mathf.Clamp(__state - adjustedBurn, 0f, __instance.Capacity);
                    _fuelLitersField.SetValue(__instance, newLiters);
                }
            }
        }

        [HarmonyPatch(typeof(VehicleDamage), nameof(VehicleDamage.SetDamage))]
        [HarmonyPrefix]
        private static void PrefixVehicleDamage(VehicleDamage __instance, ref float value)
        {
            if (value > __instance.Damage)
            {
                float delta = value - __instance.Damage;
                float mult = DDSModifiers.GetMultiplier(ModifierKeys.VehicleDamage, 0.2f, 3f);
                value = __instance.Damage + delta * mult;
            }
        }

        // --- Reputation & Odd Jobs ---

        [HarmonyPatch(typeof(Reputation), nameof(Reputation.Add))]
        [HarmonyPrefix]
        private static void PrefixReputationAdd(ref int amount)
        {
            if (amount > 0)
            {
                float mult = DDSModifiers.GetMultiplier(ModifierKeys.ReputationGain, 0.5f, 3f);
                amount = Mathf.Max(1, Mathf.RoundToInt(amount * mult));
            }
        }

        [HarmonyPatch(typeof(Reputation), nameof(Reputation.Add))]
        [HarmonyPostfix]
        private static void PostfixReputationAdd(int amount, string reason)
        {
            if (amount > 0)
            {
                DDSEvents.RaiseReputationGained(amount, reason ?? "");
            }
        }

        [HarmonyPatch(typeof(Reputation), nameof(Reputation.Maas))]
        [HarmonyPostfix]
        private static void PostfixJobWage(ref int __result)
        {
            if (__result > 0)
            {
                float mult = DDSModifiers.GetMultiplier(ModifierKeys.JobPay, 0.5f, 3f);
                __result = Mathf.Max(1, Mathf.RoundToInt(__result * mult));
            }
        }

        // --- Movement Speed (applied cleanly via FirstPersonController) ---

        [HarmonyPatch(typeof(FirstPersonController), "Update")]
        [HarmonyPrefix]
        private static void PrefixFpcUpdate(FirstPersonController __instance)
        {
            float mult = __instance.IsSprinting
                ? DDSModifiers.GetMultiplier(ModifierKeys.SprintSpeed, 0.5f, 2f)
                : (__instance.IsCrouching
                    ? DDSModifiers.GetMultiplier(ModifierKeys.CrouchSpeed, 0.5f, 2f)
                    : DDSModifiers.GetMultiplier(ModifierKeys.WalkSpeed, 0.5f, 2f));

            // Keep base gear scale intact if sneakers or other gear modify it; apply subtle delta smoothly
            float baseGear = Sneakers.Owned ? 1.12f : 1f;
            FirstPersonController.GearSpeedScale = baseGear * mult;
        }
    }
}
