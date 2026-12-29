using System.Linq;
using NUnit.Framework;
using Unity.Behavior;
using UnityEngine;

namespace SmartTanks.Tests
{
    public class BrainAssetTests
    {
        [Test]
        public void StandardBrains_AreAvailableFromTheLibrary()
        {
            string[] names = BrainLibrary.LoadAll().Select(g => g.name).ToArray();
            foreach (string n in new[] { "Hunter", "Human", "Sentry", "Skirmisher", "Wanderer" }) CollectionAssert.Contains(names, n);
        }

    }
}
