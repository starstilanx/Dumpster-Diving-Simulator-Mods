using System.Collections.Generic;
using UnityEngine;

namespace DDS_SkillTree.Data
{
    public sealed class SkillNodeDef
    {
        public string Id { get; set; }
        public SkillCategory Category { get; set; }
        public int Tier { get; set; } // 1 = Root, 2 = Branch, 3 = Specialist/Bridge, 4 = Keystone
        public bool IsKeystone { get; set; }
        public int PointCost { get; set; } = 1;
        public string Title { get; set; }
        public string Description { get; set; }
        public string IconFile { get; set; }

        /// <summary>
        /// Normalized position within the category graph canvas: X in [-1, 1], Y in [0, 1] (top to bottom).
        /// </summary>
        public Vector2 GraphPos { get; set; }

        /// <summary>
        /// Parent node IDs connected to this node. Unlocking requires ANY ONE parent to be unlocked (open multi-branching).
        /// Empty for Tier 1 Root nodes.
        /// </summary>
        public string[] AnyParentIds { get; set; } = new string[0];
    }
}
