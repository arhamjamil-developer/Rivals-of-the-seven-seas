using System;
using Rivals.Battlefield;
using UnityEngine;

namespace Rivals.Harbor
{
    public static class VoyageProgress
    {
        private const string Key = "rivals.voyage.v1";
        public const int PennantRenown = 100;
        public const int GoldMedalHull = 14;

        [Serializable]
        private sealed class Ledger
        {
            public int renown, deployed, defeated, bestWave, cleared;
            public int questClaims;
            public bool reefTrainingComplete;
            public int[] bestHull;
        }

        public readonly struct Quest
        {
            public readonly string Name, Task;
            public readonly int Goal, Reward;
            internal Quest(string name, string task, int goal, int reward)
            {
                Name = name;
                Task = task;
                Goal = goal;
                Reward = reward;
            }
        }

        public static readonly Quest[] Quests =
        {
            new("All Hands", "Deploy crew cards across your runs", 12, 45),
            new("Clear the Deck", "Defeat enemy pirates across your runs", 25, 65),
            new("Hold the Line", "Reach wave 4 in Endless Defense", 4, 90),
            new("A Captain’s Log", "Clear three campaign missions", 3, 110)
        };

        private static Ledger state;
        private static Ledger State => state ??= Load();

        // A damaged save must never stop the game from booting: fall back to a fresh ledger instead of throwing.
        private static Ledger Load()
        {
            try
            {
                var ledger = JsonUtility.FromJson<Ledger>(PlayerPrefs.GetString(Key, "{}")) ?? new Ledger();
                ledger.cleared = Mathf.Clamp(ledger.cleared, 0, VoyageCampaign.Count);
                ledger.renown = Mathf.Max(0, ledger.renown);
                return ledger;
            }
            catch (ArgumentException)
            {
                return new Ledger();
            }
        }
        public static int Renown => State.renown;
        public static int BestWave => State.bestWave;
        public static bool ReefTrainingComplete => State.reefTrainingComplete || Cleared > 0;
        public static bool HasPennant => Renown >= PennantRenown;
        public static string PennantProgress => HasPennant ? "Admiral’s pennant unlocked" :
            $"{PennantRenown - Renown} Renown to the admiral’s pennant";
        public static int Cleared => State.cleared;
        public static int Unlocked => Mathf.Clamp(State.cleared, 0, VoyageCampaign.Count - 1);
        public static bool IsCleared(int index) => index >= 0 && index < State.cleared;
        public static bool IsOpen(int index) => index >= 0 && index <= Unlocked;
        public static int BestHull(int mission) => State.bestHull != null && (uint)mission < State.bestHull.Length ?
            State.bestHull[mission] : 0;

        internal static void CompleteReefTraining()
        {
            if (ReefTrainingComplete) return;
            State.reefTrainingComplete = true;
            Save();
        }
        public static bool Claimed(int quest) => Valid(quest) && (State.questClaims & (1 << quest)) != 0;
        public static int Progress(int quest) => quest switch
        {
            0 => State.deployed,
            1 => State.defeated,
            2 => State.bestWave,
            3 => State.cleared,
            _ => 0
        };

        internal static void Record(PirateDefenseRun run)
        {
            if (run == null || run.Phase == DefensePhase.Ready) return;
            State.deployed += run.Deployments;
            State.defeated += run.Defeated;
            if (run.Mission == null)
                State.bestWave = Mathf.Max(State.bestWave, run.Wave);
            else if (run.Phase == DefensePhase.Won)
            {
                int index = run.Mission.Index;
                if (State.bestHull == null || State.bestHull.Length < VoyageCampaign.Count)
                    Array.Resize(ref State.bestHull, VoyageCampaign.Count);
                State.bestHull[index] = Mathf.Max(State.bestHull[index], run.Hull);
                if (index == State.cleared)
                {
                    State.cleared++;
                    State.renown += run.Mission.Reward;
                }
            }
            Save();
        }

        public static bool Claim(int quest)
        {
            if (!Valid(quest) || Claimed(quest) || Progress(quest) < Quests[quest].Goal) return false;
            State.questClaims |= 1 << quest;
            State.renown += Quests[quest].Reward;
            Save();
            return true;
        }

        private static bool Valid(int quest) => (uint)quest < Quests.Length;

        private static void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(State));
            PlayerPrefs.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => state = null;
    }
}
