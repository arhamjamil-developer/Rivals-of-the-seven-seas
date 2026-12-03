using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rivals.Battlefield
{
    internal sealed class PirateTutorialShade : MaskableGraphic, ICanvasRaycastFilter
    {
        private readonly float[] edgesX = new float[6];
        private readonly float[] edgesY = new float[6];
        private Rect first, second;
        private bool passThrough;

        internal void Focus(Rect screenFirst, Rect screenSecond, bool allowInput)
        {
            Rect a = LocalRect(screenFirst);
            Rect b = LocalRect(screenSecond);
            if (first == a && second == b && passThrough == allowInput) return;
            first = a;
            second = b;
            passThrough = allowInput;
            SetVerticesDirty();
        }

        private Rect LocalRect(Rect screen)
        {
            if (screen.width <= 0 || screen.height <= 0) return default;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen.min, null, out var min);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen.max, null, out var max);
            Rect bounds = rectTransform.rect;
            min = Vector2.Max(bounds.min, min);
            max = Vector2.Min(bounds.max, max);
            return max.x > min.x && max.y > min.y ? Rect.MinMaxRect(min.x, min.y, max.x, max.y) : default;
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (!passThrough) return true;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out var point);
            return !first.Contains(point) && !second.Contains(point);
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            Rect bounds = rectTransform.rect;
            edgesX[0] = bounds.xMin;
            edgesX[1] = bounds.xMax;
            edgesY[0] = bounds.yMin;
            edgesY[1] = bounds.yMax;
            int count = 2;
            AddEdges(first, ref count);
            AddEdges(second, ref count);
            Array.Sort(edgesX, 0, count);
            Array.Sort(edgesY, 0, count);
            for (int x = 1; x < count; x++)
            for (int y = 1; y < count; y++)
            {
                var area = Rect.MinMaxRect(edgesX[x - 1], edgesY[y - 1], edgesX[x], edgesY[y]);
                if (!first.Contains(area.center) && !second.Contains(area.center))
                    Quad(vertices, area, color);
            }
            Border(vertices, first);
            Border(vertices, second);
        }

        private void AddEdges(Rect hole, ref int count)
        {
            if (hole.width <= 0) return;
            edgesX[count] = hole.xMin;
            edgesY[count++] = hole.yMin;
            edgesX[count] = hole.xMax;
            edgesY[count++] = hole.yMax;
        }

        private static void Border(VertexHelper vertices, Rect hole)
        {
            if (hole.width <= 0) return;
            const float line = 2.5f;
            Color accent = new Color32(255, 209, 125, 255);
            Quad(vertices, new Rect(hole.xMin, hole.yMin, hole.width, line), accent);
            Quad(vertices, new Rect(hole.xMin, hole.yMax - line, hole.width, line), accent);
            Quad(vertices, new Rect(hole.xMin, hole.yMin + line, line, hole.height - line * 2), accent);
            Quad(vertices, new Rect(hole.xMax - line, hole.yMin + line, line, hole.height - line * 2), accent);
        }

        private static void Quad(VertexHelper vertices, Rect area, Color32 tint)
        {
            if (area.width <= 0 || area.height <= 0) return;
            int index = vertices.currentVertCount;
            vertices.AddVert(new Vector3(area.xMin, area.yMin), tint, Vector2.zero);
            vertices.AddVert(new Vector3(area.xMin, area.yMax), tint, Vector2.zero);
            vertices.AddVert(new Vector3(area.xMax, area.yMax), tint, Vector2.zero);
            vertices.AddVert(new Vector3(area.xMax, area.yMin), tint, Vector2.zero);
            vertices.AddTriangle(index, index + 1, index + 2);
            vertices.AddTriangle(index + 2, index + 3, index);
        }
    }
}
