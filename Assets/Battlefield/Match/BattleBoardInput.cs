using UnityEngine;
using UnityEngine.EventSystems;

namespace Rivals.Battlefield
{
    public sealed class BattleBoardInput : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private PirateMatch match;
        [SerializeField] private BattleGrid grid;
        [SerializeField] private Camera boardCamera;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (TryGetCell(eventData.position, out var cell)) match.TapCell(cell);
        }

        internal bool TryGetCell(Vector2 screen, out Vector2Int cell)
        {
            float depth = Vector3.Dot(grid.transform.position - boardCamera.transform.position, boardCamera.transform.forward);
            Vector3 point = boardCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
            return grid.TryGetCell(point, out cell);
        }
    }
}
