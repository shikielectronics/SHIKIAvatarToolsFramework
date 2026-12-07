using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SHIKI.UI.Icons
{
    /// <summary>Draws a cached SVG graphic into its content rectangle with UI Toolkit's Painter2D API.</summary>
    public sealed class SvgIcon : VisualElement
    {
        private readonly IReadOnlyList<SvgSubpath> m_Subpaths;
        private readonly SvgDocument m_Document;
        private bool m_Fill;
        private bool m_DrawingCallbacksRegistered;

        public string IconName { get; }

        public bool Fill
        {
            get => m_Fill;
            set
            {
                if (m_Fill == value)
                    return;
                m_Fill = value;
                MarkDirtyRepaint();
            }
        }

        public float Size
        {
            get => resolvedStyle.width;
            set
            {
                style.width = new Length(value, LengthUnit.Pixel);
                style.height = new Length(value, LengthUnit.Pixel);
            }
        }

        public SvgIcon(string iconName, bool fill = false)
            : this(iconName, IconRegistry.GetDocument(iconName), fill)
        {
        }

        internal SvgIcon(string iconName, SvgDocument document, bool fill)
        {
            IconName = iconName;
            m_Document = document;
            m_Subpaths = document.Subpaths;
            m_Fill = fill;
            style.width = new Length(16f, LengthUnit.Pixel);
            style.height = new Length(16f, LengthUnit.Pixel);
            style.flexShrink = 0f;
            pickingMode = PickingMode.Ignore;
            RegisterCallback<AttachToPanelEvent>(OnAttached);
            RegisterCallback<DetachFromPanelEvent>(OnDetached);
        }

        private void OnAttached(AttachToPanelEvent evt)
        {
            if (m_DrawingCallbacksRegistered)
                return;

            generateVisualContent += GenerateVisualContent;
            RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyleResolved);
            RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            m_DrawingCallbacksRegistered = true;
            MarkDirtyRepaint();
        }

        private void OnDetached(DetachFromPanelEvent evt)
        {
            if (!m_DrawingCallbacksRegistered)
                return;

            generateVisualContent -= GenerateVisualContent;
            UnregisterCallback<CustomStyleResolvedEvent>(OnCustomStyleResolved);
            UnregisterCallback<GeometryChangedEvent>(OnGeometryChanged);
            m_DrawingCallbacksRegistered = false;
        }

        private void OnCustomStyleResolved(CustomStyleResolvedEvent evt)
        {
            MarkDirtyRepaint();
        }

        private void OnGeometryChanged(GeometryChangedEvent evt)
        {
            MarkDirtyRepaint();
        }

        private void GenerateVisualContent(MeshGenerationContext context)
        {
            var transform = m_Document.FitTo(contentRect);
            if (transform.Scale <= 0f)
                return;

            var painter = context.painter2D;
            var currentColor = resolvedStyle.color;
            foreach (var subpath in m_Subpaths)
            {
                var pathStyle = subpath.Style;
                if (m_Fill && subpath.Closed)
                {
                    BuildPath(painter, subpath, transform, false);
                    painter.fillColor = currentColor;
                    painter.Fill();
                    continue;
                }

                if (m_Fill)
                {
                    var legacyStroke = new SvgPathStyle(SvgPaint.None, SvgPaint.CurrentColor, 2f,
                        SvgStrokeLineCap.Round, LineJoin.Round);
                    DrawStroke(painter, subpath, legacyStroke, transform, currentColor);
                    continue;
                }

                if (pathStyle.Fill.Kind != SvgPaintKind.None)
                {
                    BuildPath(painter, subpath, transform, false);
                    painter.fillColor = ResolveColor(pathStyle.Fill, currentColor);
                    painter.Fill();
                }
                if (pathStyle.Stroke.Kind != SvgPaintKind.None)
                    DrawStroke(painter, subpath, pathStyle, transform, currentColor);
            }
        }

        private static void DrawStroke(Painter2D painter, SvgSubpath subpath, SvgPathStyle pathStyle,
            SvgFitTransform transform, Color currentColor)
        {
            if (pathStyle.Stroke.Kind == SvgPaintKind.None)
                return;

            painter.lineWidth = pathStyle.StrokeWidth * transform.Scale;
            painter.lineCap = pathStyle.StrokeLineCap == SvgStrokeLineCap.Round ? LineCap.Round : LineCap.Butt;
            painter.lineJoin = pathStyle.StrokeLineJoin;
            painter.strokeColor = ResolveColor(pathStyle.Stroke, currentColor);
            // Unity 2022.3 Painter2D lacks square caps, so extend open endpoints by half the stroke width.
            BuildPath(painter, subpath, transform,
                pathStyle.StrokeLineCap == SvgStrokeLineCap.Square && !subpath.Closed);
            painter.Stroke();
        }

        private static void BuildPath(Painter2D painter, SvgSubpath subpath, SvgFitTransform transform,
            bool extendSquareCaps)
        {
            painter.BeginPath();
            var start = subpath.Start;
            var end = subpath.Start;
            if (subpath.Segments.Count > 0)
                end = subpath.Segments[subpath.Segments.Count - 1].End;

            var extension = extendSquareCaps ? subpath.Style.StrokeWidth * 0.5f : 0f;
            var startDirection = extendSquareCaps ? GetStartDirection(subpath) : Vector2.zero;
            var endDirection = extendSquareCaps ? GetEndDirection(subpath) : Vector2.zero;
            if (extendSquareCaps && extension > 0f)
            {
                start -= startDirection * extension;
                end += endDirection * extension;
            }

            painter.MoveTo(transform.TransformPoint(start));
            if (extendSquareCaps && extension > 0f)
                painter.LineTo(transform.TransformPoint(subpath.Start));
            foreach (var segment in subpath.Segments)
            {
                if (segment.IsCubic)
                {
                    painter.BezierCurveTo(
                        transform.TransformPoint(segment.Control1),
                        transform.TransformPoint(segment.Control2),
                        transform.TransformPoint(segment.End));
                }
                else
                {
                    painter.LineTo(transform.TransformPoint(segment.End));
                }
            }
            if (extendSquareCaps && extension > 0f)
                painter.LineTo(transform.TransformPoint(end));
            if (subpath.Closed)
                painter.ClosePath();
        }

        private static Vector2 GetStartDirection(SvgSubpath subpath)
        {
            if (subpath.Segments.Count == 0)
                return Vector2.zero;

            var first = subpath.Segments[0];
            var direction = first.IsCubic ? first.Control1 - subpath.Start : first.End - subpath.Start;
            if (direction.sqrMagnitude <= 1e-8f && first.IsCubic)
                direction = first.Control2 - subpath.Start;
            if (direction.sqrMagnitude <= 1e-8f)
                direction = first.End - subpath.Start;
            return direction.normalized;
        }

        private static Vector2 GetEndDirection(SvgSubpath subpath)
        {
            if (subpath.Segments.Count == 0)
                return Vector2.zero;

            var lastIndex = subpath.Segments.Count - 1;
            var last = subpath.Segments[lastIndex];
            var previous = lastIndex == 0 ? subpath.Start : subpath.Segments[lastIndex - 1].End;
            var direction = last.IsCubic ? last.End - last.Control2 : last.End - previous;
            if (direction.sqrMagnitude <= 1e-8f && last.IsCubic)
                direction = last.End - last.Control1;
            if (direction.sqrMagnitude <= 1e-8f)
                direction = last.End - subpath.Start;
            return direction.normalized;
        }

        private static Color ResolveColor(SvgPaint paint, Color currentColor)
        {
            return paint.Kind == SvgPaintKind.Color ? paint.Value : currentColor;
        }
    }

    /// <summary>Displays the SHIKI wordmark at a requested height using its SVG aspect ratio.</summary>
    public sealed class ShikiLogo : VisualElement
    {
        private const string WordmarkName = "brand/shiki-wordmark";
        private readonly SvgIcon m_Icon;
        private readonly float m_AspectRatio;
        private float m_Height;

        public float Height
        {
            get => m_Height;
            set
            {
                m_Height = Mathf.Max(0f, value);
                var width = m_Height * m_AspectRatio;
                style.width = width;
                style.height = m_Height;
                m_Icon.style.width = width;
                m_Icon.style.height = m_Height;
            }
        }

        public ShikiLogo(float height = 24f)
        {
            var document = IconRegistry.GetDocument(WordmarkName);
            m_AspectRatio = document.ViewBox.width / document.ViewBox.height;
            m_Icon = new SvgIcon(WordmarkName, document, false);
            AddToClassList("shiki-logo");
            style.flexShrink = 0f;
            Add(m_Icon);
            Height = height;
        }
    }
}
