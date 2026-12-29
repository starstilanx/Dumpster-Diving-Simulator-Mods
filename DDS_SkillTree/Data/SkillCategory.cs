using UnityEngine;

namespace DDS_SkillTree.Data
{
    public enum SkillCategory
    {
        Scavenging = 0,
        Endurance = 1,
        Salvage = 2,
        Trade = 3,
        Vehicles = 4,
        StreetSmarts = 5
    }

    public sealed class CategoryMeta
    {
        public SkillCategory Category;
        public string DisplayName;
        public string Subtitle;
        public string IconFile;
        public Color AccentColor;
    }
}
