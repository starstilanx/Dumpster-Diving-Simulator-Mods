using System;
using System.Collections.Generic;
using UnityEngine;

namespace DDS_SkillTree.Data
{
    [Serializable]
    public sealed class SkillSaveData
    {
        public int version = 1;
        public int level = 1;
        public int currentXp = 0;
        public int totalXp = 0;
        public int unspentPoints = 1; // Start with 1 starter SP so players can feel the tree early
        public int totalPointsEarned = 1;
        public int rummageCounter = 0;
        public int dailySalesDay = 0;
        public int dailySalesCount = 0;
        public List<string> unlockedNodes = new List<string>();
    }
}
