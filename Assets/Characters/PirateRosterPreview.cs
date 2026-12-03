using System;
using Rivals.Harbor;
using Rivals.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DeviceScreen = UnityEngine.Device.Screen;

namespace Rivals.Characters
{
    public sealed class PirateRosterPreview : MonoBehaviour
    {
        [SerializeField] private PirateUnitProfile[] roster;
        [SerializeField] private PirateUnitAnimator[] pieces;
        [SerializeField] private PirateCardView card;
        [SerializeField] private Text signatureName;
        [SerializeField] private Text signatureDescription;
        [SerializeField] private Text page;
        [SerializeField] private Button previous;
        [SerializeField] private Button next;
        [SerializeField] private Button crew;
        [SerializeField] private Button enemies;
        [SerializeField] private Button[] poses;
        [SerializeField] private RectTransform safeAreaRoot;
        [SerializeField] private RectTransform dock;
        [SerializeField] private RectTransform cardSlot;
        [SerializeField] private RectTransform controls;

        private int currentIndex;
        private Rect previousSafeArea;
        private Vector2Int previousSize;
        private static bool showGuideNext;
        [SerializeField] private RectTransform guide, tabs, harborButton;
        [SerializeField] private Button crewTab, guideTab, practice;

        public PirateUnitProfile DisplayedUnit => roster[currentIndex];
        public static void OpenGuideNext(bool showGuide) => showGuideNext = showGuide;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEntry() => showGuideNext = false;

        private void Start()
        {
            previous.onClick.AddListener(() => Select((currentIndex + roster.Length - 1) % roster.Length));
            next.onClick.AddListener(() => Select((currentIndex + 1) % roster.Length));
            crew.onClick.AddListener(() => SelectFaction(PirateFaction.Crew));
            enemies.onClick.AddListener(() => SelectFaction(PirateFaction.Enemy));
            if (!guide || !practice) BuildFieldGuide();
            crewTab.onClick.AddListener(() => ShowGuide(false));
            guideTab.onClick.AddListener(() => ShowGuide(true));
            practice.onClick.AddListener(() =>
            {
                practice.interactable = false;
                VoyageCampaign.SelectPractice();
                SceneManager.LoadSceneAsync(HarborMenu.BattleScene);
            });
            for (int index = 0; index < poses.Length; index++)
            {
                var pose = (PiratePose)index;
                poses[index].onClick.AddListener(() => pieces[currentIndex].Play(pose));
            }

            for (int index = 0; index < pieces.Length; index++)
                pieces[index].SetHighlighted(index == currentIndex);
            ShowGuide(showGuideNext);
            showGuideNext = false;
            Select(0);
            RefreshLayout();
        }

        private void LateUpdate()
        {
            RefreshLayout();
        }

        private void SelectFaction(PirateFaction faction)
        {
            int index = Array.FindIndex(roster, unit => unit.Faction == faction);
            if (index >= 0)
                Select(index);
        }

        private void Select(int index)
        {
            if (index != currentIndex)
            {
                pieces[currentIndex].Play(PiratePose.Idle);
                pieces[currentIndex].SetHighlighted(false);
                currentIndex = index;
            }

            pieces[currentIndex].SetHighlighted(true);
            var unit = DisplayedUnit;
            card.Bind(unit);
            signatureName.text = unit.SignatureName;
            signatureDescription.text = unit.SignatureDescription;
            page.text = $"{index + 1} / {roster.Length}";
            crew.interactable = unit.Faction != PirateFaction.Crew;
            enemies.interactable = unit.Faction != PirateFaction.Enemy;
        }

