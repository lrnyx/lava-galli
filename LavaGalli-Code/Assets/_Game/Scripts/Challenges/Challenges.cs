using System;
using UnityEngine;

namespace LavaGalli
{
    public enum ChallengeType
    {
        CollectCount,     // collect targetCount of `pickup`
        FinishUnderTime,  // reach the goal within timeLimit seconds
        NoDeaths,         // finish without dying
        MaxDeaths         // finish with at most targetCount deaths
    }

    [Serializable]
    public class ChallengeDef
    {
        public ChallengeType type;
        public PickupType pickup;
        public int targetCount;
        public float timeLimit;
        [Tooltip("Optional custom text. Leave empty for an auto description.")]
        public string description;
    }

    /// <summary>Everything that happened in one attempt of a level.</summary>
    [Serializable]
    public class RunStats
    {
        public float elapsed;
        public int deaths;
        public int score;
        public int[] counts = new int[Enum.GetValues(typeof(PickupType)).Length];

        public int Count(PickupType t) => counts[(int)t];

        public void Add(PickupType t)
        {
            counts[(int)t]++;
            score += Pickup.ScoreFor(t);
        }
    }

    public enum ChallengeStatus { InProgress, Complete, Failed }

    /// <summary>Pure logic, so it is easy to unit test.</summary>
    public static class ChallengeEvaluator
    {
        public static ChallengeStatus Status(ChallengeDef c, RunStats s, bool finished)
        {
            switch (c.type)
            {
                case ChallengeType.CollectCount:
                    if (s.Count(c.pickup) >= c.targetCount) return ChallengeStatus.Complete;
                    return finished ? ChallengeStatus.Failed : ChallengeStatus.InProgress;
                case ChallengeType.FinishUnderTime:
                    if (s.elapsed > c.timeLimit) return ChallengeStatus.Failed;
                    return finished ? ChallengeStatus.Complete : ChallengeStatus.InProgress;
                case ChallengeType.NoDeaths:
                    if (s.deaths > 0) return ChallengeStatus.Failed;
                    return finished ? ChallengeStatus.Complete : ChallengeStatus.InProgress;
                case ChallengeType.MaxDeaths:
                    if (s.deaths > c.targetCount) return ChallengeStatus.Failed;
                    return finished ? ChallengeStatus.Complete : ChallengeStatus.InProgress;
            }
            return ChallengeStatus.InProgress;
        }

        /// <summary>Finishing a level is always worth 1 star; each completed challenge counts, capped at 3.</summary>
        public static int Stars(ChallengeDef[] challenges, RunStats s)
        {
            int done = 0;
            if (challenges != null)
                foreach (var c in challenges)
                    if (Status(c, s, true) == ChallengeStatus.Complete) done++;
            return Mathf.Clamp(done, 1, 3);
        }

        public static string Describe(ChallengeDef c)
        {
            if (!string.IsNullOrEmpty(c.description)) return c.description;
            return c.type switch
            {
                ChallengeType.CollectCount => $"Collect {c.targetCount} {PickupName(c.pickup, c.targetCount != 1)}",
                ChallengeType.FinishUnderTime => $"Escape in under {Mathf.RoundToInt(c.timeLimit)}s",
                ChallengeType.NoDeaths => "Escape without getting burnt",
                ChallengeType.MaxDeaths => $"Escape with {c.targetCount} or fewer deaths",
                _ => c.type.ToString()
            };
        }

        public static string Progress(ChallengeDef c, RunStats s) => c.type switch
        {
            ChallengeType.CollectCount => $"{Mathf.Min(s.Count(c.pickup), c.targetCount)}/{c.targetCount}",
            ChallengeType.FinishUnderTime => $"{Mathf.Max(0, Mathf.CeilToInt(c.timeLimit - s.elapsed))}s left",
            ChallengeType.MaxDeaths => $"{s.deaths}/{c.targetCount}",
            _ => ""
        };

        public static string PickupName(PickupType t, bool plural = false) => t switch
        {
            PickupType.OsmaniaBiscuit => plural ? "Osmania biscuits" : "Osmania biscuit",
            PickupType.IraniChai => plural ? "Irani chais" : "Irani chai",
            PickupType.Pearl => plural ? "pearls" : "pearl",
            PickupType.Bangle => plural ? "bangles" : "bangle",
            _ => t.ToString()
        };
    }
}
