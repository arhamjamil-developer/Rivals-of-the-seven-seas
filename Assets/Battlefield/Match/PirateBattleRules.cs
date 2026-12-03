using System;
using System.Collections.Generic;
using System.Linq;
using Rivals.Characters;
using Rivals.Harbor;
using UnityEngine;

namespace Rivals.Battlefield
{
    public enum BattleAbility { Call, Chain, Vault, Guard, Delay, Surge, Broadside, Hull, Bloom, Graft, Bind, Bell, Tax, Keg, Cutlass, Volley }
    public enum DefensePhase { Ready, Playing, Lost, Won }
    public enum DefenseEventKind { Spawn, Move, Windup, Attack, Hit, Restore, Death, Breach, Wave, Revive, Rally, Drain, Overtime }
    internal enum DefenseCast { Damage, Heal, Raise }

    [Serializable]
    public sealed class BattleUnitSpec
    {
        public PirateUnitProfile profile;
        public BattleAbility ability;
        public int health, strike, reach, move, energy;
    }

    public sealed class DefenseUnit
    {
        public BattleUnitSpec Spec { get; }
        public Vector2Int Cell;
        public readonly int MaxHealth, Power;
        public int Health, Ward;
        public float ActAt, AdvanceAt, StaggerUntil;
        internal float ImpactAt;
        internal DefenseCast Cast;
        internal DefenseUnit SupportTarget;
        internal Vector2Int AimedCell;
        public bool BellUsed;
        public bool Crew => Spec.profile.Faction == PirateFaction.Crew;
        public bool Alive => Health > 0;

        internal DefenseUnit(BattleUnitSpec spec, Vector2Int cell, int health, int power)
        {
            Spec = spec;
            Cell = cell;
            MaxHealth = Health = health;
            Power = power;
        }
    }

    public readonly struct DefenseEvent
    {
        public readonly DefenseEventKind Kind;
        public readonly DefenseUnit Unit;
        public readonly Vector2Int Cell;
        public readonly float Windup;
        public readonly int Amount;

        public DefenseEvent(DefenseEventKind kind, DefenseUnit unit, Vector2Int cell, float windup = 0, int amount = 0)
        {
            Kind = kind;
            Unit = unit;
            Cell = cell;
            Windup = windup;
            Amount = amount;
        }
    }

    public sealed class PirateDefenseRun
    {
        public const int MaxHull = 18;
        public const int MaxEnergy = 10;
        public const int HomeRow = 4;
        public const float WaveLength = 28f;
        internal const int CrewRepairEnergy = 4;
        public const float OvertimeSeconds = 32f;

        private static readonly BattleAbility[] EnemyUnlocks =
        {
            BattleAbility.Keg, BattleAbility.Graft, BattleAbility.Tax, BattleAbility.Bind, BattleAbility.Bell,
            BattleAbility.Bloom, BattleAbility.Surge, BattleAbility.Hull, BattleAbility.Broadside,
            BattleAbility.Cutlass, BattleAbility.Volley
        };

        private readonly BattleUnitSpec[] roster;
        private readonly List<DefenseUnit> units = new();
        private readonly List<DefenseUnit> graves = new();
        private readonly float[] redeployAt;
        private readonly DefenseUnit[,] occupancy = new DefenseUnit[BattleGrid.Columns, BattleGrid.Rows];
        private int spawned;
        private float nextSpawn, nextEnergy;
        private int boostedWave;
        private bool resupplyChosen, overtimeAnnounced;
        private int lastLane = -1, laneStreak;

        public IReadOnlyList<DefenseUnit> Units => units;
        public IReadOnlyList<BattleUnitSpec> CrewCards { get; }
        public DefensePhase Phase { get; private set; } = DefensePhase.Ready;
        public float Elapsed { get; private set; }
        public int Wave { get; private set; } = 1;
        public int Hull { get; private set; } = MaxHull;
        public int Energy { get; private set; } = 7;
        public int Defeated { get; private set; }
        public const int RallyGoal = 3;
        public int RallyProgress { get; private set; }
        public int ThreatsPassed { get; private set; }
        public int Deployments { get; private set; }
        public VoyageMission Mission { get; }
        public bool ResupplyPending => Mission == null && Phase == DefensePhase.Playing && Wave == 3 && !resupplyChosen;
        public int ResupplyRepair => Mathf.Min(3, MaxHull - Hull);
        internal bool CrewRepairUsed { get; private set; }
        internal int CrewRepairAmount => Mathf.Min(4, MaxHull - Hull);
        /// <summary>True once the hold timer has run out but the mission still needs more enemies sunk.</summary>
        public bool InOvertime => Mission != null && Phase == DefensePhase.Playing && Elapsed >= Mission.Seconds &&
            Defeated < Mission.Defeats;
        public float OvertimeRemaining => Mission == null ? 0 : Mathf.Max(0, Mission.Seconds + OvertimeSeconds - Elapsed);
        internal bool CanCrewRepair => Phase == DefensePhase.Playing && !ResupplyPending && !CrewRepairUsed &&
            Energy >= CrewRepairEnergy && CrewRepairAmount > 0;