        private void BuildFieldGuide()
        {
            foreach (var button in dock.GetComponentsInChildren<Button>(true))
                RivalsUiTheme.StyleButton(button);
            RivalsUiTheme.Plate(dock);
            var back = GetComponentInChildren<ReturnToHarbor>(true);
            if (back)
            {
                harborButton = (RectTransform)back.transform;
                RivalsUiTheme.StyleButton(back.GetComponent<Button>());
            }
            RivalsUiTheme.UseDisplay(signatureName);
            var font = signatureDescription.font;
            tabs = RivalsUiTheme.Box("Roster Tabs", safeAreaRoot, 0, 0, 1, 1);
            crewTab = RivalsUiTheme.Action(RivalsUiTheme.Box("Crew Roster Tab", tabs, 0, 0, .485f, 1), "Crew Roster", font, false);
            guideTab = RivalsUiTheme.Action(RivalsUiTheme.Box("How to Play Tab", tabs, .515f, 0, 1, 1), "How to Play", font, false);

            guide = RivalsUiTheme.Box("How to Play", safeAreaRoot, 0, 0, 1, 1);
            RivalsUiTheme.Plate(guide);
            GuideText("Guide Title", "Defend Your Ship", .85f, .97f, 59, RivalsUiTheme.Cream, font, true);
            GuideRule("Deploy a pirate",
                "Drag a crew card onto an empty cyan tile. You can also tap a card, tap a tile to preview, then tap again to deploy.", .68f, font);
            GuideRule("Cover four lanes",
                "Pirates attack automatically. Use the range preview to see which tiles a pirate can reach, and cover lanes with incoming raiders.", .50f, font);
            GuideRule("Spend Energy wisely",
                "Energy refills on its own. A deployed pirate stays at sea, and a fallen pirate needs time to recover before you can redeploy.", .32f, font);
            GuideRule("Keep the hull afloat",
                "Raiders damage your ship if they reach it. You can spend 4 Energy on one emergency repair per run. Clear objectives in Seven Seas or survive waves in Endless.", .14f, font);
            practice = RivalsUiTheme.Action(RivalsUiTheme.Box("Practice Deployment", guide, .17f, .025f, .83f, .125f),
                "Practice Deployment", font, true, 38);
        }

        private void GuideRule(string title, string body, float bottom, Font font)
        {
            GuideText(title, title, bottom + .102f, bottom + .17f, 33, RivalsUiTheme.Gold, font, true);
            GuideText($"{title} Details", body, bottom + .014f, bottom + .104f, 27, RivalsUiTheme.Pale, font, false);
        }

        private void GuideText(string name, string caption, float bottom, float top, int size, Color color, Font font, bool display)
        {
            var area = RivalsUiTheme.Box(name, guide, .065f, bottom, .935f, top);
            RivalsUiTheme.Label(area, font, caption, size, color, TextAnchor.MiddleLeft, display);
        }

        private void ShowGuide(bool value)
        {
            guide.gameObject.SetActive(value);
            dock.gameObject.SetActive(!value);
            SelectTab(crewTab, !value);
            SelectTab(guideTab, value);
        }

        private static void SelectTab(Button tab, bool selected)
        {
            RivalsUiTheme.StyleButton(tab, selected);
            tab.GetComponentInChildren<Text>().color = selected ? RivalsUiTheme.Ink : RivalsUiTheme.Cream;
        }

        private void RefreshLayout()
        {
            var size = new Vector2Int(DeviceScreen.width, DeviceScreen.height);
            Rect safe = DeviceScreen.safeArea;
            if (size.x <= 0 || size.y <= 0 || (size == previousSize && safe == previousSafeArea))
                return;
            previousSize = size;
            previousSafeArea = safe;
            PlaceForViewport(size, safe);
        }

        private void PlaceForViewport(Vector2Int size, Rect safe)
        {
            Anchor(safeAreaRoot, safe.xMin / size.x, safe.yMin / size.y, safe.xMax / size.x, safe.yMax / size.y);
            if (safe.width > safe.height)
            {
                if (harborButton) Anchor(harborButton, .032f, .86f, .17f, .96f);
                Anchor(tabs, .39f, .86f, .71f, .96f);
                Anchor(guide, .22f, .075f, .78f, .835f);
                Anchor(dock, .735f, .055f, .98f, .945f);
                Anchor(cardSlot, .04f, .465f, .96f, .97f);
                Anchor(controls, .07f, .035f, .93f, .455f);
            }
            else
            {
                if (harborButton) Anchor(harborButton, .035f, .909f, .266f, .97f);
                Anchor(tabs, .295f, .909f, .965f, .97f);
                Anchor(guide, .049f, .16f, .951f, .85f);
                Anchor(dock, .045f, .022f, .955f, .315f);
                Anchor(cardSlot, .025f, .052f, .455f, .948f);
                Anchor(controls, .475f, .07f, .966f, .935f);
            }
        }

        private static void Anchor(RectTransform target, float left, float bottom, float right, float top)
        {
            target.anchorMin = new Vector2(left, bottom);
            target.anchorMax = new Vector2(right, top);
            target.offsetMin = Vector2.zero;
            target.offsetMax = Vector2.zero;
        }
    }
}
