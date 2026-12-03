using System;
using Rivals.Battlefield;
using UnityEngine;

namespace Rivals.Harbor
{
    public sealed class VoyageSea
    {
        public readonly string Name, Description;
        public readonly Color Tint;
        public readonly float SpawnRate, EnergyInterval, Current;
        internal readonly BattleAbility[] Fleet;
        internal readonly string[] Stages;

        internal VoyageSea(string name, string description, Color32 tint, float spawnRate, float energyInterval,
            float current, string[] stages, params BattleAbility[] fleet)
        {
            Name = name;
            Description = description;
            Tint = tint;
            SpawnRate = spawnRate;
            EnergyInterval = energyInterval;
            Current = current;
            Stages = stages;
            Fleet = fleet;
        }
    }

    public sealed class VoyageMission
    {
        private static readonly int[] HoldAtSea = { 38, 42, 47, 46, 51, 52, 55 };
        private static readonly int[] DefeatAtSea = { 3, 4, 5, 5, 4, 6, 7 };
        private static readonly int[] FinaleTime = { 58, 56, 67, 66, 71, 72, 67 };
        private static readonly int[] FinaleDefeats = { 7, 7, 9, 9, 8, 10, 10 };
        private static readonly int[] FinaleHull = { 4, 3, 6, 4, 5, 5, 4 };
        public readonly int Index, SeaIndex, Stage, Seconds, Defeats, MinimumHull, Reward;
        public VoyageSea Sea => VoyageCampaign.Seas[SeaIndex];
        public string Name => Sea.Stages[Stage];
        internal bool IsBellEncounter => SeaIndex == 2 && Stage == 0;
        public string Brief => $"Survive {Seconds}s and defeat {Defeats} enemies" +
            (MinimumHull > 1 ? $" with at least {MinimumHull} hull remaining." : ".");

        internal VoyageMission(int sea, int stage)
        {
            SeaIndex = sea;
            Stage = stage;
            Index = sea * VoyageCampaign.MissionsPerSea + stage;
            bool finale = stage == VoyageCampaign.MissionsPerSea - 1;
            Seconds = finale ? FinaleTime[sea] : HoldAtSea[sea] + stage * 10;
            Defeats = finale ? FinaleDefeats[sea] : DefeatAtSea[sea] + stage * 2;
            MinimumHull = finale ? FinaleHull[sea] : 1;
            Reward = 30 + sea * 7 + stage * 12;
        }
    }

    public static class VoyageCampaign
    {
        public const int MissionsPerSea = 3;
        private static int selected = -1;
        private static bool practice;
        private static bool showBriefing = true;

        public static readonly VoyageSea[] Seas =
        {
            new("Wreckwater Reef", "Fast raiders thread the wrecks. Cover separate lanes early.",
                new Color32(70, 201, 190, 255), 1f, 2.3f, .85f,
                new[] {"Sound the Reef", "Wreckers at Dawn", "Break the Raiding Fleet"},
                BattleAbility.Keg, BattleAbility.Graft, BattleAbility.Tax),
            new("Corsair Strait", "Redcoat skeletons and broadside crews hold the Strait. Leave room between defenders.",
                new Color32(229, 166, 91, 255), .98f, 2.14f, 1.18f,
                new[] {"The Narrow Crossing", "Cannons on the Cliffs", "Vale’s Blockade"},
                BattleAbility.Cutlass, BattleAbility.Tax, BattleAbility.Volley, BattleAbility.Keg, BattleAbility.Broadside, BattleAbility.Hull),
            new("Drowned Sound", "Bell Divers raise fallen raiders. Focus fire before the dead return.",
                new Color32(144, 135, 205, 255), .98f, 2.2f, .62f,
                new[] {"Bells in the Fog", "Keep the Dead Down", "The Wraith’s Toll"},
                BattleAbility.Bind, BattleAbility.Keg, BattleAbility.Bell, BattleAbility.Graft),
            new("Ember Shoals", "Barrel Runners arrive in packs. Spread the crew to blunt splash hits.",
                new Color32(233, 112, 73, 255), .88f, 1.98f, 1.45f,
                new[] {"Ash on the Tide", "Powder Run", "Fire Across the Shoals"},
                BattleAbility.Keg, BattleAbility.Tax, BattleAbility.Keg, BattleAbility.Broadside),
            new("Saffron Reach", "Surgeons and the Saffron Queen restore wounded allies.",
                new Color32(90, 219, 149, 255), .98f, 2.02f, .78f,
                new[] {"The Green Channel", "Break Their Lifeline", "The Queen’s Armada"},
                BattleAbility.Graft, BattleAbility.Keg, BattleAbility.Tax, BattleAbility.Bloom, BattleAbility.Surge),
            new("Frostwake Expanse", "Energy recovers more slowly among the floes. Make each card count.",
                new Color32(165, 214, 246, 255), .98f, 2.67f, .56f,
                new[] {"Under the Ice", "The Frozen Watch", "Shattermast’s Stand"},
                BattleAbility.Bind, BattleAbility.Tax, BattleAbility.Hull, BattleAbility.Bell),
            new("Maelstrom Crown", "The last fleet arrives fast. Expect heavy attacks on multiple lanes.",
                new Color32(176, 110, 245, 255), .83f, 1.78f, 1.56f,
                new[] {"Eye of the Storm", "The Gullet’s Charge", "Crown of the Seven Seas"},
                BattleAbility.Keg, BattleAbility.Bind, BattleAbility.Tax, BattleAbility.Surge, BattleAbility.Broadside, BattleAbility.Hull)
        };

        public static int Count => Seas.Length * MissionsPerSea;
        public static VoyageMission Get(int index) => (uint)index < Count ?
            new VoyageMission(index / MissionsPerSea, index % MissionsPerSea) : null;

        public static Rect PaintRect(int sea)
        {
            const float padding = .008f;
            return new Rect(sea % 4 * .25f + padding, (.5f - (sea / 4) * .5f) + padding,
                .25f - 2 * padding, .5f - 2 * padding);
        }

        public static void Select(VoyageMission mission, bool briefing = true)
        {
            selected = mission?.Index ?? -1;
            practice = false;
            showBriefing = briefing;
        }

        internal static void SelectPractice()
        {
            Select(null);
            practice = true;
        }

        internal static bool TakePractice()
        {
            bool value = practice;
            practice = false;
            return value;
        }

        internal static VoyageMission TakeSelection()
        {
            var mission = Get(selected);
            selected = -1;
            return mission;
        }

        internal static bool TakeBriefing()
        {
            bool value = showBriefing;
            showBriefing = true;
            return value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Select(null);
    }
}
