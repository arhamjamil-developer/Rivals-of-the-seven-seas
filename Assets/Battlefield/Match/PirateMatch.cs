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
        private static readonly int MotionId = Shader.PropertyToID("_Motion");
        private static readonly int HitId = Shader.PropertyToID("_Hit");
        private static readonly int ChargeId = Shader.PropertyToID("_Charge");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly Color Threat = new Color32(247, 75, 86, 214);
        private static readonly Color Sail = new Color32(65, 224, 239, 217);
        private static readonly Color DropReady = new Color32(123, 255, 209, 255);
        private static readonly Color DropBlocked = new Color32(255, 110, 93, 255);
        private const string Guidance = "Drag a crew card onto a cyan tile, or tap a card and then a tile.";

        private sealed class Piece
        {
            public PirateUnitAnimator actor;
            public SpriteRenderer art, healthBack, health;
            public Vector3 start;
            public float movingUntil, goneAt, hitUntil, windupUntil, visualHealth;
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
        private Vector2Int? dropPreview;
        private float nextHud;
        private bool ended, recorded, switching;
        private string message = Guidance;

        public PirateDefenseRun Run { get; private set; }
        public int SelectedCard => selected;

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
                Run = new PirateDefenseRun(roster, Run.Mission);
                voyageAudio?.StartTheme();
            }
            if (Run.Phase != DefensePhase.Ready) return;
            Run.Begin();
            ended = recorded = false;
            selected = -1;
            message = Guidance;
            audioFx.PlayOneShot(waveBell, .65f);
            hud.HideOverlay();
            Refresh();
        }

        public void SelectCard(int card)
        {
            if (dragged >= 0 || Run.Phase != DefensePhase.Playing || (uint)card >= Run.CrewCards.Count) return;
            if (selected == card)
            {
                selected = -1;
                message = Guidance;
            }
            else if (Run.CardReady(card))
            {
                selected = card;
                var unit = Run.CrewCards[card];
                message = $"{unit.profile.DisplayName} · {unit.profile.SignatureName}. Tap a cyan tile.";
                audioFx.PlayOneShot(orderSound, .62f);
            }
            else
            {
                selected = -1;
                message = Run.InPlay(card) ? "That pirate is already at sea." :
                    Run.Cooldown(card) > 0 ? "That pirate is recovering." : "Wait for more Energy.";
            }
            Refresh();
        }

        public void TapCell(Vector2Int cell)
        {
            if (dragged < 0 && selected >= 0 && Run.Phase == DefensePhase.Playing) DeployCard(selected, cell);
        }

        internal bool BeginCardDrag(int card)
        {
            if (Time.timeScale <= 0 || !Run.CardReady(card)) return false;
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

        private bool CanDrop(int card, Vector2Int cell) =>
            Time.timeScale > 0 && Run.CardReady(card) && PirateDefenseRun.Home(cell) && Run.At(cell) == null;

        private void DeployCard(int card, Vector2Int cell)
        {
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
            selected = -1;
            Deliver();
            audioFx.PlayOneShot(orderSound, .8f);
            Refresh();
        }

        private void Update()
        {
            if (Run == null || Run.Phase != DefensePhase.Playing) return;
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
                    hud.ShowOverlay("Mission complete", $"{mission.Name}\n{Run.Defeated} defeated · {Run.Hull} hull remaining{reward}",
                        mission.Index + 1 < VoyageCampaign.Count ? "Next Mission" : "Harbor");
                }
                else
                {
                    message = Run.Hull == 0 ? "Your ship was lost." : "Mission failed.";
                    voyageAudio?.PlayDefeat();
                    string summary = mission == null ?
                        $"Reached wave {Run.Wave} in {seconds / 60:00}:{seconds % 60:00}. Enemies defeated: {Run.Defeated}." :
                        $"{Run.Defeated} of {mission.Defeats} defeated · {Run.Hull} hull remaining\n{mission.Brief}";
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
                    combat?.Wave(grid.transform.position + Vector3.back * .14f);
                    continue;
                }
                if (change.Kind == DefenseEventKind.Spawn)
                {
                    Show(change.Unit);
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
                        var hull = CellPosition(change.Cell) + Vector3.down * (.71f * grid.CellSize.y);
                        combat?.Breach(hull, change.Amount);
                        if (!reducedMotion) environment?.ShakeCrewShip();
                        audioFx.PlayOneShot(blastSound, .85f);
                        message = $"Lane {change.Cell.x + 1} breached. Deploy a defender there.";
                        break;
                }
            }
        }

        private void Show(DefenseUnit unit)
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
                healthBack = MakeBar("Health back", actor.transform, new Color32(8, 17, 22, 236), 55),
                health = MakeBar("Health", actor.transform, unit.Crew ? Sail : Threat, 56)
            });
            combat?.Deployment(unit.Cell, unit.Crew);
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
                piece.actor.transform.position = position;
                float charge = Mathf.Clamp01((piece.windupUntil - Time.time) * 3);
                float alpha = piece.goneAt > 0 ? Mathf.Clamp01((piece.goneAt - Time.time) / .24f) : 1;
                if (unitFlashMaterial != null)
                {
                    paint.Clear();
                    paint.SetFloat(HitId, hit * (reducedMotion ? .38f : 1));
                    paint.SetFloat(ChargeId, charge);
                    paint.SetFloat(FadeId, alpha);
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
            combat?.Draw(Time.time, reducedMotion);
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

        private void Tint(MeshRenderer art, Color color, bool target, bool reducedMotion)
        {
            art.enabled = color.a > 0;
            if (!art.enabled) return;
            paint.Clear();
            paint.SetColor(TintId, color);
            paint.SetFloat(BurstId, 0);
            paint.SetFloat(TargetId, target ? 1 : 0);
            paint.SetFloat(MotionId, reducedMotion ? 0 : 1);
            art.SetPropertyBlock(paint);
        }

        private void Refresh()
        {
            int activeCard = dragged >= 0 ? dragged : selected;
            bool ready = activeCard >= 0 && Run.CardReady(activeCard);
            bool reducedMotion = VoyageSettings.ReducedMotion;
            hud.Render(Run, activeCard, dragged >= 0 ? "Release to deploy on the marked tile." : message);
            for (int row = 0; row < BattleGrid.Rows; row++)
            for (int col = 0; col < BattleGrid.Columns; col++)
            {
                var cell = new Vector2Int(col, row);
                var occupant = Run.At(cell);
                Color color = Color.clear;
                bool target = dragged >= 0 && dropPreview == cell;
                if (Run.Phase == DefensePhase.Playing)
                {
                    if (target)
                        color = CanDrop(dragged, cell) ? DropReady : DropBlocked;
                    else if (ready && PirateDefenseRun.Home(cell) && occupant == null)
                        color = Sail;
                    else if (row >= 6 && occupant != null && !occupant.Crew)
                        color = Threat;
                }
                Tint(tiles[row * BattleGrid.Columns + col], color, target, reducedMotion);
            }
        }
    }
}

