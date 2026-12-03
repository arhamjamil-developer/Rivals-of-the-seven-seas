using System;
using Rivals.Harbor;
using Rivals.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Rivals.Battlefield
{
    [Serializable]
    internal sealed class PirateBattleInstruments : IDisposable
    {
        private static readonly int Mode = Shader.PropertyToID("_Mode");
        private static readonly int Size = Shader.PropertyToID("_Size");
        private static readonly int Value = Shader.PropertyToID("_Value");
        private static readonly int After = Shader.PropertyToID("_After");
        private static readonly int Segments = Shader.PropertyToID("_Segments");
        private static readonly int Recharge = Shader.PropertyToID("_Recharge");
        private static readonly int Pulse = Shader.PropertyToID("_Pulse");
        private static readonly int Motion = Shader.PropertyToID("_Motion");
        private static readonly int Critical = Shader.PropertyToID("_Critical");

        [SerializeField] private RectTransform bridge, hullDial, energyDial;
        [SerializeField] private Graphic hullGraphic, energyGraphic, frame;
        [SerializeField] private Text wave, hull, timer, route, goal, compassText, energy, recharge;
        [SerializeField] private Button compass;
        private BattleGrid board;
        private Material[] materials;
        private float trailingHull = PirateDefenseRun.MaxHull;
        private int nextTenth = -1, lastEnergy = -1, lastHull = -1, lastOrder = -1;
        private bool lastBoost, looking;
        private int shownWave = -1, shownTime = -1, shownDefeats = -1, shownMission = -2, shownBest = -1;
        private bool shownResupply;
        private int shownRally = -1;

        internal RectTransform HullFocus => hullDial;
        internal RectTransform EnergyFocus => energyDial;
        internal bool IsBuilt => bridge;

        internal PirateBattleInstruments(RectTransform safe, RectTransform deckStatus, Font body, Font waveFont,
            Material material, Button pause)
        {
            bridge = RivalsUiTheme.Box("Captain’s Instruments", safe, .03f, .896f, .97f, .99f);
            frame = Instrument(bridge, material, 0);

            var badge = RivalsUiTheme.Box("Wave Badge", bridge, .019f, .37f, .149f, .94f);
            RivalsUiTheme.Plate(badge);
            Label("Wave Label", badge, body, "WAVE", 20, RivalsUiTheme.Gold, .07f, .61f, .93f, .92f);
            wave = Label("Wave Number", badge, waveFont, "", 38, RivalsUiTheme.Cream, .06f, .05f, .94f, .64f);

            hullDial = RivalsUiTheme.Box("Hull Gauge", bridge, .164f, .36f, .708f, .945f);
            hull = Label("Hull Readout", hullDial, body, "", 26, RivalsUiTheme.Cream, .01f, .51f, .99f, .99f);
            hullGraphic = Instrument(RivalsUiTheme.Box("Hull Planks", hullDial, 0, .06f, 1, .53f),
                material, 1, PirateDefenseRun.MaxHull);

            var watch = RivalsUiTheme.Box("Watch", bridge, .729f, .37f, .875f, .94f);
            RivalsUiTheme.Plate(watch);
            Label("Time Label", watch, body, "TIME", 20, RivalsUiTheme.Gold, .07f, .62f, .93f, .92f);
            timer = Label("Battle Clock", watch, body, "", 30, RivalsUiTheme.Cream, .05f, .07f, .95f, .67f);

            if (pause)
            {
                var rect = (RectTransform)pause.transform;
                rect.SetParent(bridge, false);
                RivalsUiTheme.Place(rect, .89f, .39f, .979f, .917f);
                RivalsUiTheme.StyleButton(pause);
                var icon = pause.GetComponentInChildren<Text>();
                if (icon)
                {
                    icon.text = "Ⅱ";
                    icon.font = body;
                    icon.color = RivalsUiTheme.Cream;
                }
            }

            var orders = RivalsUiTheme.Box("Sailing Orders", bridge, .018f, .075f, .982f, .337f);
            var rail = orders.gameObject.AddComponent<Image>();
            rail.color = new Color32(6, 21, 30, 245);
            rail.raycastTarget = false;
            route = Label("Sea Name", orders, body, "", 24, RivalsUiTheme.Gold, .016f, .04f, .36f, .96f, TextAnchor.MiddleLeft);
            goal = Label("Battle Goal", orders, body, "", 23, RivalsUiTheme.Pale, .37f, .04f, .78f, .96f, TextAnchor.MiddleLeft);
            compass = RivalsUiTheme.Action(RivalsUiTheme.Box("Center Battle View", orders, .795f, .02f, .995f, .98f),
                "DRAG SEA", body, false, 21);
            compassText = compass.GetComponentInChildren<Text>();
            compassText.font = body;
            RivalsUiTheme.Place(compassText.rectTransform, .23f, .04f, .98f, .98f);
            RivalsUiTheme.Symbol(compass.transform, 0, .035f, .09f, .245f, .92f);
            compass.interactable = false;

            energyDial = RivalsUiTheme.Box("Energy Gauge", deckStatus, .015f, .025f, .422f, .975f);
            energy = Label("Energy Value", energyDial, body, "", 24, RivalsUiTheme.Cream, .02f, .52f, .55f, .985f, TextAnchor.MiddleLeft);
            recharge = Label("Energy Recharge", energyDial, body, "", 20, RivalsUiTheme.Pale, .56f, .52f, .985f, .985f, TextAnchor.MiddleRight);
            energyGraphic = Instrument(RivalsUiTheme.Box("Energy Gems", energyDial, .007f, .02f, .994f, .55f),
                material, 2, PirateDefenseRun.MaxEnergy);
        }

        internal void Bind(BattleGrid grid, Action center)
        {
            board = grid;
            compass.onClick.AddListener(() => center());
            materials = new[] { OwnMaterial(frame), OwnMaterial(hullGraphic), OwnMaterial(energyGraphic) };
        }

        private static Material OwnMaterial(Graphic graphic)
        {
            // Saved canvases share preview assets. Each match gets its own mutable gauge state.
            var source = graphic.material;
            if ((source.hideFlags & HideFlags.DontSave) != 0) return source;
            var instance = new Material(source) { hideFlags = HideFlags.DontSave };
            graphic.material = instance;
            return instance;
        }

        internal void Layout(bool landscape)
        {
            RivalsUiTheme.Place(bridge, .03f, landscape ? .868f : .896f, .97f, .99f);
            if (landscape)
            {
                RivalsUiTheme.Place(energy.rectTransform, .018f, .12f, .23f, .89f);
                RivalsUiTheme.Place(energyGraphic.rectTransform, .238f, .13f, .709f, .89f);
                RivalsUiTheme.Place(recharge.rectTransform, .726f, .12f, .986f, .89f);
            }
            else
            {
                RivalsUiTheme.Place(energy.rectTransform, .02f, .52f, .55f, .985f);
                RivalsUiTheme.Place(energyGraphic.rectTransform, .007f, .02f, .994f, .55f);
                RivalsUiTheme.Place(recharge.rectTransform, .56f, .52f, .985f, .985f);
            }
        }

        internal void Render(PirateDefenseRun run)
        {
            int seconds = Mathf.FloorToInt(run.Elapsed);
            int missionIndex = run.Mission?.Index ?? -1;
            int best = missionIndex < 0 ? VoyageProgress.BestWave : 0;
            if (shownWave == run.Wave && shownTime == seconds && shownDefeats == run.Defeated &&
                shownMission == missionIndex && shownBest == best && shownResupply == run.ResupplyPending &&
                shownRally == run.RallyProgress) return;
            if (shownWave != run.Wave) wave.text = run.Wave.ToString();
            if (shownTime != seconds) timer.text = $"{seconds / 60:00}:{seconds % 60:00}";
            shownWave = run.Wave;
            shownTime = seconds;
            shownDefeats = run.Defeated;
            shownMission = missionIndex;
            shownBest = best;
            shownResupply = run.ResupplyPending;
            shownRally = run.RallyProgress;
            string rally = $"  ·  Rally {run.RallyProgress}/{PirateDefenseRun.RallyGoal}";
            if (run.Mission is { } mission)
            {
                route.text = mission.Sea.Name + rally;
                int left = Mathf.Max(0, mission.Seconds - seconds);
                int defeats = Mathf.Min(run.Defeated, mission.Defeats);
                if (run.InOvertime)
                    goal.text = $"{defeats}/{mission.Defeats} sunk   •   OVERTIME {Mathf.CeilToInt(run.OvertimeRemaining)}s";
                else goal.text = mission.MinimumHull > 1
                    ? $"{defeats}/{mission.Defeats} sunk   •   {left}s   •   {mission.MinimumHull}+ hull"
                    : $"{defeats}/{mission.Defeats} sunk   •   Hold {left}s";
            }
            else
            {
                route.text = "Endless" + rally;
                int next = Mathf.Max(0, Mathf.CeilToInt(run.Wave * PirateDefenseRun.WaveLength - run.Elapsed));
                goal.text = run.ResupplyPending ? "Resupply" : best > 0 ? $"Best {best}   •   Next wave {next}s" : $"Next wave in {next}s";
            }
        }

        internal void Tick(PirateDefenseRun run, int preview, float pulse, bool canLook)
        {
            bool reduced = VoyageSettings.ReducedMotion;
            bool critical = run.Hull <= 5 || run.Mission is { MinimumHull: > 1 } mission && run.Hull <= mission.MinimumHull + 1;
            if (lastHull != run.Hull)
            {
                hull.text = critical ? $"CRITICAL  {run.Hull} / {PirateDefenseRun.MaxHull}" : $"HULL  {run.Hull} / {PirateDefenseRun.MaxHull}";
                hull.color = critical ? new Color32(255, 169, 124, 255) : RivalsUiTheme.Cream;
                lastHull = run.Hull;
            }
            trailingHull = reduced || run.Hull > trailingHull ? run.Hull : Mathf.MoveTowards(trailingHull, run.Hull, Time.deltaTime * 7);
            var hullMaterial = hullGraphic.material;
            hullMaterial.SetFloat(Value, run.Hull / (float)PirateDefenseRun.MaxHull);
            hullMaterial.SetFloat(After, trailingHull / PirateDefenseRun.MaxHull);
            hullMaterial.SetFloat(Pulse, reduced ? 0 : pulse);
            hullMaterial.SetFloat(Motion, reduced ? 0 : 1);
            hullMaterial.SetFloat(Critical, critical ? 1 : 0);

            bool full = run.Energy == PirateDefenseRun.MaxEnergy;
            int tenth = Mathf.CeilToInt(run.EnergyRechargeRemaining * 10);
            bool boosted = run.EnergyBoosted;
            if (lastEnergy != run.Energy)
                energy.text = $"ENERGY  {run.Energy} / {PirateDefenseRun.MaxEnergy}";
            if (nextTenth != tenth || lastEnergy != run.Energy || lastOrder != preview || lastBoost != boosted)
            {
                recharge.text = preview > 0 ? $"COST {preview}" : full ? "FULL" :
                    boosted ? $"FAST +1  {tenth * .1f:0.0}s" : $"+1 IN {tenth * .1f:0.0}s";
                recharge.color = preview > 0 ? RivalsUiTheme.Gold : RivalsUiTheme.Pale;
                lastEnergy = run.Energy;
                lastOrder = preview;
                lastBoost = boosted;
                nextTenth = tenth;
            }
            var energyMaterial = energyGraphic.material;
            energyMaterial.SetFloat(Value, run.Energy / (float)PirateDefenseRun.MaxEnergy);
            energyMaterial.SetFloat(After, Mathf.Max(0, run.Energy - preview) / (float)PirateDefenseRun.MaxEnergy);
            energyMaterial.SetFloat(Recharge, full ? 0 : run.EnergyRechargeProgress);

            bool away = board && board.ViewOffset.sqrMagnitude > .006f;
            if (looking != away)
            {
                looking = away;
                compassText.text = away ? "CENTER" : "DRAG SEA";
            }
            compass.interactable = away && canLook;
        }

        internal void SyncSizes()
        {
            SetSize(frame);
            SetSize(hullGraphic);
            SetSize(energyGraphic);
        }

        internal void ResetHull()
        {
            trailingHull = PirateDefenseRun.MaxHull;
        }

        public void Dispose()
        {
            if (materials == null) return;
            foreach (var material in materials) UnityEngine.Object.Destroy(material);
        }

        private static Graphic Instrument(RectTransform rect, Material source, float style, int divisions = 1)
        {
            var image = rect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            var material = new Material(source) { hideFlags = Application.isPlaying ? HideFlags.DontSave : HideFlags.None };
            material.SetFloat(Mode, style);
            material.SetFloat(Segments, divisions);
            image.material = material;
            return image;
        }

        private static void SetSize(Graphic graphic)
        {
            Vector2 size = graphic.rectTransform.rect.size;
            graphic.material.SetVector(Size, new Vector4(size.x, size.y));
        }

        private static Text Label(string name, Transform parent, Font font, string caption, int max, Color color,
            float left, float bottom, float right, float top, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var label = RivalsUiTheme.Label(RivalsUiTheme.Box(name, parent, left, bottom, right, top), font, caption, max, color, align);
            label.fontStyle = FontStyle.Bold;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            return label;
        }
    }
}
