using System.Collections.Generic;
using Rivals.Characters;
using Rivals.Harbor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Rivals.Battlefield
{
    public sealed class PirateMatch : MonoBehaviour
    {
        [SerializeField] private BattleGrid grid;
        [SerializeField] private PirateBattleHud hud;
        [SerializeField] private BattleUnitSpec[] roster;
        [SerializeField] private Mesh quad;
        [SerializeField] private Material markerMaterial;
        [SerializeField] private Material combatMaterial, unitFlashMaterial;
        [SerializeField] private AudioSource audioFx;
        [SerializeField] private AudioClip orderSound, clashSound, blastSound, waveBell;

        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int BurstId = Shader.PropertyToID("_Burst");
        private static readonly int TargetId = Shader.PropertyToID("_Target");
        private static readonly int PreviewId = Shader.PropertyToID("_Preview");
        private static readonly int MotionId = Shader.PropertyToID("_Motion");
        private static readonly int HitId = Shader.PropertyToID("_Hit");
        private static readonly int ChargeId = Shader.PropertyToID("_Charge");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int SpiritId = Shader.PropertyToID("_Spirit");
        private static readonly Color Threat = new Color32(247, 75, 86, 214);
        private static readonly Color Sail = new Color32(65, 224, 239, 217);
        private static readonly Color DropReady = new Color32(123, 255, 209, 255);
        private static readonly Color DropBlocked = new Color32(255, 110, 93, 255);
        private static readonly Color GuideGold = new Color32(255, 204, 109, 255);
        private static readonly Color RangeBlue = new Color32(126, 232, 255, 185);
        private const string Guidance = "Drag a card to deploy. Or tap a card, then tap a tile to preview.";
        private const float ReviveDuration = .54f;

        private sealed class Piece
        {
            public PirateUnitAnimator actor;
            public SpriteRenderer art, healthBack, health;
            public Vector3 start;
            public float movingUntil, goneAt, hitUntil, windupUntil, riseUntil, visualHealth;
        }

        private readonly Dictionary<DefenseUnit, Piece> pieces = new();
        private readonly List<DefenseUnit> expired = new();
        private readonly List<DefenseEvent> events = new();
        private readonly MeshRenderer[] tiles = new MeshRenderer[BattleGrid.Columns * BattleGrid.Rows];
        private MaterialPropertyBlock paint;
        private PirateCombatEffects combat;
        private PirateEnvironment environment;
        private VoyageAudio voyageAudio;
        private Sprite barSprite;
        private int selected = -1;
        private int dragged = -1;
        private Vector2Int? dropPreview, tapPreview;
        private float nextHud;
        private bool ended, recorded, switching;
        private enum ReefStep { None, FirstDeployment, WaitingForFlank, CoverFlank }
        private ReefStep reefStep;
        private int firstCrew = -1, flankCrew = -1;
        private int startingBestWave, startingBestHull, startingRenown;
        private string message = Guidance;

        public PirateDefenseRun Run { get; private set; }
        public int SelectedCard => selected;
        private int GuideCard => reefStep == ReefStep.FirstDeployment ? firstCrew : reefStep == ReefStep.CoverFlank ? flankCrew : -1;
        private Vector2Int GuideTile => new(reefStep == ReefStep.CoverFlank ? 1 : 0, PirateDefenseRun.HomeRow);
        private string GuidePrompt => reefStep switch
        {
            ReefStep.FirstDeployment => $"1/2  Deploy {Run.CrewCards[firstCrew].profile.DisplayName} on the gold tile.",
            ReefStep.WaitingForFlank => "Your pirate attacks automatically. Watch for the next raider.",
            ReefStep.CoverFlank => $"2/2  A raider is coming down lane 2. Deploy {Run.CrewCards[flankCrew].profile.DisplayName} on the gold tile.",
            _ => null
        };

        private void Start()
        {
            paint = new MaterialPropertyBlock();
            environment = GetComponentInChildren<PirateEnvironment>();
            voyageAudio = GetComponentInChildren<VoyageAudio>();
            if (combatMaterial != null) combat = new PirateCombatEffects(grid, transform, quad, combatMaterial);
            var white = Texture2D.whiteTexture;
            barSprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(.5f, .5f), white.width);
            for (int row = 0; row < BattleGrid.Rows; row++)
            for (int col = 0; col < BattleGrid.Columns; col++)
                tiles[row * BattleGrid.Columns + col] = MakeMarker("Deployment Marker", grid.GetCellAnchor(col, row), -200);
            var mission = VoyageCampaign.TakeSelection();
            Run = new PirateDefenseRun(roster, mission);
            for (int i = 0; i < Run.CrewCards.Count; i++)
            {
                if (Run.CrewCards[i].ability == BattleAbility.Call) firstCrew = i;
                if (Run.CrewCards[i].ability == BattleAbility.Chain) flankCrew = i;
            }
            environment?.ApplyVoyage(mission);
            hud.Bind(this, Run.CrewCards);
            Refresh();
            if (mission == null)
                hud.ShowOverlay("Rivals of the Seven Seas",
                    "Defend your ship across four lanes. Swipe and deploy cards on your side. Your pirates fight automatically. Stop enemies before they reach the hull.",
                    "Set Sail");
            else
                hud.ShowOverlay(mission.Name, $"{mission.Sea.Name}\n{mission.Brief}", "Set Sail");
        }

        private void OnDestroy()
        {
            if (barSprite != null) Destroy(barSprite);
        }

        private void OnApplicationQuit() => RecordProgress();

        internal void RecordProgress()
        {
            if (recorded || Run == null || Run.Phase == DefensePhase.Ready) return;
            recorded = true;
            VoyageProgress.Record(Run);
        }

        public void Continue()
        {
            if (switching) return;
            if (Run.ResupplyPending)
            {
                ChooseResupply(true);
                return;
            }
            if (Run.Phase == DefensePhase.Won)
            {
                switching = true;
                var next = VoyageCampaign.Get(Run.Mission.Index + 1);
                VoyageCampaign.Select(next);
                SceneManager.LoadSceneAsync(next == null ? HarborMenu.HarborScene : HarborMenu.BattleScene);
                return;
            }
            if (Run.Phase == DefensePhase.Lost)
            {
                foreach (var piece in pieces.Values)
                {
                    piece.actor.gameObject.SetActive(false);
                    Destroy(piece.actor.gameObject);
                }
                pieces.Clear();
                combat?.Reset();
                hud.ClearHullPulse();
                Run = new PirateDefenseRun(roster, Run.Mission);
                voyageAudio?.StartTheme();
            }
            if (Run.Phase != DefensePhase.Ready) return;
            Run.Begin();
            startingBestWave = VoyageProgress.BestWave;
            startingBestHull = Run.Mission == null ? 0 : VoyageProgress.BestHull(Run.Mission.Index);
            startingRenown = VoyageProgress.Renown;
            reefStep = Run.Mission?.Index == 0 && !VoyageProgress.ReefTrainingComplete && firstCrew >= 0 && flankCrew >= 0
                ? ReefStep.FirstDeployment : ReefStep.None;
            ended = recorded = false;
            selected = -1;
            tapPreview = null;
            message = Guidance;
            audioFx.PlayOneShot(waveBell, .65f);
            hud.HideOverlay();
            Refresh();
        }

        internal void ChooseResupply(bool repair)
        {
            if (!Run.ChooseResupply(repair)) return;
            message = repair ? "Repairs complete. Hold the next wave." : "Energy recovers faster during wave 3.";
            hud.HideOverlay();
            Refresh();
        }

        public void SelectCard(int card)
        {
            if (dragged >= 0 || Run.Phase != DefensePhase.Playing || Run.ResupplyPending ||
                (uint)card >= Run.CrewCards.Count || !AllowsCard(card)) return;
            if (selected == card)
            {
                selected = -1;
                message = Guidance;
            }
            else if (Run.CardReady(card))
            {
                selected = card;
                var unit = Run.CrewCards[card];
                message = $"{unit.profile.DisplayName} · Tap a cyan tile to preview its attack range.";
                audioFx.PlayOneShot(orderSound, .62f);
            }
            else
            {
                selected = -1;
                message = Run.InPlay(card) ? "That pirate is already at sea." :
                    Run.Cooldown(card) > 0 ? "That pirate is recovering." : "Wait for more Energy.";
            }
            tapPreview = null;
            Refresh();
        }

        public void TapCell(Vector2Int cell)
        {
            if (dragged >= 0 || selected < 0 || !CanDrop(selected, cell)) return;
            if (GuideCard >= 0 || tapPreview == cell) DeployCard(selected, cell);
            else
            {
                tapPreview = cell;
                message = "Blue markers show attack range. Tap the gold tile again to deploy.";
                Refresh();
            }
        }

        internal bool BeginCardDrag(int card)
        {
            if (Time.timeScale <= 0 || Run.ResupplyPending || !AllowsCard(card) || !Run.CardReady(card)) return false;
            selected = -1;
            tapPreview = null;
            dragged = card;
            audioFx.PlayOneShot(orderSound, .62f);
            Refresh();
            return true;
        }

        internal bool PreviewCardDrop(Vector2Int? cell)
        {
            if (dragged < 0) return false;
            if (dropPreview != cell)
            {
                dropPreview = cell;
                Refresh();
            }
            return cell.HasValue && CanDrop(dragged, cell.Value);
        }

        internal void EndCardDrag(Vector2Int? cell)
        {
            if (dragged < 0) return;
            int card = dragged;
            dragged = -1;
            dropPreview = null;
            if (cell.HasValue && CanDrop(card, cell.Value)) DeployCard(card, cell.Value);
            else Refresh();
        }

        private bool AllowsCard(int card) => reefStep == ReefStep.None || card == GuideCard;

        private bool CanDrop(int card, Vector2Int cell) => Time.timeScale > 0 && !Run.ResupplyPending && AllowsCard(card) &&
            (GuideCard < 0 || cell == GuideTile) && Run.CardReady(card) && PirateDefenseRun.Home(cell) && Run.At(cell) == null;

        private void DeployCard(int card, Vector2Int cell)
        {
            if (reefStep != ReefStep.None && !CanDrop(card, cell)) return;
            events.Clear();
            var choice = Run.CrewCards[card];
            if (!Run.Deploy(card, cell, events))
            {
                message = !PirateDefenseRun.Home(cell) ? "Deploy on the four cyan rows nearest your ship." :
                    Run.At(cell) != null ? "That tile is occupied." : "That card isn't ready.";
                Refresh();
                return;
            }
            message = $"{choice.profile.DisplayName} is defending lane {cell.x + 1}.";
            if (reefStep == ReefStep.FirstDeployment) reefStep = ReefStep.WaitingForFlank;
            else if (reefStep == ReefStep.CoverFlank)
            {
                reefStep = ReefStep.None;
                VoyageProgress.CompleteReefTraining();
                message = "Both lanes are covered. Watch for raiders in the other lanes.";
            }
            selected = -1;
            tapPreview = null;
            Deliver();
            audioFx.PlayOneShot(orderSound, .8f);
            Refresh();
        }

        private void Update()
        {
            if (Run == null || Run.Phase != DefensePhase.Playing || Time.timeScale <= 0 || Run.ResupplyPending ||
                GuideCard >= 0) return;
            events.Clear();
            Run.Tick(Time.deltaTime, events);
            Deliver();
            if (Run.Phase != DefensePhase.Playing && !ended)
            {
                ended = true;
                var mission = Run.Mission;
                bool won = Run.Phase == DefensePhase.Won;
                bool firstClear = won && !VoyageProgress.IsCleared(mission.Index);
                RecordProgress();
                selected = -1;
                int seconds = Mathf.FloorToInt(Run.Elapsed);
                if (won)
                {
                    message = "Mission complete.";
                    audioFx.PlayOneShot(waveBell, .8f);
                    string reward = firstClear ? $"\n+{mission.Reward} Renown" : "";
                    string medal = startingBestHull >= VoyageProgress.GoldMedalHull ?
                        $"Gold medal · Best: {VoyageProgress.BestHull(mission.Index)} hull" :
                        Run.Hull >= VoyageProgress.GoldMedalHull ? "Gold medal earned" :
                        $"Finish with {VoyageProgress.GoldMedalHull - Run.Hull} more hull for gold";
                    string milestone = startingRenown < VoyageProgress.PennantRenown && VoyageProgress.HasPennant
                        ? "Unlocked the admiral’s pennant"
                        : VoyageProgress.PennantProgress;
                    hud.ShowOverlay("Mission complete", $"{mission.Name} · {Run.Hull} hull{reward}\n{medal}\n{milestone}",
                        mission.Index + 1 < VoyageCampaign.Count ? "Next Mission" : "Harbor");
                }
                else
                {
                    message = Run.Hull == 0 ? "Your ship was lost." : "Mission failed.";
                    voyageAudio?.PlayDefeat();
                    string summary = mission == null ?
                        EndlessResult(seconds) : $"{Run.Defeated} of {mission.Defeats} defeated · {Run.Hull} hull remaining\n" +
                        (startingBestHull > 0 ? $"Best clear: {startingBestHull} hull. Gold at {VoyageProgress.GoldMedalHull}." : mission.Brief);
                    hud.ShowOverlay(Run.Hull == 0 ? "Ship lost" : "Mission failed", summary, "Sail Again");
                }
                Refresh();
                return;
            }
            if (events.Count != 0 || Time.unscaledTime >= nextHud)
            {
                nextHud = Time.unscaledTime + .18f;
                Refresh();
            }
        }

        private string EndlessResult(int seconds)
        {
            int best = VoyageProgress.BestWave;
            string next = Run.Wave > startingBestWave ? "New personal best" : Run.Wave == best ? "Personal best matched" :
                $"{best - Run.Wave} {(best - Run.Wave == 1 ? "wave" : "waves")} from your best";
            return $"Reached wave {Run.Wave} in {seconds / 60:00}:{seconds % 60:00} · {Run.Defeated} defeated\n{next}\nNext target: Wave {best + 1}";
        }

        private void Deliver()
        {
            bool reducedMotion = VoyageSettings.ReducedMotion;
            foreach (var change in events)
            {
                if (change.Kind == DefenseEventKind.Wave)
                {
                    message = $"Wave {Run.Wave}. Stronger enemies are coming faster.";
                    audioFx.PlayOneShot(waveBell, .7f);
                    if (Run.Wave == 3) voyageAudio?.StartHeavySeas();
                    if (Run.ResupplyPending)
                    {
                        selected = -1;
                        hud.ShowResupply(Run.ResupplyRepair);
                    }
                    combat?.Wave(grid.transform.position + Vector3.back * .14f);
                    continue;
                }
                if (change.Kind is DefenseEventKind.Spawn or DefenseEventKind.Revive)
                {
                    Show(change.Unit, change.Kind == DefenseEventKind.Revive);
                    if (!change.Unit.Crew && reefStep == ReefStep.WaitingForFlank && change.Cell.x == 1)
                        reefStep = ReefStep.CoverFlank;
                    if (Run.Mission?.IsBellEncounter == true && change.Kind == DefenseEventKind.Spawn &&
                        change.Unit.Spec.ability == BattleAbility.Bell)
                        message = "Bell Diver incoming. Focus that lane before it can revive the fallen.";
                    continue;
                }
                if (!pieces.TryGetValue(change.Unit, out var piece)) continue;
                switch (change.Kind)
                {
                    case DefenseEventKind.Move:
                        piece.start = piece.actor.transform.position;
                        piece.movingUntil = Time.time + .32f;
                        piece.actor.Play(PiratePose.Move);
                        if (!reducedMotion) combat?.Wake(piece.start);
                        break;
                    case DefenseEventKind.Windup:
                        piece.movingUntil = 0;
                        piece.art.sortingOrder = 28 + change.Unit.Cell.y;
                        piece.windupUntil = Time.time + change.Windup;
                        piece.actor.Play(PiratePose.Attack);
                        combat?.Windup(change.Unit, change.Cell, change.Windup);
                        break;
                    case DefenseEventKind.Attack:
                        piece.windupUntil = 0;
                        combat?.Impact(change.Unit, change.Cell);
                        audioFx.PlayOneShot(change.Unit.Spec.ability is BattleAbility.Chain or BattleAbility.Keg or BattleAbility.Broadside
                            ? blastSound : clashSound, .46f);
                        break;
                    case DefenseEventKind.Hit:
                        combat?.Hit(change.Cell, change.Amount == 0, false);
                        if (change.Amount > 0)
                        {
                            combat?.ShowDamage(change.Cell, change.Amount, change.Unit.Crew);
                            piece.hitUntil = Time.time + .18f;
                            if (piece.windupUntil <= Time.time || change.Unit.ImpactAt == 0)
                                piece.actor.Play(PiratePose.Hurt);
                        }
                        break;
                    case DefenseEventKind.Restore:
                        combat?.Restore(change.Cell);
                        break;
                    case DefenseEventKind.Death:
                        piece.movingUntil = 0;
                        piece.windupUntil = 0;
                        piece.actor.Play(PiratePose.Death);
                        piece.goneAt = Time.time + .8f;
                        combat?.Hit(change.Cell, false, true);
                        combat?.ShowDamage(change.Cell, change.Amount, change.Unit.Crew);
                        break;
                    case DefenseEventKind.Breach:
                        piece.movingUntil = 0;
                        piece.actor.Play(PiratePose.Attack);
                        piece.goneAt = Time.time + .58f;
                        var hull = CellPosition(change.Cell) + Vector3.down * (.25f * grid.CellSize.y) + Vector3.back * .08f;
                        combat?.Breach(hull, change.Amount);
                        hud.PulseHull();
                        if (!reducedMotion) environment?.ShakeCrewShip(change.Amount >= 4 || Run.Hull <= 5);
                        audioFx.PlayOneShot(blastSound, .85f);
                        message = $"Lane {change.Cell.x + 1} breached. Deploy a defender there.";
                        break;
                }
            }
        }

        private void Show(DefenseUnit unit, bool revived)
        {
            var actor = Instantiate(unit.Spec.profile.UnitPrefab, transform);
            actor.name = unit.Spec.profile.DisplayName;
            var unitArt = actor.GetComponent<SpriteRenderer>();
            if (unitFlashMaterial != null) unitArt.sharedMaterial = unitFlashMaterial;
            unitArt.sortingOrder = 28 + unit.Cell.y;
            actor.transform.position = CellPosition(unit.Cell);
            pieces.Add(unit, new Piece {
                actor = actor,
                art = unitArt,
                visualHealth = unit.Health,
                riseUntil = revived ? Time.time + ReviveDuration : 0,
                healthBack = MakeBar("Health back", actor.transform, new Color32(8, 17, 22, 236), 55),
                health = MakeBar("Health", actor.transform, unit.Crew ? Sail : Threat, 56)
            });
            if (revived) combat?.Revive(unit.Cell);
            else combat?.Deployment(unit.Cell, unit.Crew);
        }

        private SpriteRenderer MakeBar(string name, Transform parent, Color color, int order)
        {
            var bar = new GameObject(name, typeof(SpriteRenderer));
            bar.transform.SetParent(parent, false);
            var art = bar.GetComponent<SpriteRenderer>();
            art.sprite = barSprite;
            art.color = color;
            art.sortingOrder = order;
            return art;
        }

        private Vector3 CellPosition(Vector2Int cell) => grid.GetCellAnchor(cell.x, cell.y).position +
            new Vector3(0, -grid.CellSize.y * .33f, -.06f);

        private void LateUpdate()
        {
            if (Run == null) return;
            var cell = grid.CellSize;
            bool reducedMotion = VoyageSettings.ReducedMotion;
            expired.Clear();
            foreach (var (unit, piece) in pieces)
            {
                if (piece.goneAt > 0 && Time.time >= piece.goneAt)
                {
                    expired.Add(unit);
                    continue;
                }
                var position = CellPosition(unit.Cell);
                if (piece.movingUntil > 0)
                {
                    float t = Mathf.Clamp01(1 - (piece.movingUntil - Time.time) / .32f);
                    position = Vector3.Lerp(piece.start, position, t * t * (3 - 2 * t));
                    if (t >= 1)
                    {
                        piece.movingUntil = 0;
                        piece.actor.Play(PiratePose.Idle);
                        piece.art.sortingOrder = 28 + unit.Cell.y;
                    }
                }
                float hit = Mathf.Clamp01((piece.hitUntil - Time.time) / .18f);
                if (!reducedMotion) position.y += (unit.Crew ? -.11f : .11f) * cell.y * hit;
                float spirit = Mathf.Clamp01((piece.riseUntil - Time.time) / ReviveDuration);
                if (!reducedMotion) position.y -= .26f * cell.y * spirit * spirit;
                piece.actor.transform.position = position;
                float charge = Mathf.Clamp01((piece.windupUntil - Time.time) * 3);
                float alpha = piece.goneAt > 0 ? Mathf.Clamp01((piece.goneAt - Time.time) / .24f) : 1;
                if (unitFlashMaterial != null)
                {
                    paint.Clear();
                    paint.SetFloat(HitId, hit * (reducedMotion ? .38f : 1));
                    paint.SetFloat(ChargeId, charge);
                    paint.SetFloat(FadeId, alpha * (1 - .62f * spirit));
                    paint.SetFloat(SpiritId, spirit);
                    piece.art.SetPropertyBlock(paint);
                }
                piece.visualHealth = Mathf.MoveTowards(piece.visualHealth, unit.Health, Time.deltaTime * 18);
                float width = .425f * piece.visualHealth / unit.MaxHealth;
                piece.healthBack.transform.localPosition = new Vector3(0, -.045f, -.015f);
                piece.healthBack.transform.localScale = new Vector3(.46f, .055f, 1);
                piece.health.transform.localPosition = new Vector3(-.2125f + width * .5f, -.045f, -.02f);
                piece.health.transform.localScale = new Vector3(width, .026f, 1);
                piece.health.enabled = piece.healthBack.enabled = unit.Alive;
            }
            foreach (var unit in expired)
            {
                Destroy(pieces[unit].actor.gameObject);
                pieces.Remove(unit);
            }
            foreach (var art in tiles)
                if (art.enabled) art.transform.localScale = new Vector3(cell.x, cell.y, 1);
            bool warning = combat?.Draw(Time.time, reducedMotion) ?? false;
            grid.SetWarningDim(warning && Run.Phase == DefensePhase.Playing);
        }

        private MeshRenderer MakeMarker(string name, Transform parent, int order)
        {
            var marker = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            marker.transform.SetParent(parent, false);
            marker.GetComponent<MeshFilter>().sharedMesh = quad;
            var art = marker.GetComponent<MeshRenderer>();
            art.sharedMaterial = markerMaterial;
            art.sortingOrder = order;
            art.enabled = false;
            return art;
        }

        private void Tint(MeshRenderer art, Color color, bool target, float preview, bool reducedMotion)
        {
            art.enabled = color.a > 0;
            if (!art.enabled) return;
            paint.Clear();
            paint.SetColor(TintId, color);
            paint.SetFloat(BurstId, 0);
            paint.SetFloat(TargetId, target ? 1 : 0);
            paint.SetFloat(PreviewId, preview);
            paint.SetFloat(MotionId, reducedMotion ? 0 : 1);
            art.SetPropertyBlock(paint);
        }

        private void Refresh()
        {
            int activeCard = dragged >= 0 ? dragged : selected;
            bool ready = activeCard >= 0 && Run.CardReady(activeCard) && !Run.ResupplyPending;
            bool reducedMotion = VoyageSettings.ReducedMotion;
            hud.Render(Run, activeCard, GuidePrompt ?? (dragged >= 0 ? "Release on a cyan tile to deploy." : message), GuideCard);
            var origin = dragged >= 0 ? dropPreview : GuideCard >= 0 ? GuideTile : tapPreview;
            bool showsRange = ready && origin.HasValue && CanDrop(activeCard, origin.Value);
            var aim = origin.GetValueOrDefault();
            int reach = showsRange ? Run.CrewCards[activeCard].reach : 0;
            int splash = showsRange ? PirateDefenseRun.SplashRadius(Run.CrewCards[activeCard].ability) : 0;
            for (int row = 0; row < BattleGrid.Rows; row++)
            for (int col = 0; col < BattleGrid.Columns; col++)
            {
                var cell = new Vector2Int(col, row);
                var occupant = Run.At(cell);
                Color color = Color.clear;
                bool target = (dragged >= 0 && dropPreview == cell) || (dragged < 0 && tapPreview == cell);
                float preview = 0;
                if (Run.Phase == DefensePhase.Playing)
                {
                    if (GuideCard >= 0 && GuideTile == cell)
                    {
                        color = GuideGold;
                        target = true;
                    }
                    else if (target)
                        color = CanDrop(activeCard, cell) ? dragged >= 0 ? DropReady : GuideGold : DropBlocked;
                    else if (showsRange && row < aim.y && row >= aim.y - reach && Mathf.Abs(col - aim.x) <= splash)
                    {
                        color = RangeBlue;
                        preview = col == aim.x ? 1 : .5f;
                    }
                    else if (row > 0 && row <= PirateDefenseRun.HomeRow && occupant == null &&
                        Run.At(cell + Vector2Int.down) is { Crew: false })
                    {
                        color = GuideGold;
                        preview = 2;
                    }
                    else if (ready && GuideCard < 0 && CanDrop(activeCard, cell))
                        color = Sail;
                    else if (row >= 6 && occupant != null && !occupant.Crew)
                        color = Threat;
                }
                Tint(tiles[row * BattleGrid.Columns + col], color, target, preview, reducedMotion);
            }
        }
    }
}

