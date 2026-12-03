using System;
using Rivals.Characters;
using Rivals.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Rivals.Battlefield
{
    internal sealed class PirateBattleTutorial : MonoBehaviour
    {
        private const float LessonDuration = 9;
        private readonly Vector3[] corners = new Vector3[4];
        private RectTransform safe, strip, targetCard, energy, hull, progress;
        private BattleGrid grid;
        private Vector2Int tile;
        private PirateTutorialShade shade;
        private Text heading, copy, section;
        private Button launch;
        private string objective;
        private bool practice, briefing;
        private float lessonStarted;
        private int previousStep = -1;

        internal void Build(RectTransform safeRoot, RectTransform cardSlot, RectTransform energyLabel, RectTransform hullLabel,
            BattleGrid board, Vector2Int tile, PirateCardView prefab, BattleUnitSpec card, PirateUnitProfile speaker, Font font,
            string objective, bool practice, Action start, Action exit)
        {
            safe = safeRoot;
            targetCard = cardSlot;
            energy = energyLabel;
            hull = hullLabel;
            grid = board;
            this.tile = tile;
            this.practice = practice;
            this.objective = objective;
            var shadeBox = RivalsUiTheme.Box("Spotlight", transform, 0, 0, 1, 1);
            shadeBox.gameObject.AddComponent<CanvasRenderer>();
            shade = shadeBox.gameObject.AddComponent<PirateTutorialShade>();
            shade.color = new Color32(1, 8, 15, 225);

            strip = RivalsUiTheme.Box("Captain’s Briefing", transform, 0, 0, 1, 1);
            RivalsUiTheme.Plate(strip);
            var portraitFrame = RivalsUiTheme.Box("Speaker Crest", strip, .024f, .32f, .195f, .93f);
            RivalsUiTheme.Plate(portraitFrame);
            var portrait = RivalsUiTheme.Box("Speaker Portrait", portraitFrame, .045f, .025f, .955f, .98f)
                .gameObject.AddComponent<Image>();
            portrait.sprite = speaker.Portrait;
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            Label("Speaker", font, speaker.DisplayName, 20, RivalsUiTheme.Cream, .022f, .205f, .19f, .32f, TextAnchor.MiddleCenter);

            section = Label("Lesson Step", font, "", 23, RivalsUiTheme.Gold, .219f, .78f, .77f, .94f);
            heading = Label("Lesson Title", font, "", 46, RivalsUiTheme.Cream, .218f, .54f, .78f, .79f, display: true);
            copy = Label("Lesson Instructions", font, "", 27, RivalsUiTheme.Pale, .221f, .23f, .775f, .57f);

            var sample = Instantiate(prefab, RivalsUiTheme.Box("Deployment Card", strip, .785f, .13f, .978f, .94f));
            sample.Bind(card.profile);
            sample.SetBattleDetails(card);
            sample.SetFooter($"{card.energy} ENERGY", RivalsUiTheme.Gold);
            var group = sample.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var rail = RivalsUiTheme.Box("Lesson Progress Track", strip, .22f, .13f, .77f, .163f);
            var railImage = rail.gameObject.AddComponent<Image>();
            railImage.color = new Color32(6, 17, 26, 255);
            railImage.raycastTarget = false;
            progress = RivalsUiTheme.Box("Lesson Progress", rail, 0, 0, 0, 1);
            var fill = progress.gameObject.AddComponent<Image>();
            fill.color = RivalsUiTheme.Gold;
            fill.raycastTarget = false;

            var back = RivalsUiTheme.Action(RivalsUiTheme.Box("Leave Briefing", strip, .031f, .037f, .19f, .208f),
                practice ? "Guide" : "Harbor", font, false, 24);
            back.onClick.AddListener(() => exit());
            launch = RivalsUiTheme.Action(RivalsUiTheme.Box("Start Battle", strip, .218f, .054f, .774f, .229f),
                practice ? "Finish Practice" : "Start Battle", font, true, 35);
            launch.onClick.AddListener(() => start());
            RenderStep(0);
        }

        internal void BeginBriefing()
        {
            briefing = true;
            lessonStarted = Time.unscaledTime;
            RenderStep(1);
        }

        private void LateUpdate()
        {
            Vector2 min = safe.anchorMin;
            Vector2 max = safe.anchorMax;
            bool landscape = safe.rect.width > safe.rect.height;
            float left = landscape ? .23f : .035f;
            float bottom = landscape ? .64f : .708f;
            float right = landscape ? .77f : .965f;
            float top = landscape ? .855f : .884f;
            RivalsUiTheme.Place(strip, Mathf.Lerp(min.x, max.x, left), Mathf.Lerp(min.y, max.y, bottom),
                Mathf.Lerp(min.x, max.x, right), Mathf.Lerp(min.y, max.y, top));

            if (!briefing)
            {
                shade.Focus(ScreenRect(targetCard), grid.CellScreenRect(tile), true);
                return;
            }

            float seconds = Time.unscaledTime - lessonStarted;
            int step = seconds >= LessonDuration ? 4 : 1 + Mathf.FloorToInt(seconds / 3);
            RenderStep(step);
            RivalsUiTheme.Place(progress, 0, 0, Mathf.Clamp01(seconds / LessonDuration), 1);
            Rect focus = step switch
            {
                1 => grid.CellScreenRect(tile),
                2 => ScreenRect(energy),
                3 => ScreenRect(hull),
                _ => default
            };
            shade.Focus(focus, default, false);
        }

        private Rect ScreenRect(RectTransform rect)
        {
            rect.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void RenderStep(int step)
        {
            if (previousStep == step) return;
            previousStep = step;
            section.text = step == 0 ? "DEPLOYMENT" : step == 4 ? "READY" : $"CAPTAIN’S BRIEFING  ·  {step}/3";
            (heading.text, copy.text) = step switch
            {
                0 => ("Drag a Card", "Drag the highlighted card from your hand to the gold tile, or tap the card and then the tile."),
                1 => ("Your Crew Is Ready", "Pirates attack on their own when a raider enters range."),
                2 => ("Watch Your Energy", "Energy refills over time. Spend it on crew for the lanes under pressure."),
                3 => ("Protect the Hull", "Raider breaches damage your ship. Cover each lane before they reach it."),
                _ => (practice ? "Practice Complete" : "Ready to Set Sail", practice ? "You’re ready to deploy crew in either mode." : objective)
            };
            launch.gameObject.SetActive(step == 4);
        }

        private Text Label(string name, Font font, string text, int size, Color color,
            float left, float bottom, float right, float top, TextAnchor alignment = TextAnchor.MiddleLeft, bool display = false)
        {
            return RivalsUiTheme.Label(RivalsUiTheme.Box(name, strip, left, bottom, right, top),
                font, text, size, color, alignment, display);
        }
    }
}
