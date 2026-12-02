using System;
using UnityEngine;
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

        public PirateUnitProfile DisplayedUnit => roster[currentIndex];

        private void Start()
        {
            previous.onClick.AddListener(() => Select((currentIndex + roster.Length - 1) % roster.Length));
            next.onClick.AddListener(() => Select((currentIndex + 1) % roster.Length));
            crew.onClick.AddListener(() => SelectFaction(PirateFaction.Crew));
            enemies.onClick.AddListener(() => SelectFaction(PirateFaction.Enemy));
            for (int index = 0; index < poses.Length; index++)
            {
                var pose = (PiratePose)index;
                poses[index].onClick.AddListener(() => pieces[currentIndex].Play(pose));
            }

            for (int index = 0; index < pieces.Length; index++)
                pieces[index].SetHighlighted(index == currentIndex);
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

        private void RefreshLayout()
        {
            var size = new Vector2Int(DeviceScreen.width, DeviceScreen.height);
            Rect safe = DeviceScreen.safeArea;
            if (size.x <= 0 || size.y <= 0 || (size == previousSize && safe == previousSafeArea))
                return;
            previousSize = size;
            previousSafeArea = safe;

            Anchor(safeAreaRoot, safe.xMin / size.x, safe.yMin / size.y, safe.xMax / size.x, safe.yMax / size.y);
            if (safe.width > safe.height)
            {
                Anchor(dock, .735f, .055f, .98f, .945f);
                Anchor(cardSlot, .04f, .465f, .96f, .97f);
                Anchor(controls, .07f, .035f, .93f, .455f);
            }
            else
            {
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
