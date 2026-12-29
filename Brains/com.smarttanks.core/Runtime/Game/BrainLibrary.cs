using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Behavior;
using UnityEngine;

namespace SmartTanks
{
    /// <summary>
    /// Finds every brain available to the game. A brain is a Behavior graph asset inside a folder named
    /// <c>Resources/Brains</c>. Unity merges all such folders, so brains from the project and from every installed
    /// package (for example a brain pack made with SmartTanks > Export Brains As Package) show up together.
    /// </summary>
    public static class BrainLibrary
    {
        public const string ResourcesFolder = "Brains";

        /// <summary>All brains, sorted by name. When two share a name the first found wins, so names must be unique.</summary>
        public static List<BehaviorGraph> LoadAll(bool warnOnDuplicates = false)
        {
            var result = new List<BehaviorGraph>();
            var seen = new HashSet<string>();
            foreach (BehaviorGraph graph in Resources.LoadAll<BehaviorGraph>(ResourcesFolder).OrderBy(g => g.name, StringComparer.Ordinal))
            {
                if (seen.Add(graph.name)) result.Add(graph);
                else if (warnOnDuplicates) Debug.LogWarning($"SmartTanks: more than one brain is named '{graph.name}'; only one is selectable.");
            }
            return result;
        }
    }
}