        public PirateDefenseRun(BattleUnitSpec[] roster, VoyageMission mission = null)
        {
            this.roster = roster;
            Mission = mission;
            CrewCards = roster.Where(unit => unit.profile.Faction == PirateFaction.Crew).ToArray();
            redeployAt = new float[CrewCards.Count];
        }

        public void Begin()
        {
            if (Phase != DefensePhase.Ready) return;
            Phase = DefensePhase.Playing;
            nextSpawn = 1.2f;
            nextEnergy = Mission?.Sea.EnergyInterval ?? 2.3f;
        }

        public static bool Inside(Vector2Int cell) => (uint)cell.x < BattleGrid.Columns && (uint)cell.y < BattleGrid.Rows;
        public DefenseUnit At(Vector2Int cell) => Inside(cell) ? occupancy[cell.x, cell.y] : null;
        public static bool Home(Vector2Int cell) => Inside(cell) && cell.y >= HomeRow;
        public static int Distance(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        internal static int SplashRadius(BattleAbility ability) =>
            ability is BattleAbility.Chain or BattleAbility.Broadside or BattleAbility.Hull or BattleAbility.Keg ? 1 : 0;

        internal bool ChooseResupply(bool repair)
        {
            if (!ResupplyPending || repair && ResupplyRepair == 0) return false;
            resupplyChosen = true;
            if (repair) Hull += ResupplyRepair;
            else
            {
                boostedWave = Wave;
                nextEnergy = Mathf.Min(nextEnergy, Elapsed + EnergyInterval);
            }
            return true;
        }

        internal int RepairHull()
        {
            if (!CanCrewRepair) return 0;
            int restored = CrewRepairAmount;
            Energy -= CrewRepairEnergy;
            Hull += restored;
            CrewRepairUsed = true;
            return restored;
        }

        private float EnergyInterval => (Mission?.Sea.EnergyInterval ?? 2.3f) * (Wave == boostedWave ? .67f : 1f);
        internal bool EnergyBoosted => Wave == boostedWave;
        internal float EnergyRechargeRemaining => Phase == DefensePhase.Playing ? Mathf.Max(0, nextEnergy - Elapsed) : EnergyInterval;
        internal float EnergyRechargeProgress => 1 - Mathf.Clamp01(EnergyRechargeRemaining / EnergyInterval);

        public bool InPlay(int card)
        {
            var spec = CrewCards[card];
            foreach (var unit in units)
                if (unit.Crew && unit.Alive && unit.Spec == spec) return true;
            return false;
        }
        public float Cooldown(int card) => Mathf.Max(0, redeployAt[card] - Elapsed);
        public bool CardReady(int card) => Phase == DefensePhase.Playing && card >= 0 && card < CrewCards.Count &&
            Energy >= CrewCards[card].energy && !InPlay(card) && Cooldown(card) <= 0;

        public bool Deploy(int card, Vector2Int cell, List<DefenseEvent> events)
        {
            if (ResupplyPending || !CardReady(card) || !Home(cell) || At(cell) != null) return false;
            var spec = CrewCards[card];
            Energy -= spec.energy;
            Deployments++;
            var unit = new DefenseUnit(spec, cell, spec.health, spec.strike) { ActAt = Elapsed + .32f };
            Register(unit);
            events.Add(new DefenseEvent(DefenseEventKind.Spawn, unit, cell));
            return true;
        }

        public void Tick(float seconds, List<DefenseEvent> events)
        {
            if (Phase != DefensePhase.Playing || ResupplyPending || seconds <= 0) return;
            Elapsed += seconds;
            int wave = 1 + Mathf.FloorToInt(Elapsed / WaveLength);
            if (wave != Wave)
            {
                Wave = wave;
                events.Add(new DefenseEvent(DefenseEventKind.Wave, null, default));
                if (ResupplyPending) return;
            }

            if (Elapsed >= nextEnergy)
            {
                Energy = Mathf.Min(MaxEnergy, Energy + 1);
                nextEnergy = Elapsed + EnergyInterval;
            }

            if (Elapsed >= nextSpawn)
            {
                float rate = Mission == null ? 1 : Mission.Sea.SpawnRate * (1 - Mission.Stage * .045f);
                nextSpawn = Elapsed + (Spawn(events) ? Mathf.Max(1.15f, 4.8f - (Wave - 1) * .55f) * rate : .8f);
            }

            int currentCount = units.Count;
            for (int i = 0; i < currentCount && Phase == DefensePhase.Playing; i++)
            {
                var unit = units[i];
                if (!unit.Alive || unit.StaggerUntil > Elapsed) continue;
                if (unit.ImpactAt > 0)
                {
                    if (Elapsed >= unit.ImpactAt) ResolveAttack(unit, events);
                    continue;
                }
                var target = TargetAhead(unit);
                if (Elapsed >= unit.ActAt && BeginAttack(unit, target, events)) continue;
                if (!unit.Crew && target == null && Elapsed >= unit.AdvanceAt)
                    Advance(unit, events);
            }
            units.RemoveAll(unit => !unit.Alive);
            ResolveMission(events);
        }

        private void ResolveMission(List<DefenseEvent> events)
        {
            if (Mission == null || Phase != DefensePhase.Playing) return;
            if (Hull < Mission.MinimumHull) Phase = DefensePhase.Lost;
            else if (Elapsed >= Mission.Seconds && Defeated >= Mission.Defeats) Phase = DefensePhase.Won;
            else if (Elapsed >= Mission.Seconds + OvertimeSeconds) Phase = DefensePhase.Lost;
            else if (InOvertime && !overtimeAnnounced)
            {
                overtimeAnnounced = true;
                events.Add(new DefenseEvent(DefenseEventKind.Overtime, null, default, amount: Mission.Defeats - Defeated));
            }
        }

        // Picks a spawn lane with some variety, but never sends more than two in a row down the same lane
        // and leans toward lanes the fleet is not already crowding, so pressure stays spread and readable.
        private int PickLane()
        {
            float total = 0;
            Span<float> weights = stackalloc float[BattleGrid.Columns];
            for (int lane = 0; lane < BattleGrid.Columns; lane++)
            {
                if (At(new Vector2Int(lane, 0)) != null || lane == lastLane && laneStreak >= 2) continue;
                int crowd = 0;
                foreach (var unit in units)
                    if (!unit.Crew && unit.Alive && unit.Cell.x == lane) crowd++;
                float weight = 1f / (1 + crowd) * (lane == lastLane ? .6f : 1f);
                weights[lane] = weight;
                total += weight;
            }
            if (total <= 0) return -1;
            float roll = UnityEngine.Random.value * total;
            for (int lane = 0; lane < BattleGrid.Columns; lane++)
            {
                if (weights[lane] <= 0) continue;
                roll -= weights[lane];
                if (roll <= 0) return lane;
            }
            for (int lane = BattleGrid.Columns - 1; lane >= 0; lane--)
                if (weights[lane] > 0) return lane;
            return -1;
        }

        private bool Spawn(List<DefenseEvent> events)
        {
            if (units.Count(unit => !unit.Crew && unit.Alive) >= Mathf.Min(15, 3 + Wave * 2)) return false;
            bool bellEncounter = Mission?.IsBellEncounter == true && spawned < 2;
            // The opening spawns stay scripted so the first lanes a new player sees are predictable.
            bool scripted = bellEncounter || spawned < BattleGrid.Columns;
            int firstLane = bellEncounter ? 1 : scripted ? spawned % BattleGrid.Columns : PickLane();
            if (firstLane < 0) return false;
            int lanesToTry = scripted && !bellEncounter ? BattleGrid.Columns : 1;
            for (int attempt = 0; attempt < lanesToTry; attempt++)
            {
                int lane = (firstLane + attempt) % BattleGrid.Columns;
                var start = new Vector2Int(lane, 0);
                if (At(start) != null) continue;
                laneStreak = lane == lastLane ? laneStreak + 1 : 1;
                lastLane = lane;
                int unlocked = Mathf.Min(EnemyUnlocks.Length, 2 + (Wave - 1) * 2);
                var fleet = Mission?.Sea.Fleet;
                var ability = bellEncounter ? (spawned == 0 ? BattleAbility.Keg : BattleAbility.Bell) :
                    fleet == null ? EnemyUnlocks[spawned % unlocked] :
                    fleet[Mission.Stage == 2 && spawned % 5 == 4 ? fleet.Length - 1 : spawned % fleet.Length];
                var spec = roster.First(item => item.ability == ability);
                int health = spec.health + Mathf.Min(20, (Wave - 1) * (Mission == null ? 2 : 1));
                if (Mission != null && Mission.Stage == 2 && spawned % 5 == 4) health += 2;
                int power = spec.strike + Mathf.Min(6, (Wave - 1) / 3);
                var enemy = new DefenseUnit(spec, start, health, power) { ActAt = Elapsed + .7f, AdvanceAt = Elapsed + StepDelay(spec) };
                spawned++;
                Register(enemy);
                events.Add(new DefenseEvent(DefenseEventKind.Spawn, enemy, start));
                return true;
            }
            return false;
        }

        private void Register(DefenseUnit unit)
        {
            units.Add(unit);
            occupancy[unit.Cell.x, unit.Cell.y] = unit;
        }

        private float StepDelay(BattleUnitSpec spec) => Mathf.Max(.65f, 2.12f - .19f * spec.move - (Wave - 1) * .12f);

        private DefenseUnit TargetAhead(DefenseUnit unit)
        {
            int direction = unit.Crew ? -1 : 1;
            for (int distance = 1; distance <= unit.Spec.reach; distance++)
            {
                var cell = new Vector2Int(unit.Cell.x, unit.Cell.y + direction * distance);
                if (!Inside(cell)) break;
                var candidate = At(cell);
                if (candidate != null && candidate.Crew != unit.Crew) return candidate;
            }
            return null;
        }

        private DefenseUnit WoundedAlly(DefenseUnit caster) => units.Where(unit => unit != caster && unit.Crew == caster.Crew &&
            unit.Alive && unit.Health < unit.MaxHealth && Distance(unit.Cell, caster.Cell) <= 3)
            .OrderBy(unit => unit.Health).FirstOrDefault();

        private DefenseUnit GraveInReach(DefenseUnit caster) => graves.Find(unit => At(unit.Cell) == null &&
            Distance(unit.Cell, caster.Cell) <= 3);

        private void Advance(DefenseUnit enemy, List<DefenseEvent> events)
        {
            enemy.AdvanceAt = Elapsed + StepDelay(enemy.Spec);
            if (enemy.Cell.y == BattleGrid.Rows - 1)
            {
                int damage = Mathf.Min(Hull, (enemy.Spec.health >= 10 ? 4 : 2) + (Wave - 1) / 4);
                Hull -= damage;
                ThreatsPassed++;
                RallyProgress = 0;
                RemoveFromTile(enemy);
                enemy.Health = 0;
                events.Add(new DefenseEvent(DefenseEventKind.Breach, enemy, enemy.Cell, amount: damage));
                if (Hull == 0) Phase = DefensePhase.Lost;
                return;
            }
            var destination = enemy.Cell + Vector2Int.up;
            if (At(destination) != null) return;
            RemoveFromTile(enemy);
            enemy.Cell = destination;
            occupancy[destination.x, destination.y] = enemy;
            events.Add(new DefenseEvent(DefenseEventKind.Move, enemy, destination));
        }

        private bool BeginAttack(DefenseUnit attacker, DefenseUnit victim, List<DefenseEvent> events)
        {
            var ability = attacker.Spec.ability;
            DefenseUnit support = null;
            var cast = DefenseCast.Damage;
            if (ability is BattleAbility.Bloom or BattleAbility.Graft && WoundedAlly(attacker) is { } ally)
            {
                support = ally;
                cast = DefenseCast.Heal;
            }
            else if (ability == BattleAbility.Bell && !attacker.BellUsed && GraveInReach(attacker) is { } fallen)
            {
                support = fallen;
                cast = DefenseCast.Raise;
            }
            if (support == null && victim == null) return false;

            float windup = ability switch
            {
                BattleAbility.Vault or BattleAbility.Volley => .15f,
                BattleAbility.Chain or BattleAbility.Call or BattleAbility.Guard => .19f,
                BattleAbility.Keg or BattleAbility.Hull or BattleAbility.Surge or BattleAbility.Broadside => .31f,
                _ => .24f
            };
            attacker.Cast = cast;
            attacker.SupportTarget = support;
            attacker.AimedCell = (support ?? victim).Cell;
            attacker.ImpactAt = Elapsed + windup;
            attacker.ActAt = Elapsed + (attacker.Crew ? (ability == BattleAbility.Vault ? 1.15f : 1.43f) : 1.58f);
            attacker.AdvanceAt = Mathf.Max(attacker.AdvanceAt, attacker.ImpactAt + .24f);
            events.Add(new DefenseEvent(DefenseEventKind.Windup, attacker, attacker.AimedCell, windup));
            return true;
        }

        private void ResolveAttack(DefenseUnit attacker, List<DefenseEvent> events)
        {
            attacker.ImpactAt = 0;
            var ability = attacker.Spec.ability;
            var target = attacker.AimedCell;
            var support = attacker.SupportTarget;
            attacker.SupportTarget = null;
            if (attacker.Cast == DefenseCast.Heal)
            {
                if (!support.Alive || Distance(support.Cell, attacker.Cell) > 3) return;
                int restored = Mathf.Min(support.MaxHealth - support.Health, ability == BattleAbility.Bloom ? 3 : 2);
                support.Health += restored;
                if (ability == BattleAbility.Graft) support.Ward = 1;
                events.Add(new DefenseEvent(DefenseEventKind.Attack, attacker, support.Cell));
                events.Add(new DefenseEvent(DefenseEventKind.Restore, support, support.Cell, amount: restored));
                return;
            }
            if (attacker.Cast == DefenseCast.Raise)
            {
                if (At(target) != null || !graves.Remove(support)) return;
                attacker.BellUsed = true;
                var raised = new DefenseUnit(support.Spec, target, Mathf.Max(2, support.MaxHealth / 2), support.Power)
                {
                    ActAt = Elapsed + 1f, AdvanceAt = Elapsed + StepDelay(support.Spec)
                };
                Register(raised);
                events.Add(new DefenseEvent(DefenseEventKind.Attack, attacker, target));
                events.Add(new DefenseEvent(DefenseEventKind.Revive, raised, raised.Cell));
                return;
            }

            events.Add(new DefenseEvent(DefenseEventKind.Attack, attacker, target));
            var victim = At(target);

            int power = attacker.Power;
            if (ability == BattleAbility.Call)
            {
                var helper = units.Find(unit => unit.Crew && unit.Alive && unit != attacker && Distance(unit.Cell, attacker.Cell) <= 2);
                if (helper != null) power++;
            }
            if (ability is BattleAbility.Vault or BattleAbility.Cutlass) power++;
            if (ability == BattleAbility.Guard) attacker.Ward = Mathf.Min(3, attacker.Ward + 2);
            HurtOpponent(victim, attacker, power, events);
            if (SplashRadius(ability) > 0)
            {
                HurtOpponent(At(target + Vector2Int.left), attacker, Mathf.Max(1, power - 1), events);
                HurtOpponent(At(target + Vector2Int.right), attacker, Mathf.Max(1, power - 1), events);
            }
            if (victim == null || victim.Crew == attacker.Crew) return;
            if (victim.Alive && ability is BattleAbility.Delay or BattleAbility.Bind or BattleAbility.Surge)
            {
                victim.StaggerUntil = Elapsed + (ability == BattleAbility.Delay ? 1.18f : .78f);
                if (victim.ImpactAt > 0)
                {
                    victim.ImpactAt = 0;
                    victim.SupportTarget = null;
                }
            }
            if (ability == BattleAbility.Tax && Energy > 0)
            {
                Energy--;
                events.Add(new DefenseEvent(DefenseEventKind.Drain, attacker, victim.Cell, amount: 1));
            }
        }

        private void HurtOpponent(DefenseUnit unit, DefenseUnit attacker, int power, List<DefenseEvent> events)
        {
            if (unit != null && unit.Crew != attacker.Crew) Hurt(unit, power, events);
        }

        private void Hurt(DefenseUnit defender, int power, List<DefenseEvent> events)
        {
            int absorb = Mathf.Min(defender.Ward, power);
            defender.Ward -= absorb;
            int damage = Mathf.Min(defender.Health, power - absorb);
            defender.Health -= damage;
            events.Add(new DefenseEvent(defender.Alive ? DefenseEventKind.Hit : DefenseEventKind.Death, defender, defender.Cell, amount: damage));
            if (defender.Alive) return;
            RemoveFromTile(defender);
            if (defender.Crew)
            {
                for (int index = 0; index < CrewCards.Count; index++)
                    if (CrewCards[index] == defender.Spec) redeployAt[index] = Elapsed + 3.5f;
            }
            else
            {
                Defeated++;
                if (++RallyProgress == RallyGoal)
                {
                    int gain = Mathf.Min(2, MaxEnergy - Energy);
                    Energy += gain;
                    RallyProgress = 0;
                    events.Add(new DefenseEvent(DefenseEventKind.Rally, defender, defender.Cell, amount: gain));
                }
                if (defender.Spec.health < 9)
                {
                    if (graves.Count == 12) graves.RemoveAt(0);
                    graves.Add(defender);
                }
            }
        }

        private void RemoveFromTile(DefenseUnit unit)
        {
            if (At(unit.Cell) == unit) occupancy[unit.Cell.x, unit.Cell.y] = null;
        }
    }
}

