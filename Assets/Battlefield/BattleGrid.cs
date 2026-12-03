using UnityEngine;
using UnityEngine.Rendering;

namespace Rivals.Battlefield
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class BattleGrid : MonoBehaviour
    {
        public const int Columns = 4;
        public const int Rows = 8;

        // The shader leaves five percent padding on each side of its visible grid.
        private const float SurfacePadding = 1.10f;
        private const float BoardAspect = 0.72f;

        [SerializeField] private Camera viewCamera;
        [SerializeField] private Transform gridSurface;
        [SerializeField] private Transform[] cellAnchors = new Transform[Columns * Rows];
        [SerializeField] private bool reserveLandscapeDeck;

        private Vector2 laidOutSize;
        private static readonly int WarningDim = Shader.PropertyToID("_WarningDim");
        private MaterialPropertyBlock gridProperties;
        private Renderer surfaceRenderer;
        private bool warningDimmed;
        private Vector2 viewOffset;

        public Vector2 CellSize => new Vector2(laidOutSize.x / Columns, laidOutSize.y / Rows);
        internal Vector2 ViewOffset => viewOffset;
        internal Vector2 ViewHalfSize => new Vector2(viewCamera.aspect, 1) * viewCamera.orthographicSize;
        internal Vector3 HomeViewPosition => viewCamera.transform.position - OffsetInWorld;
        private Vector3 OffsetInWorld => viewCamera.transform.right * viewOffset.x + viewCamera.transform.up * viewOffset.y;

        internal void PanView(Vector2 screenDelta)
        {
            var half = ViewHalfSize;
            Vector2 next = viewOffset - screenDelta * (2 * half.y / Mathf.Max(1, viewCamera.pixelHeight));
            SetViewOffset(ClampViewOffset(next));
        }

        internal void CenterView() => SetViewOffset(Vector2.zero);

        private Vector2 ClampViewOffset(Vector2 offset)
        {
            var limit = ViewHalfSize * new Vector2(1.37f, .51f);
            return new Vector2(Mathf.Clamp(offset.x, -limit.x, limit.x), Mathf.Clamp(offset.y, -limit.y, limit.y));
        }

        private void SetViewOffset(Vector2 offset)
        {
            if (viewOffset.Equals(offset)) return;
            var cameraHome = HomeViewPosition;
            viewOffset = offset;
            viewCamera.transform.position = cameraHome + OffsetInWorld;
        }

        internal void SetWarningDim(bool dim)
        {
            if (warningDimmed == dim || !gridSurface) return;
            surfaceRenderer ??= gridSurface.GetComponent<Renderer>();
            if (!surfaceRenderer) return;
            warningDimmed = dim;
            gridProperties ??= new MaterialPropertyBlock();
            surfaceRenderer.GetPropertyBlock(gridProperties);
            gridProperties.SetFloat(WarningDim, dim ? 1 : 0);
            surfaceRenderer.SetPropertyBlock(gridProperties);
        }

        public bool TryGetCell(Vector3 worldPosition, out Vector2Int cell)
        {
            cell = default;
            if (laidOutSize.x <= 0 || laidOutSize.y <= 0) return false;
            Vector3 local = transform.InverseTransformPoint(worldPosition);
            float u = local.x / laidOutSize.x + .5f;
            float v = .5f - local.y / laidOutSize.y;
            if (u < 0 || u >= 1 || v < 0 || v >= 1) return false;
            cell = new Vector2Int((int)(u * Columns), (int)(v * Rows));
            return true;
        }

        private void OnEnable()
        {
            laidOutSize = Vector2.zero;
            RenderPipelineManager.beginCameraRendering += OnCameraRendering;
            RefreshLayout();
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnCameraRendering;
        }

        private void OnCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == viewCamera)
                RefreshLayout();
        }

        // Columns run left to right. Row zero is the far (top) edge of the board.
        public Transform GetCellAnchor(int column, int row)
        {
            if ((uint)column >= Columns || (uint)row >= Rows)
                return null;

            int index = row * Columns + column;
            return index < cellAnchors.Length ? cellAnchors[index] : null;
        }

        internal Rect CellScreenRect(Vector2Int cell)
        {
            var center = GetCellAnchor(cell.x, cell.y).position;
            Vector2 half = CellSize * .5f;
            Vector3 diagonal = transform.right * half.x + transform.up * half.y;
            Vector3 min = viewCamera.WorldToScreenPoint(center - diagonal);
            Vector3 max = viewCamera.WorldToScreenPoint(center + diagonal);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        public void RefreshLayout()
        {
            if (viewCamera == null || gridSurface == null)
                return;

            var target = viewCamera.targetTexture;
            Rect viewport = target == null ? viewCamera.pixelRect : new Rect(0, 0, target.width, target.height);
            if (viewport.width <= 0 || viewport.height <= 0)
                return;

            if (viewOffset != Vector2.zero) SetViewOffset(ClampViewOffset(viewOffset));

            Rect usable = viewport;
            if (target == null)
            {
                Rect safeArea = UnityEngine.Device.Screen.safeArea;
                Rect intersection = Rect.MinMaxRect(
                    Mathf.Max(viewport.xMin, safeArea.xMin), Mathf.Max(viewport.yMin, safeArea.yMin),
                    Mathf.Min(viewport.xMax, safeArea.xMax), Mathf.Min(viewport.yMax, safeArea.yMax));
                if (intersection.width > 0 && intersection.height > 0)
                    usable = intersection;
            }

            if (reserveLandscapeDeck && usable.width > usable.height)
            {
                float height = usable.height;
                usable.yMin += height * .275f;
                usable.yMax -= height * .130f;
            }

            Rect board = FitInSafeArea(usable);
            Transform cameraTransform = viewCamera.transform;
            float depth = Vector3.Dot(transform.position - cameraTransform.position, cameraTransform.forward);
            Vector3 bottomLeft = viewCamera.ViewportToWorldPoint(new Vector3(
                (board.xMin - viewport.xMin) / viewport.width, (board.yMin - viewport.yMin) / viewport.height, depth));
            Vector3 topRight = viewCamera.ViewportToWorldPoint(new Vector3(
                (board.xMax - viewport.xMin) / viewport.width, (board.yMax - viewport.yMin) / viewport.height, depth));

            Vector3 center = (topRight + bottomLeft) * 0.5f - OffsetInWorld;
            if (transform.position != center || transform.rotation != cameraTransform.rotation)
                transform.SetPositionAndRotation(center, cameraTransform.rotation);

            Vector3 diagonal = topRight - bottomLeft;
            var size = new Vector2(Vector3.Dot(diagonal, cameraTransform.right), Vector3.Dot(diagonal, cameraTransform.up));
            if (size == laidOutSize)
                return;

            gridSurface.localScale = new Vector3(size.x * SurfacePadding, size.y * SurfacePadding, 1);
            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    var anchor = GetCellAnchor(column, row);
                    if (anchor != null)
                    {
                        anchor.localPosition = new Vector3(
                            size.x * ((column + 0.5f) / Columns - 0.5f),
                            size.y * (0.5f - (row + 0.5f) / Rows), 0);
                    }
                }
            }
            laidOutSize = size;
        }

        public static Rect FitInSafeArea(Rect safeArea)
        {
            if (safeArea.width <= 0 || safeArea.height <= 0)
                return Rect.zero;

            float aspect = safeArea.width / safeArea.height;
            bool landscape = aspect > 1;
            float tabletBlend = Mathf.InverseLerp(0.56f, 0.75f, aspect);
            float heightFraction = landscape ? 0.79f : Mathf.Lerp(0.50f, 0.55f, tabletBlend);
            float centerFraction = landscape ? 0.52f : 0.60f;
            float height = Mathf.Min(safeArea.height * heightFraction, safeArea.width * 0.76f / BoardAspect);
            float width = height * BoardAspect;
            return new Rect(safeArea.center.x - width * 0.5f,
                safeArea.yMin + safeArea.height * centerFraction - height * 0.5f, width, height);
        }
    }
}
