using UnityEngine;
using UnityEngine.EventSystems;

namespace Rivals.Battlefield
{
    public sealed class BattleBoardInput : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private PirateMatch match;
        [SerializeField] private BattleGrid grid;
        [SerializeField] private Camera boardCamera;
        private int? lookingPointer;

        internal void CenterView()
        {
            CancelPan();
            grid.CenterView();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (TryGetCell(eventData.position, out var cell)) match.TapCell(cell);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || lookingPointer.HasValue || !match.CanLookAround) return;
            lookingPointer = eventData.pointerId;
            eventData.eligibleForClick = false;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (lookingPointer != eventData.pointerId) return;
            if (match.CanLookAround) grid.PanView(eventData.delta);
            else lookingPointer = null;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (lookingPointer == eventData.pointerId) lookingPointer = null;
        }

        internal void CancelPan() => lookingPointer = null;

        private void OnDisable() => CancelPan();

        internal bool TryGetCell(Vector2 screen, out Vector2Int cell)
        {
            float depth = Vector3.Dot(grid.transform.position - boardCamera.transform.position, boardCamera.transform.forward);
            Vector3 point = boardCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
            return grid.TryGetCell(point, out cell);
        }
    }
}
