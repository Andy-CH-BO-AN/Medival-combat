using System.IO;
using MedievalCombat.Career;
using NUnit.Framework;
using UnityEngine;

namespace MedievalCombat.Tests
{
    /// <summary>In every town a blow can teach the player something, which is saved: during tests into a folder of their own.</summary>
    [SetUpFixture]
    public class OwnCareerIsSafe
    {
        private string _folder;

        [OneTimeSetUp]
        public void Begin()
        {
            _folder = Path.Combine(Application.temporaryCachePath, "Career-" + System.Guid.NewGuid().ToString("N"));
            CareerFile.Folder = _folder;
            PlayerCareer.Current = null;
        }

        [OneTimeTearDown]
        public void End()
        {
            CareerFile.Folder = null;
            PlayerCareer.Current = null;
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }
    }
}
