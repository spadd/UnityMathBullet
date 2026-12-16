using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnityEngine.UI
{
    /// <summary>
    /// 引导高亮遮罩：支持多个矩形镂空（每个 arrow 一个洞）。
    /// 采用扫描线网格剖分，洞可相交/重叠，不会产生 alpha 叠加。
    /// </summary>
    public class GuideHighlightMask2 : MaskableGraphic, UnityEngine.ICanvasRaycastFilter
    {
        [Header("旧版单箭头（运行时自动并入 arrows，可留空）")]
        public RectTransform arrow;

        [Header("所有需要高亮的目标 RectTransform")]
        public List<RectTransform> arrows = new List<RectTransform>();

        private Canvas canvas;
        private readonly List<Vector2> centers = new List<Vector2>();
        private readonly List<Vector2> sizes = new List<Vector2>();

        // 复用的临时集合，避免网格重建时产生 GC
        private readonly List<Rect> holes = new List<Rect>();
        private readonly List<float> xs = new List<float>();
        private readonly List<float> ys = new List<float>();

        private Canvas Canvas
        {
            get
            {
                if (!canvas)
                    canvas = transform.GetComponentInParent<Canvas>();
                return canvas;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            canvas = transform.GetComponentInParent<Canvas>();

            // 兼容旧配置：把单个 arrow 并入列表
            if (arrow)
            {
                if (arrows == null) arrows = new List<RectTransform>();
                if (!arrows.Contains(arrow)) arrows.Add(arrow);
                arrow = null;
            }

            SyncFromArrows(false);
        }

        public void ForceUpdatePos()
        {
            DoUpdate();
        }

        public void DoUpdate()
        {
            if (!Canvas)
            {
                Debug.LogError("Error! Can not find Canvas!", this);
                return;
            }
            SyncFromArrows(true);
        }

        /// <summary>从 arrows 重算所有洞的位置/尺寸，返回是否有变化。</summary>
        private bool SyncFromArrows(bool markDirty)
        {
            int count = arrows == null ? 0 : arrows.Count;
            bool changed = count != centers.Count;

            if (!changed)
            {
                for (int i = 0; i < count; i++)
                {
                    RectTransform t = arrows[i];
                    if (!t) continue;
                    Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(Canvas.transform, t);
                    if (centers[i] != new Vector2(b.center.x,b.center.y) || sizes[i] != t.sizeDelta)
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (!changed) return false;

            centers.Clear();
            sizes.Clear();
            for (int i = 0; i < count; i++)
            {
                RectTransform t = arrows[i];
                if (!t)
                {
                    centers.Add(Vector2.zero);
                    sizes.Add(Vector2.zero);
                    continue;
                }
                Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(Canvas.transform, t);
                centers.Add(b.center);
                sizes.Add(t.sizeDelta);
            }

            if (markDirty) SetAllDirty();
            return true;
        }

        public bool IsRaycastLocationValid(Vector2 sp, Camera eventCamera)
        {
            if (arrows == null) return true;
            for (int i = 0; i < arrows.Count; i++)
            {
                RectTransform t = arrows[i];
                if (t && RectTransformUtility.RectangleContainsScreenPoint(t, sp, eventCamera))
                    return false;   // 命中任一镂空区域 → 不拦截点击
            }
            return true;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Rect r = rectTransform.rect;
            if (r.width <= 0f || r.height <= 0f) return;

            Vector2 pivot = rectTransform.pivot;
            float left   = -pivot.x * r.width;
            float bottom = -pivot.y * r.height;
            float right  = left + r.width;
            float top    = bottom + r.height;

            // 1. 规范化每个洞，并裁剪到遮罩范围内
            holes.Clear();
            for (int i = 0; i < centers.Count; i++)
            {
                Vector2 c = centers[i];
                Vector2 s = sizes[i];
                if (s.x <= 0f || s.y <= 0f) continue;

                float hl = Mathf.Max(left,   c.x - s.x * 0.5f);
                float hb = Mathf.Max(bottom, c.y - s.y * 0.5f);
                float hr = Mathf.Min(right,  c.x + s.x * 0.5f);
                float ht = Mathf.Min(top,    c.y + s.y * 0.5f);

                if (hr > hl && ht > hb)
                    holes.Add(Rect.MinMaxRect(hl, hb, hr, ht));
            }

            // 2. 用所有洞的边界作为扫描线切分坐标
            xs.Clear();
            ys.Clear();
            xs.Add(left);  xs.Add(right);
            ys.Add(bottom); ys.Add(top);
            for (int i = 0; i < holes.Count; i++)
            {
                Rect h = holes[i];
                xs.Add(h.xMin); xs.Add(h.xMax);
                ys.Add(h.yMin); ys.Add(h.yMax);
            }
            xs.Sort();
            ys.Sort();
            Dedup(xs);
            Dedup(ys);

            // 3. 逐格生成四边形，跳过落在洞内的格子
            Color32 c32 = color;
            UIVertex v = UIVertex.simpleVert;
            v.color = c32;

            for (int xi = 0; xi < xs.Count - 1; xi++)
            {
                float x0 = xs[xi], x1 = xs[xi + 1];
                if (x1 - x0 < 0.001f) continue;
                float cx = (x0 + x1) * 0.5f;

                for (int yi = 0; yi < ys.Count - 1; yi++)
                {
                    float y0 = ys[yi], y1 = ys[yi + 1];
                    if (y1 - y0 < 0.001f) continue;
                    float cy = (y0 + y1) * 0.5f;

                    if (IsInsideAnyHole(cx, cy)) continue;

                    int start = vh.currentVertCount;
                    v.position = new Vector2(x0, y0); vh.AddVert(v);
                    v.position = new Vector2(x0, y1); vh.AddVert(v);
                    v.position = new Vector2(x1, y1); vh.AddVert(v);
                    v.position = new Vector2(x1, y0); vh.AddVert(v);

                    vh.AddTriangle(start,     start + 1, start + 2);
                    vh.AddTriangle(start + 2, start + 3, start);
                }
            }
        }

        private static void Dedup(List<float> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
                if (Mathf.Abs(list[i] - list[i - 1]) < 0.0001f)
                    list.RemoveAt(i);
        }

        private bool IsInsideAnyHole(float x, float y)
        {
            for (int i = 0; i < holes.Count; i++)
            {
                Rect h = holes[i];
                if (x >= h.xMin && x < h.xMax && y >= h.yMin && y < h.yMax)
                    return true;
            }
            return false;
        }

        private void Update()
        {
            DoUpdate();
        }
    }
}
