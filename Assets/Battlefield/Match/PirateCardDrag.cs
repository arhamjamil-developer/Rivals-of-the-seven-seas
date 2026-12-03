using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Rivals.Battlefield
{
    internal sealed class PirateCardDrag : MonoBehaviour, IInitializePotentialDragHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private enum Gesture { None, Scroll, Deploy }

        private PirateBattleHud hud;
        private ScrollRect deck;
        private int card;
        private int? pointer;
        private Gesture gesture;

        internal void Bind(PirateBattleHud battleHud, ScrollRect scroll, int index)
        {
            hud = battleHud;
            deck = scroll;
            card = index;
        }

        public void OnInitializePotentialDrag(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left && !hud.IsDraggingCard)
                deck.OnInitializePotentialDrag(data);
        }

        public void OnBeginDrag(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || pointer.HasValue || hud.IsDraggingCard) return;
            Vector2 delta = data.position - data.pressPosition;
            // Favour deploying: an upward swipe up to ~55° off vertical still lifts the card; flatter swipes scroll the deck.
            if (delta.y <= 0 || Mathf.Abs(delta.x) > delta.y * 1.45f)
            {
                pointer = data.pointerId;
                gesture = Gesture.Scroll;
                deck.OnBeginDrag(data);
            }
            else if (hud.BeginCardDrag(card, data))
            {
                pointer = data.pointerId;
                gesture = Gesture.Deploy;
            }
        }

        public void OnDrag(PointerEventData data)
        {
            if (data.pointerId != pointer) return;
            if (gesture == Gesture.Scroll) deck.OnDrag(data);
            else if (gesture == Gesture.Deploy) hud.MoveCardDrag(data);
        }

        public void OnEndDrag(PointerEventData data)
        {
            if (data.pointerId != pointer) return;
            if (gesture == Gesture.Scroll) deck.OnEndDrag(data);
            else if (gesture == Gesture.Deploy) hud.EndCardDrag(data);
            ResetGesture();
        }

        private void OnDisable() => CancelGesture();

        internal void CancelGesture()
        {
            if (gesture == Gesture.Deploy && pointer.HasValue) hud.CancelCardDrag(pointer.Value);
            if (gesture == Gesture.Scroll && EventSystem.current)
                deck.OnEndDrag(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left });
            ResetGesture();
        }

        private void ResetGesture()
        {
            pointer = null;
            gesture = Gesture.None;
        }
    }
}
