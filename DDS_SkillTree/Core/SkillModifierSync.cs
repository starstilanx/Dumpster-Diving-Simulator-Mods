using DDS_ModFramework.Modifiers;

namespace DDS_SkillTree.Core
{
    /// <summary>
    /// Computes aggregate minor bonuses from all unlocked skill nodes and pushes them cleanly
    /// into DDS_ModFramework's composable modifier pipeline under a single source ID.
    /// </summary>
    public static class SkillModifierSync
    {
        private const string SourceId = "DDS_SkillTree";

        public static void SyncAll()
        {
            DDSModifiers.ClearSource(SourceId);

            // --- 1. Scavenging ---
            float rummageFatigue = 1f;
            float rummageDirt = 1f;
            float glovePreserve = 0f;
            float toolPreserve = 0f;
            float azPity = 0f;
            float nadirPity = 0f;

            if (ExperienceManager.IsUnlocked("scav_root")) rummageFatigue *= 0.96f;
            if (ExperienceManager.IsUnlocked("scav_2a")) azPity += 1f;
            if (ExperienceManager.IsUnlocked("scav_2b")) glovePreserve += 0.08f;
            if (ExperienceManager.IsUnlocked("scav_3a")) nadirPity += 1f;
            if (ExperienceManager.IsUnlocked("scav_3m")) rummageDirt *= 0.94f;
            if (ExperienceManager.IsUnlocked("scav_3b")) toolPreserve += 0.08f;
            if (ExperienceManager.IsUnlocked("scav_ks_b"))
            {
                rummageFatigue *= 0.88f;
                rummageDirt *= 0.92f;
                glovePreserve += 0.06f;
            }

            // --- 2. Endurance ---
            float awakeFatigue = 1f;
            float fatigueRate = 1f;
            float hungerRate = 1f;
            float dirtRate = 1f;
            float carryFatigue = 1f;
            float woundDuration = 1f;
            float showerHeal = 1f;
            float regenDuration = 1f;
            float walkSpeed = 1f;
            float sprintSpeed = 1f;
            float crouchSpeed = 1f;

            if (ExperienceManager.IsUnlocked("end_root")) awakeFatigue *= 0.96f;
            if (ExperienceManager.IsUnlocked("end_2a")) hungerRate *= 0.94f;
            if (ExperienceManager.IsUnlocked("end_2b")) { walkSpeed *= 1.04f; crouchSpeed *= 1.04f; }
            if (ExperienceManager.IsUnlocked("end_3a")) { woundDuration *= 0.90f; showerHeal *= 1.08f; }
            if (ExperienceManager.IsUnlocked("end_3m")) carryFatigue *= 0.92f;
            if (ExperienceManager.IsUnlocked("end_3b")) { sprintSpeed *= 1.05f; fatigueRate *= 0.95f; }
            if (ExperienceManager.IsUnlocked("end_ks_a")) { regenDuration *= 1.15f; dirtRate *= 0.92f; fatigueRate *= 0.94f; }
            if (ExperienceManager.IsUnlocked("end_ks_b")) { carryFatigue *= 0.85f; walkSpeed *= 1.03f; sprintSpeed *= 1.03f; }

            // --- 3. Salvage & Scrap ---
            float scrapPrice = 1f;
            float blendedScrap = 1f;
            float scrapSellDay = 1f;
            float clothPreserve = 0f;

            if (ExperienceManager.IsUnlocked("salv_root")) scrapPrice *= 1.03f;
            if (ExperienceManager.IsUnlocked("salv_2a")) blendedScrap *= 1.05f;
            if (ExperienceManager.IsUnlocked("salv_2b")) clothPreserve += 0.12f;
            if (ExperienceManager.IsUnlocked("salv_3a")) scrapSellDay *= 1.06f;
            if (ExperienceManager.IsUnlocked("salv_3m")) { scrapPrice *= 1.04f; toolPreserve += 0.05f; }
            if (ExperienceManager.IsUnlocked("salv_3b")) clothPreserve += 0.10f;
            if (ExperienceManager.IsUnlocked("salv_ks_a")) { scrapPrice *= 1.07f; blendedScrap *= 1.07f; }
            if (ExperienceManager.IsUnlocked("salv_ks_b")) scrapPrice *= 1.04f;

            // --- 4. Hustle & Trade (rebates handled dynamically in ExperienceManager; utility bill here) ---
            float utilityBill = 1f;
            if (ExperienceManager.IsUnlocked("trd_3b")) utilityBill *= 0.95f;

            // --- 5. Hauling & Vehicles ---
            float fuelBurn = 1f;
            float idleFuelBurn = 1f;
            float vehicleDamage = 1f;

            if (ExperienceManager.IsUnlocked("veh_root")) fuelBurn *= 0.95f;
            if (ExperienceManager.IsUnlocked("veh_2a")) fuelBurn *= 0.94f;
            if (ExperienceManager.IsUnlocked("veh_2b")) vehicleDamage *= 0.92f;
            if (ExperienceManager.IsUnlocked("veh_3a")) fuelBurn *= 0.94f;
            if (ExperienceManager.IsUnlocked("veh_3m")) idleFuelBurn *= 0.82f;
            if (ExperienceManager.IsUnlocked("veh_3b")) vehicleDamage *= 0.90f;
            if (ExperienceManager.IsUnlocked("veh_ks_a")) fuelBurn *= 0.88f;
            if (ExperienceManager.IsUnlocked("veh_ks_b")) { vehicleDamage *= 0.82f; idleFuelBurn *= 0.90f; }

            // --- 6. Street Smarts ---
            float repGain = 1f;
            float jobPay = 1f;
            float nightFatigue = 1f;

            if (ExperienceManager.IsUnlocked("str_root")) repGain *= 1.05f;
            if (ExperienceManager.IsUnlocked("str_2a")) jobPay *= 1.05f;
            if (ExperienceManager.IsUnlocked("str_2b")) nightFatigue *= 0.92f;
            if (ExperienceManager.IsUnlocked("str_3a")) { jobPay *= 1.06f; repGain *= 1.05f; }
            if (ExperienceManager.IsUnlocked("str_3m")) utilityBill *= 0.94f;
            if (ExperienceManager.IsUnlocked("str_3b")) { fatigueRate *= 0.92f; dirtRate *= 0.92f; }
            if (ExperienceManager.IsUnlocked("str_ks_a")) { repGain *= 1.12f; jobPay *= 1.08f; }
            if (ExperienceManager.IsUnlocked("str_ks_b")) { nightFatigue *= 0.82f; crouchSpeed *= 1.06f; }

            // Push all composed values into DDS_ModFramework
            DDSModifiers.SetMultiplier(ModifierKeys.RummageFatigue, SourceId, rummageFatigue);
            DDSModifiers.SetMultiplier(ModifierKeys.RummageDirt, SourceId, rummageDirt);
            DDSModifiers.SetOffset(ModifierKeys.GlovePreserveChance, SourceId, glovePreserve);
            DDSModifiers.SetOffset(ModifierKeys.ToolPreserveChance, SourceId, toolPreserve);
            DDSModifiers.SetOffset(ModifierKeys.UncommonPityOffset, SourceId, azPity);
            DDSModifiers.SetOffset(ModifierKeys.RarePityOffset, SourceId, nadirPity);

            DDSModifiers.SetMultiplier(ModifierKeys.AwakeFatigueRate, SourceId, awakeFatigue);
            DDSModifiers.SetMultiplier(ModifierKeys.FatigueRate, SourceId, fatigueRate);
            DDSModifiers.SetMultiplier(ModifierKeys.NightFatigueRate, SourceId, nightFatigue);
            DDSModifiers.SetMultiplier(ModifierKeys.HungerRate, SourceId, hungerRate);
            DDSModifiers.SetMultiplier(ModifierKeys.DirtRate, SourceId, dirtRate);
            DDSModifiers.SetMultiplier(ModifierKeys.CarryFatigue, SourceId, carryFatigue);
            DDSModifiers.SetMultiplier(ModifierKeys.WoundDuration, SourceId, woundDuration);
            DDSModifiers.SetMultiplier(ModifierKeys.ShowerHeal, SourceId, showerHeal);
            DDSModifiers.SetMultiplier(ModifierKeys.RegenDuration, SourceId, regenDuration);
            DDSModifiers.SetMultiplier(ModifierKeys.WalkSpeed, SourceId, walkSpeed);
            DDSModifiers.SetMultiplier(ModifierKeys.SprintSpeed, SourceId, sprintSpeed);
            DDSModifiers.SetMultiplier(ModifierKeys.CrouchSpeed, SourceId, crouchSpeed);

            DDSModifiers.SetMultiplier(ModifierKeys.ScrapPrice, SourceId, scrapPrice);
            DDSModifiers.SetMultiplier(ModifierKeys.BlendedScrapPrice, SourceId, blendedScrap);
            DDSModifiers.SetMultiplier(ModifierKeys.ScrapSellDayBonus, SourceId, scrapSellDay);
            DDSModifiers.SetOffset(ModifierKeys.ClothPreserveChance, SourceId, clothPreserve);

            DDSModifiers.SetMultiplier(ModifierKeys.UtilityBill, SourceId, utilityBill);

            DDSModifiers.SetMultiplier(ModifierKeys.FuelBurn, SourceId, fuelBurn);
            DDSModifiers.SetMultiplier(ModifierKeys.IdleFuelBurn, SourceId, idleFuelBurn);
            DDSModifiers.SetMultiplier(ModifierKeys.VehicleDamage, SourceId, vehicleDamage);

            DDSModifiers.SetMultiplier(ModifierKeys.ReputationGain, SourceId, repGain);
            DDSModifiers.SetMultiplier(ModifierKeys.JobPay, SourceId, jobPay);
        }
    }
}
