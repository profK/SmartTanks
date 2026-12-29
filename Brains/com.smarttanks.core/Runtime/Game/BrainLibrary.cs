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
#if UNITY_EDITOR
            var pathByName = new Dictionary<string, string>();
#endif
            foreach (BehaviorGraph graph in Resources.LoadAll<BehaviorGraph>(ResourcesFolder).OrderBy(g => g.name, StringComparer.Ordinal))
            {
#if UNITY_EDITOR
                string path = UnityEditor.AssetDatabase.GetAssetPath(graph);
#endif
                if (seen.Add(graph.name))
                {
                    result.Add(graph);
#if UNITY_EDITOR
                    pathByName[graph.name] = path;
#endif
                }
                // A brain asset holds several graph objects with the same name, so only a duplicate from a different asset is a real clash.
#if UNITY_EDITOR
                else if (warnOnDuplicates && pathByName[graph.name] != path)
#else
                else if (false)
#endif
                    Debug.LogWarning($"SmartTanks: more than one brain is named '{graph.name}'; only one is selectable.");
            }
            return result;
        }
    }
}
