using System.Collections.Generic;
using Rivals.Characters;
using Rivals.Harbor;
using Rivals.UI;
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
        [SerializeField] private Material instrumentMaterial;
        [SerializeField] private PirateBattleInstruments instruments;

        [System.Serializable]
        private sealed class CardSlot
        {
            public PirateUnitProfile profile;
            public RectTransform rect;
            public PirateCardView card;
            public Image rim;
            public Outline edge;
            public CanvasGroup canvas;
        }

        [SerializeField] private List<CardSlot> cards = new();
        private Vector2Int lastScreen;
        private Rect lastSafe;
        private float lastViewportWidth;
        private PirateMatch match;
        private RectTransform dragCanvas, dragCard;
        private PirateCardView dragView;
        private Outline dragRim;
        private int? dragPointer;
        private Button energyResupply;
        private Button emergencyPatch;
        private Text patchCaption;
        private PirateBattleTutorial tutorial;
        private Vector2 messageMin, messageMax;
        private Vector2 confirmMin, confirmMax;
        private const float HullPulseDuration = .30f;
        private float hullPulseUntil;
        private Color hullColor;
        private BattleBoardInput boardInput;
        private int previewCost;

        internal bool IsDraggingCard => dragPointer.HasValue;

        public void Bind(PirateMatch match, IReadOnlyList<BattleUnitSpec> deckUnits, BattleGrid board)
        {
            this.match = match;
            boardInput = GetComponentInChildren<BattleBoardInput>(true);
            // A fixed 10px threshold is a hair-trigger on high-density phones; scale it to ~1.5mm of finger travel.
            if (EventSystem.current && DeviceScreen.dpi > 0)
                EventSystem.current.pixelDragThreshold = Mathf.Clamp(Mathf.RoundToInt(DeviceScreen.dpi * .06f), 10, 40);
            if (instruments == null || !instruments.IsBuilt) BuildInstrumentLayout();
            instruments?.Bind(board, CenterView);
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
            messageMin = message.rectTransform.anchorMin;
            messageMax = message.rectTransform.anchorMax;
            emergencyPatch = RivalsUiTheme.Action(RivalsUiTheme.Box("Emergency Repair", message.transform.parent,
                .727f, .11f, .994f, .89f), "", message.font, false, 26);
            patchCaption = emergencyPatch.GetComponentInChildren<Text>();
            patchCaption.font = message.font;
            emergencyPatch.onClick.AddListener(match.EmergencyRepair);
            emergencyPatch.gameObject.SetActive(false);
            RivalsUiTheme.UseDisplay(overlayTitle);
            var overlayPanel = (RectTransform)overlayText.transform.parent;
            if (overlayPanel.TryGetComponent<Image>(out var panelImage))
            {
                bool blocksInput = panelImage.raycastTarget;
                RivalsUiTheme.Plate(overlayPanel).raycastTarget = blocksInput;
            }
            RivalsUiTheme.StyleButton(confirm, true);
            RivalsUiTheme.StyleButton(energyResupply);
            overlayButton.color = RivalsUiTheme.Ink;
            if (!HasSavedDeck(deckUnits))
            {
                foreach (var slot in cards)
                {
                    if (!slot.rect) continue;
                    slot.rect.gameObject.SetActive(false);
                    Destroy(slot.rect.gameObject);
                }
                cards.Clear();
                BuildDeckLayout(deckUnits);
            }
            for (int index = 0; index < cards.Count; index++)
            {
                int cardIndex = index;
                var card = cards[index];
                var slot = card.rect.gameObject;
                card.card.Bind(deckUnits[index].profile);
                card.card.SetBattleDetails(deckUnits[index]);
                slot.GetComponent<Button>().onClick.AddListener(() => match.SelectCard(cardIndex));
                slot.AddComponent<PirateCardDrag>().Bind(this, deck, index);
            }
            ApplyLayout();
        }

        private bool HasSavedDeck(IReadOnlyList<BattleUnitSpec> deckUnits)
        {
            if (cards.Count != deckUnits.Count) return false;
            for (int index = 0; index < cards.Count; index++)
                if (!cards[index].rect || cards[index].profile != deckUnits[index].profile) return false;
            return true;
        }

        private void BuildDeckLayout(IReadOnlyList<BattleUnitSpec> deckUnits)
        {
            for (int index = 0; index < deckUnits.Count; index++)
            {
                var profile = deckUnits[index].profile;
                var slot = Box("Card - " + profile.DisplayName, deck.content, 0, 0, 1, 1);
                var backdrop = RivalsUiTheme.Plate(slot);
                backdrop.raycastTarget = true;
                var edge = slot.gameObject.AddComponent<Outline>();
                edge.effectDistance = new Vector2(2, -2);
                var group = slot.gameObject.AddComponent<CanvasGroup>();
                var button = slot.gameObject.AddComponent<Button>();
                button.targetGraphic = backdrop;
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };

                var socket = Box("Card Art", slot, .022f, .025f, .978f, .975f);
                var card = Instantiate(cardPrefab, socket);
                card.Bind(profile);
                card.SetBattleDetails(deckUnits[index]);
                card.SetFooter($"{deckUnits[index].energy} ENERGY", RivalsUiTheme.Cream);
                cards.Add(new CardSlot { profile = profile, rect = slot, card = card, rim = backdrop, edge = edge, canvas = group });
            }
        }

        private void BuildInstrumentLayout()
        {
            if (!instrumentMaterial)
            {
                instruments = null;
                return;
            }
            var header = wave.transform.parent;
            var pause = header.GetComponentInChildren<Button>(true);
            instruments = new PirateBattleInstruments(safeRoot, (RectTransform)energy.transform.parent, message.font,
                wave.font, instrumentMaterial, pause);
            header.gameObject.SetActive(false);
            if (objective) objective.transform.parent.gameObject.SetActive(false);
            energy.gameObject.SetActive(false);
            RivalsUiTheme.Plate(dock);
            RivalsUiTheme.Place(message.rectTransform, .439f, .045f, .987f, .955f);
        }

        internal void ShowTutorial(int index, BattleGrid grid, Vector2Int tile, PirateUnitProfile speaker, bool practice,
            System.Action start, System.Action exit)
        {
            ApplyLayout();
            deck.StopMovement();
            deck.horizontalNormalizedPosition = index < 4 ? 0 : 1;
            deck.horizontal = false;
            var root = GetComponentInParent<Canvas>().rootCanvas.transform;
            tutorial = RivalsUiTheme.Box("Battle Tutorial", root, 0, 0, 1, 1).gameObject.AddComponent<PirateBattleTutorial>();
            string objective = match.Run.Mission?.Brief ?? "Survive escalating waves and see how long you can keep your ship afloat.";
            tutorial.Build(safeRoot, cards[index].rect, instruments?.EnergyFocus ?? energy.rectTransform,
                instruments?.HullFocus ?? hull.rectTransform, grid, tile, cardPrefab,
                match.Run.CrewCards[index], speaker, message.font, objective, practice, start, exit);
        }

        internal void BeginTutorialBriefing() => tutorial.BeginBriefing();

        internal void HideTutorial()
        {
            tutorial.gameObject.SetActive(false);
            Destroy(tutorial.gameObject);
            tutorial = null;
            deck.horizontal = true;
        }

        internal void CenterView()
        {
            if (boardInput) boardInput.CenterView();
        }

        internal bool BeginCardDrag(int index, PointerEventData data)
        {
            if (IsDraggingCard) return false;
            if (dragState != DragState.Hidden) HideDragCard();
            if (!dragCard) CreateDragCard();
            // Claim the card before the match refreshes the HUD so its slot dims on this very frame.
            dragIndex = index;
            dragState = DragState.Following;
            if (!match.BeginCardDrag(index))
            {
                HideDragCard();
                match.ExplainCard(index);
                return false;
            }
            dragPointer = data.pointerId;
            deck.StopMovement();
            var source = cards[index];
            dragCard.sizeDelta = source.rect.rect.size * .72f;
            var spec = match.Run.CrewCards[index];
            dragView.Bind(spec.profile);
            dragView.SetBattleDetails(spec);
            dragView.SetFooter($"{spec.energy} ENERGY", new Color32(254, 223, 160, 255));
            dragCard.SetAsLastSibling();
            dragCard.gameObject.SetActive(true);
            dragGroup.alpha = .94f;
            dragState = DragState.Following;
            dragStateAt = Time.unscaledTime;
            // Start the lift from the card's slot so it peels off the deck instead of popping in under the finger.
            dragCard.anchoredPosition = SlotPosition(index);
            dragCard.localScale = Vector3.one * .8f;
            MoveCardDrag(data);
            if (VoyageSettings.ReducedMotion) dragCard.anchoredPosition = dragGoal;
            return true;
        }

        internal void MoveCardDrag(PointerEventData data)
        {
            if (data.pointerId != dragPointer) return;
            var cell = DropCell(data);
            dragValid = match.PreviewCardDrop(cell);
            dragRim.effectColor = dragValid ? new Color32(100, 248, 209, 255) :
                cell.HasValue ? new Color32(255, 110, 93, 255) : new Color32(254, 190, 94, 255);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(dragCanvas, data.position, data.pressEventCamera, out var position))
            {
                // The finger stays on the target while the card remains visible just above it.
                float y = Mathf.Min(position.y + 12, dragCanvas.rect.yMax - dragCard.sizeDelta.y);
                float half = dragCard.sizeDelta.x * .5f;
                dragGoal = new Vector2(Mathf.Clamp(position.x, dragCanvas.rect.xMin + half, dragCanvas.rect.xMax - half), y);
            }
        }

        private enum DragState { Hidden, Following, Dropping, Returning }
        private DragState dragState;
        private float dragStateAt;
        private Vector2 dragGoal, dragFrom;
        private float dragScaleFrom;
        private bool dragValid;
        private int dragIndex = -1;
        private CanvasGroup dragGroup;
        private const float DropDuration = .11f, ReturnDuration = .14f;

        private Vector2 SlotPosition(int index)
        {
            var slot = cards[index].rect;
            var world = slot.TransformPoint(slot.rect.center);
            var local = (Vector2)dragCanvas.InverseTransformPoint(world);
            // The drag card pivots on its bottom edge.
            return local - new Vector2(0, dragCard.sizeDelta.y * .5f);
        }

        private void AnimateDragCard()
        {
            if (!dragCard || dragState == DragState.Hidden) return;
            bool reduced = VoyageSettings.ReducedMotion;
            float age = Time.unscaledTime - dragStateAt;
            switch (dragState)
            {
                case DragState.Following:
                {
                    float follow = reduced ? 1 : 1 - Mathf.Exp(-55 * Time.unscaledDeltaTime);
                    dragCard.anchoredPosition = Vector2.Lerp(dragCard.anchoredPosition, dragGoal, follow);
                    float target = dragValid ? .9f : 1f;
                    float scale = reduced ? target : Mathf.MoveTowards(dragCard.localScale.x, target, Time.unscaledDeltaTime * 5f);
                    dragCard.localScale = Vector3.one * scale;
                    dragCard.localRotation = reduced ? Quaternion.identity :
                        Quaternion.Euler(0, 0, Mathf.Clamp((dragCard.anchoredPosition.x - dragGoal.x) * .06f, -4, 4));
                    break;
                }
                case DragState.Dropping:
                {
                    float t = Mathf.Clamp01(age / DropDuration);
                    dragCard.anchoredPosition = Vector2.Lerp(dragFrom, dragGoal, 1 - (1 - t) * (1 - t));
                    dragCard.localScale = Vector3.one * Mathf.Lerp(dragScaleFrom, .35f, t);
                    dragCard.localRotation = Quaternion.identity;
                    dragGroup.alpha = .94f * (1 - t);
                    if (t >= 1) HideDragCard();
                    break;
                }
                case DragState.Returning:
                {
                    float t = Mathf.Clamp01(age / ReturnDuration);
                    float eased = 1 - (1 - t) * (1 - t);
                    dragCard.anchoredPosition = Vector2.Lerp(dragFrom, SlotPosition(dragIndex), eased);
                    dragCard.localScale = Vector3.one * Mathf.Lerp(dragScaleFrom, .75f, eased);
                    dragCard.localRotation = Quaternion.identity;
                    dragGroup.alpha = .94f * (1 - eased * .7f);
                    if (t >= 1) HideDragCard();
                    break;
                }
            }
        }

        private void HideDragCard()
        {
            dragState = DragState.Hidden;
            dragIndex = -1;
            if (dragCard)
            {
                dragCard.gameObject.SetActive(false);
                dragCard.localScale = Vector3.one;
                dragCard.localRotation = Quaternion.identity;
            }
        }

        internal void EndCardDrag(PointerEventData data)
        {
            if (data.pointerId != dragPointer) return;
            MoveCardDrag(data);
            FinishCardDrag(DropCell(data));
        }

        internal void CancelCardDrag(int pointer)
        {
            if (pointer == dragPointer) FinishCardDrag(null);
        }

        internal void CancelPointerInteractions()
        {
            boardInput?.CancelPan();
            foreach (var card in cards)
                if (card.rect && card.rect.TryGetComponent<PirateCardDrag>(out var drag)) drag.CancelGesture();
            if (IsDraggingCard) FinishCardDrag(null);
            HideDragCard();
            deck.StopMovement();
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
            bool deployed = match && match.EndCardDrag(cell);
            if (!dragCard || dragIndex < 0 || VoyageSettings.ReducedMotion || !isActiveAndEnabled)
            {
                HideDragCard();
                return;
            }
            dragState = deployed ? DragState.Dropping : DragState.Returning;
            dragStateAt = Time.unscaledTime;
            dragFrom = dragCard.anchoredPosition;
            dragScaleFrom = dragCard.localScale.x;
        }

        private void CreateDragCard()
        {
            dragCanvas = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
            dragCard = Box("Dragged Crew Card", dragCanvas, dragCanvas.pivot.x, dragCanvas.pivot.y,
                dragCanvas.pivot.x, dragCanvas.pivot.y);
            dragCard.pivot = new Vector2(.5f, 0);
            var group = dragGroup = dragCard.gameObject.AddComponent<CanvasGroup>();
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
            if (instruments != null) instruments.Render(run);
            else RenderOriginalStatus(run);
            int order = selected >= 0 ? selected : guideCard;
            previewCost = order >= 0 && run.CardReady(order) ? run.CrewCards[order].energy : 0;

            message.text = feedback;
            bool offerRepair = run.Phase == DefensePhase.Playing && !run.ResupplyPending && !match.InTutorial &&
                !run.CrewRepairUsed && run.Hull < PirateDefenseRun.MaxHull;
            if (emergencyPatch.gameObject.activeSelf != offerRepair)
            {
                emergencyPatch.gameObject.SetActive(offerRepair);
                Anchor(message.rectTransform, messageMin.x, messageMin.y, offerRepair ? .719f : messageMax.x, messageMax.y);
            }
            if (offerRepair)
            {
                patchCaption.text = $"Repair +{run.CrewRepairAmount}\n{PirateDefenseRun.CrewRepairEnergy} Energy";
                emergencyPatch.interactable = run.CanCrewRepair;
            }
            for (int index = 0; index < cards.Count; index++)
            {
                var card = cards[index];
                bool deploying = selected == index || guideCard == index;
                card.rim.color = deploying ? new Color32(255, 231, 174, 255) : Color.white;
                card.edge.effectColor = deploying ? new Color32(251, 197, 90, 255) : Color.clear;
                card.canvas.alpha = dragState == DragState.Following && dragIndex == index ? .38f :
                    guideCard >= 0 && guideCard != index ? .65f : 1f;
                bool atSea = run.InPlay(index);
                bool ready = run.CardReady(index);
                card.card.SetPortraitDim(run.Phase == DefensePhase.Playing && !ready ? (atSea ? .55f : .72f) : 1f);
                string footer = atSea ? "AT SEA" : run.Cooldown(index) > 0
                    ? $"READY IN {Mathf.CeilToInt(run.Cooldown(index))}S"
                    : $"{run.CrewCards[index].energy} ENERGY";
                card.card.SetFooter(footer, atSea ? new Color32(135, 213, 225, 255) :
                    ready ? RivalsUiTheme.Cream : new Color32(220, 186, 162, 255));
            }
        }

        private void RenderOriginalStatus(PirateDefenseRun run)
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
        }

        public void ShowOverlay(string title, string text, string button) => ShowOverlay(title, text, button, false);

        /// <summary>Shows the briefing panel. A story overlay uses a taller panel so the campaign log stays readable.</summary>
        internal void ShowOverlay(string title, string text, string button, bool story)
        {
            if (IsDraggingCard) FinishCardDrag(null);
            CenterView();
            var panel = (RectTransform)overlayText.transform.parent;
            if (!briefingSized)
            {
                briefingSized = true;
                briefingMin = panel.anchorMin;
                briefingMax = panel.anchorMax;
                overlayText.supportRichText = true;
            }
            bool landscape = DeviceScreen.width > DeviceScreen.height;
            if (story)
                Anchor(panel, briefingMin.x, landscape ? .1f : .27f, briefingMax.x, landscape ? .9f : .76f);
            else Anchor(panel, briefingMin.x, briefingMin.y, briefingMax.x, briefingMax.y);
            overlayTitle.text = title;
            overlayText.text = text;
            overlayButton.text = button;
            overlay.SetActive(true);
        }

        private bool briefingSized;
        private Vector2 briefingMin, briefingMax;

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

        internal void ClearHullPulse()
        {
            hullPulseUntil = 0;
            instruments?.ResetHull();
        }

        private void LateUpdate()
        {
            if (!match || match.Run == null) return;
            ApplyLayout();
            float pulse = Mathf.Clamp01((hullPulseUntil - Time.time) / HullPulseDuration);
            if (instruments != null) instruments.Tick(match.Run, previewCost, pulse, match.CanLookAround);
            else hullFill.color = Color.Lerp(hullColor, new Color32(255, 160, 100, 255), pulse * .78f);
            if (IsDraggingCard && (Time.timeScale <= 0 || match.Run.Phase != DefensePhase.Playing)) FinishCardDrag(null);
            AnimateDragCard();
        }

        private void OnDestroy() => instruments?.Dispose();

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
                instruments?.Layout(safe.width > safe.height);
                Canvas.ForceUpdateCanvases();
                instruments?.SyncSizes();
            }
            float width = deck.viewport.rect.width;
            if (width <= 0 || Mathf.Approximately(width, lastViewportWidth) || cards.Count == 0) return;
            lastViewportWidth = width;
            PlaceCards(width);
        }

        private void PlaceCards(float width)
        {
            const float gap = 7;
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

