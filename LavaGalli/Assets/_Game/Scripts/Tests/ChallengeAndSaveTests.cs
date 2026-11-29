using NUnit.Framework;
using UnityEngine;

namespace LavaGalli.Tests
{
    public class ChallengeTests
    {
        static RunStats Stats(float time = 0f, int deaths = 0, int biscuits = 0, int pearls = 0)
        {
            var s = new RunStats { elapsed = time, deaths = deaths };
            for (int i = 0; i < biscuits; i++) s.Add(PickupType.OsmaniaBiscuit);
            for (int i = 0; i < pearls; i++) s.Add(PickupType.Pearl);
            return s;
        }

        [Test]
        public void CollectCount_CompletesWhenTargetReached()
        {
            var c = new ChallengeDef { type = ChallengeType.CollectCount, pickup = PickupType.OsmaniaBiscuit, targetCount = 3 };
            Assert.AreEqual(ChallengeStatus.InProgress, ChallengeEvaluator.Status(c, Stats(biscuits: 2), false));
            Assert.AreEqual(ChallengeStatus.Failed, ChallengeEvaluator.Status(c, Stats(biscuits: 2), true));
            Assert.AreEqual(ChallengeStatus.Complete, ChallengeEvaluator.Status(c, Stats(biscuits: 3), false));
        }

        [Test]
        public void FinishUnderTime_FailsOnceOverLimit()
        {
            var c = new ChallengeDef { type = ChallengeType.FinishUnderTime, timeLimit = 60f };
            Assert.AreEqual(ChallengeStatus.InProgress, ChallengeEvaluator.Status(c, Stats(time: 30f), false));
            Assert.AreEqual(ChallengeStatus.Complete, ChallengeEvaluator.Status(c, Stats(time: 59f), true));
            Assert.AreEqual(ChallengeStatus.Failed, ChallengeEvaluator.Status(c, Stats(time: 61f), false));
        }

        [Test]
        public void NoDeaths_And_MaxDeaths()
        {
            var none = new ChallengeDef { type = ChallengeType.NoDeaths };
            var max2 = new ChallengeDef { type = ChallengeType.MaxDeaths, targetCount = 2 };
            Assert.AreEqual(ChallengeStatus.Complete, ChallengeEvaluator.Status(none, Stats(deaths: 0), true));
            Assert.AreEqual(ChallengeStatus.Failed, ChallengeEvaluator.Status(none, Stats(deaths: 1), false));
            Assert.AreEqual(ChallengeStatus.Complete, ChallengeEvaluator.Status(max2, Stats(deaths: 2), true));
            Assert.AreEqual(ChallengeStatus.Failed, ChallengeEvaluator.Status(max2, Stats(deaths: 3), true));
        }

        [Test]
        public void Stars_AreBetweenOneAndThree()
        {
            var cs = new[]
            {
                new ChallengeDef { type = ChallengeType.CollectCount, pickup = PickupType.Pearl, targetCount = 3 },
                new ChallengeDef { type = ChallengeType.FinishUnderTime, timeLimit = 100f },
                new ChallengeDef { type = ChallengeType.NoDeaths },
            };
            Assert.AreEqual(1, ChallengeEvaluator.Stars(cs, Stats(time: 500f, deaths: 4)));
            Assert.AreEqual(1, ChallengeEvaluator.Stars(cs, Stats(time: 50f, deaths: 4)));          // 1 challenge done -> still the 1 finishing star
            Assert.AreEqual(2, ChallengeEvaluator.Stars(cs, Stats(time: 50f, deaths: 4, pearls: 3)));
            Assert.AreEqual(3, ChallengeEvaluator.Stars(cs, Stats(time: 50f, deaths: 0, pearls: 3)));
        }

        [Test]
        public void Score_AddsPerPickup()
        {
            var s = Stats(biscuits: 2, pearls: 1);
            Assert.AreEqual(2 * 10 + 100, s.score);
        }
    }

    public class SaveSystemTests
    {
        string oldPrefix;

        [SetUp]
        public void SetUp()
        {
            oldPrefix = SaveSystem.Prefix;
            SaveSystem.Prefix = "LavaGalli.Test.";
            SaveSystem.ResetAll();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSystem.ResetAll();
            SaveSystem.Prefix = oldPrefix;
        }

        [Test]
        public void Level1UnlockedByDefault_OthersLocked()
        {
            Assert.IsTrue(SaveSystem.IsUnlocked(1));
            Assert.IsFalse(SaveSystem.IsUnlocked(2));
        }

        [Test]
        public void RecordResult_KeepsBestAndUnlocksNext()
        {
            SaveSystem.RecordResult(1, 2, 1);
            SaveSystem.RecordResult(1, 1, 3);
            Assert.AreEqual(2, SaveSystem.GetStars(1));
            Assert.AreEqual(3, SaveSystem.GetPearls(1));
            Assert.IsTrue(SaveSystem.IsUnlocked(2));
            Assert.AreEqual(3, SaveSystem.TotalPearls);
        }
    }
}
