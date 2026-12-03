using System.Collections.Generic;
using Rivals.Characters;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DeviceScreen = UnityEngine.Device.Screen;

namespace Rivals.Battlefield
{
    public sealed class PirateBattleHud : MonoBehaviour
    {
        [SerializeField] private RectTransform safeRoot, dock;
        [SerializeField] private ScrollRect deck;
        [SerializeField] private PirateCardView cardPrefab;
        [SerializeField] private Text wave, hull, elapsed, energy, message;
        [SerializeField] private Text objective;
        [SerializeField] private Image hullFill;
        [SerializeField] private Button confirm;
        [SerializeField] private GameObject overlay;
        [SerializeField] private Text overlayTitle, overlayText, overlayButton;

        private sealed class CardSlot
        {
            public RectTransform rect;
            public PirateCardView card;
            public Image rim;
            public Outline edge;
            public CanvasGroup canvas;
        }

        private readonly List<CardSlot> cards = new();
        private Vector2Int lastScreen;
        private Rect lastSafe;
        private float lastViewportWidth;
        private PirateMatch match;
        private RectTransform dragCanvas, dragCard;
        private PirateCardView dragView;
        private Outline dragRim;
        private int? dragPointer;
        private Button energyResupply;
        private Vector2 confirmMin, confirmMax;
        private const float HullPulseDuration = .30f;
        private float hullPulseUntil;
        private Color hullColor;

        internal bool IsDraggingCard => dragPointer.HasValue;

        public void Bind(PirateMatch match, IReadOnlyList<BattleUnitSpec> deckUnits)
        {
            this.match = match;
            confirm.onClick.AddListener(match.Continue);
            var confirmRect = (RectTransform)confirm.transform;
            confirmMin = confirmRect.anchorMin;
            confirmMax = confirmRect.anchorMax;
            energyResupply = Instantiate(confirm, confirm.transform.parent);
            energyResupply.name = "Energy Resupply";
            energyResupply.onClick = new Button.ButtonClickedEvent();
            energyResupply.onClick.AddListener(() => match.ChooseResupply(false));
            energyResupply.GetComponentInChildren<Text>().text = "Faster Energy";
            energyResupply.gameObject.SetActive(false);
            for (int index = 0; index < deckUnits.Count; index++)
            {
                int cardIndex = index;
                var profile = deckUnits[index].profile;
                var slot = Box("Card - " + profile.DisplayName, deck.content, 0, 0, 1, 1);
                var backdrop = slot.gameObject.AddComponent<Image>();
                backdrop.color = new Color32(25, 46, 63, 255);
                var edge = slot.gameObject.AddComponent<Outline>();
                edge.effectDistance = new Vector2(2, -2);
                var group = slot.gameObject.AddComponent<CanvasGroup>();
                var button = slot.gameObject.AddComponent<Button>();
                button.targetGraphic = backdrop;
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => match.SelectCard(cardIndex));
                slot.gameObject.AddComponent<PirateCardDrag>().Bind(this, deck, cardIndex);

                var socket = Box("Card Art", slot, .022f, .025f, .978f, .975f);
                var card = Instantiate(cardPrefab, socket);
                card.Bind(profile);
                AddRoleIcon(slot, deckUnits[index].ability);
                cards.Add(new CardSlot { rect = slot, card = card, rim = backdrop, edge = edge, canvas = group });
            }
            ApplyLayout();
        }

        private void AddRoleIcon(RectTransform slot, BattleAbility ability)
        {
            var badge = Box("Crew Role", slot, .07f, .72f, .26f, .91f);
            var plate = badge.gameObject.AddComponent<Image>();
            plate.color = new Color32(12, 32, 43, 235);
            plate.raycastTarget = false;
            var text = Box("Role Icon", badge, 0, 0, 1, 1).gameObject.AddComponent<Text>();
            text.font = message.font;
            text.alignment = TextAnchor.MiddleCenter;
            text.resizeTextForBestFit = true;
            text.resizeTextMaxSize = 30;
            text.resizeTextMinSize = 7;
            text.raycastTarget = false;
            (text.text, text.color) = ability switch
            {
                BattleAbility.Chain => ("✦", new Color32(255, 190, 107, 255)),
                BattleAbility.Guard => ("■", new Color32(125, 221, 255, 255)),
                BattleAbility.Delay => ("+", new Color32(168, 240, 184, 255)),
                BattleAbility.Vault => ("▲", new Color32(255, 169, 160, 255)),
                _ => ("◆", new Color32(255, 217, 144, 255))
            };
        }

        internal bool BeginCardDrag(int index, PointerEventData data)
        {
            if (IsDraggingCard || !match.BeginCardDrag(index)) return false;
            dragPointer = data.pointerId;
            deck.StopMovement();
            if (!dragCard) CreateDragCard();
            var source = cards[index];
            dragCard.sizeDelta = source.rect.rect.size * .72f;
            var spec = match.Run.CrewCards[index];
            dragView.Bind(spec.profile);
            dragView.SetFooter($"{spec.energy} ENERGY", new Color32(254, 223, 160, 255));
            dragCard.SetAsLastSibling();
            dragCard.gameObject.SetActive(true);
            MoveCardDrag(data);
            return true;
        }

        internal void MoveCardDrag(PointerEventData data)
        {
            if (data.pointerId != dragPointer) return;
            var cell = DropCell(data);
            bool valid = match.PreviewCardDrop(cell);
            dragRim.effectColor = valid ? new Color32(100, 248, 209, 255) : new Color32(254, 190, 94, 255);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(dragCanvas, data.position, data.pressEventCamera, out var position))
            {
                // The finger stays on the target while the card remains visible just above it.
                float y = Mathf.Min(position.y + 12, dragCanvas.rect.yMax - dragCard.sizeDelta.y);
                float half = dragCard.sizeDelta.x * .5f;
                dragCard.anchoredPosition = new Vector2(Mathf.Clamp(position.x, dragCanvas.rect.xMin + half, dragCanvas.rect.xMax - half), y);
            }
        }

        internal void EndCardDrag(PointerEventData data)
        {
            if (data.pointerId != dragPointer) return;
            FinishCardDrag(DropCell(data));
        }

        internal void CancelCardDrag(int pointer)
        {
            if (pointer == dragPointer) FinishCardDrag(null);
        }

        private static Vector2Int? DropCell(PointerEventData data)
        {
            var hit = data.pointerCurrentRaycast.gameObject;
            var board = hit ? hit.GetComponentInParent<BattleBoardInput>() : null;
            return board && board.TryGetCell(data.position, out var cell) ? cell : null;
        }

        private void FinishCardDrag(Vector2Int? cell)
        {
            dragPointer = null;
            if (dragCard) dragCard.gameObject.SetActive(false);
            if (match) match.EndCardDrag(cell);
        }

        private void CreateDragCard()
        {
            dragCanvas = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
            dragCard = Box("Dragged Crew Card", dragCanvas, dragCanvas.pivot.x, dragCanvas.pivot.y,
                dragCanvas.pivot.x, dragCanvas.pivot.y);
            dragCard.pivot = new Vector2(.5f, 0);
            var group = dragCard.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            group.alpha = .94f;
            var backdrop = dragCard.gameObject.AddComponent<Image>();
            backdrop.raycastTarget = false;
            backdrop.color = new Color32(11, 28, 39, 255);
            dragRim = dragCard.gameObject.AddComponent<Outline>();
            dragRim.effectDistance = new Vector2(2, -2);
            dragView = Instantiate(cardPrefab, Box("Card Art", dragCard, .024f, .025f, .976f, .975f));
        }

        public void Render(PirateDefenseRun run, int selected, string feedback, int guideCard = -1)
        {
            wave.text = $"WAVE {run.Wave}";
            hull.text = $"HULL  {run.Hull} / {PirateDefenseRun.MaxHull}";
            hullFill.rectTransform.anchorMax = new Vector2((float)run.Hull / PirateDefenseRun.MaxHull, 1);
            hullColor = run.Hull <= 5 ? new Color32(230, 84, 84, 255) : new Color32(52, 184, 183, 255);
            int seconds = Mathf.FloorToInt(run.Elapsed);
            elapsed.text = $"{seconds / 60:00}:{seconds % 60:00}";
            if (objective)
            {
                var mission = run.Mission;
                if (!objective.transform.parent.gameObject.activeSelf) objective.transform.parent.gameObject.SetActive(true);
                if (!objective.gameObject.activeSelf) objective.gameObject.SetActive(true);
                if (mission != null)
                {
                    int hold = Mathf.Max(0, mission.Seconds - seconds);
                    string hullGoal = mission.MinimumHull > 1 ? $"   •   Keep {mission.MinimumHull} hull" : "";
                    objective.text = $"{mission.Sea.Name}   •   {run.Defeated}/{mission.Defeats} defeated   •   Hold {hold}s{hullGoal}";
                }
                else objective.text = Rivals.Harbor.VoyageProgress.BestWave > 0 ?
                    $"PERSONAL BEST  ·  WAVE {Rivals.Harbor.VoyageProgress.BestWave}" : "ENDLESS DEFENSE";
            }
            energy.text = $"Energy  {run.Energy} / {PirateDefenseRun.MaxEnergy}";
            message.text = feedback;
            for (int index = 0; index < cards.Count; index++)
            {
                var card = cards[index];
                bool deploying = selected == index || guideCard == index;
                card.rim.color = deploying ? new Color32(62, 48, 28, 255) : new Color32(23, 43, 59, 255);
                card.edge.effectColor = deploying ? new Color32(251, 197, 90, 255) : Color.clear;
                card.canvas.alpha = guideCard >= 0 && guideCard != index ? .55f :
                    run.Phase != DefensePhase.Playing || run.CardReady(index) ? 1f : .67f;
                bool atSea = run.InPlay(index);
                string footer = atSea ? "AT SEA" : run.Cooldown(index) > 0
                    ? $"READY IN {Mathf.CeilToInt(run.Cooldown(index))}S"
                    : $"{run.CrewCards[index].energy} ENERGY";
                card.card.SetFooter(footer, atSea ? new Color32(135, 213, 225, 255) : new Color32(254, 223, 160, 255));
            }
        }

        public void ShowOverlay(string title, string text, string button)
        {
            if (IsDraggingCard) FinishCardDrag(null);
            overlayTitle.text = title;
            overlayText.text = text;
            overlayButton.text = button;
            overlay.SetActive(true);
        }

        internal void ShowResupply(int repair)
        {
            ShowOverlay("Wave 3 Resupply", "Choose one. Repairs restore hull now. Faster Energy lasts one wave.",
                repair > 0 ? $"Repair +{repair} Hull" : "Hull Full");
            Anchor((RectTransform)confirm.transform, .08f, .07f, .475f, .27f);
            Anchor((RectTransform)energyResupply.transform, .525f, .07f, .92f, .27f);
            confirm.interactable = repair > 0;
            energyResupply.gameObject.SetActive(true);
        }

        public void HideOverlay()
        {
            overlay.SetActive(false);
            if (!energyResupply || !energyResupply.gameObject.activeSelf) return;
            energyResupply.gameObject.SetActive(false);
            confirm.interactable = true;
            Anchor((RectTransform)confirm.transform, confirmMin.x, confirmMin.y, confirmMax.x, confirmMax.y);
        }

        internal void PulseHull() => hullPulseUntil = Time.time + HullPulseDuration;

        internal void ClearHullPulse() => hullPulseUntil = 0;

        private void LateUpdate()
        {
            ApplyLayout();
            float pulse = Mathf.Clamp01((hullPulseUntil - Time.time) / HullPulseDuration);
            hullFill.color = Color.Lerp(hullColor, new Color32(255, 160, 100, 255), pulse * .78f);
            if (IsDraggingCard && (Time.timeScale <= 0 || match.Run.Phase != DefensePhase.Playing)) FinishCardDrag(null);
        }

        private void OnDisable()
        {
            if (IsDraggingCard) FinishCardDrag(null);
        }

        private void ApplyLayout()
        {
            var size = new Vector2Int(DeviceScreen.width, DeviceScreen.height);
            Rect safe = DeviceScreen.safeArea;
            if (size.x <= 0 || size.y <= 0) return;
            if (size != lastScreen || safe != lastSafe)
            {
                lastScreen = size;
                lastSafe = safe;
                Anchor(safeRoot, safe.xMin / size.x, safe.yMin / size.y, safe.xMax / size.x, safe.yMax / size.y);
                Anchor(dock, .032f, .017f, .968f, .259f);
                Canvas.ForceUpdateCanvases();
            }
            float width = deck.viewport.rect.width;
            if (width <= 0 || Mathf.Approximately(width, lastViewportWidth) || cards.Count == 0) return;
            lastViewportWidth = width;
            const float gap = 8;
            float cardWidth = (width - 3 * gap) / 4;
            float contentWidth = cardWidth * cards.Count + (cards.Count - 1) * gap;
            deck.content.sizeDelta = new Vector2(contentWidth, 0);
            var origin = deck.content.anchoredPosition;
            origin.x = Mathf.Clamp(origin.x, width - contentWidth, 0);
            deck.content.anchoredPosition = origin;
            for (int index = 0; index < cards.Count; index++)
            {
                var rect = cards[index].rect;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.up;
                rect.pivot = new Vector2(0, .5f);
                rect.sizeDelta = new Vector2(cardWidth, 0);
                rect.anchoredPosition = new Vector2(index * (cardWidth + gap), 0);
            }
        }

        private static RectTransform Box(string name, Transform parent, float left, float bottom, float right, float top)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Anchor(rect, left, bottom, right, top);
            return rect;
        }

        private static void Anchor(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}

