using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using UnityEngine;
using UnityEngine.UIElements;

namespace SHIKI.UI.Icons
{
    public struct SvgPathSegment
    {
        public Vector2 Control1 { get; }
        public Vector2 Control2 { get; }
        public Vector2 End { get; }
        public bool IsCubic { get; }

        internal SvgPathSegment(Vector2 end)
        {
            Control1 = default;
            Control2 = default;
            End = end;
            IsCubic = false;
        }

        internal SvgPathSegment(Vector2 control1, Vector2 control2, Vector2 end)
        {
            Control1 = control1;
            Control2 = control2;
            End = end;
            IsCubic = true;
        }
    }

    public enum SvgPaintKind
    {
        CurrentColor,
        None,
        Color
    }

    public enum SvgStrokeLineCap
    {
        Butt,
        Round,
        Square
    }

    public struct SvgPaint
    {
        public SvgPaintKind Kind { get; }
        public Color Value { get; }

        internal SvgPaint(SvgPaintKind kind, Color color)
        {
            Kind = kind;
            Value = color;
        }

        public static SvgPaint CurrentColor => new SvgPaint(SvgPaintKind.CurrentColor, UnityEngine.Color.white);
        public static SvgPaint None => new SvgPaint(SvgPaintKind.None, UnityEngine.Color.clear);
        internal static SvgPaint FromColor(Color color) => new SvgPaint(SvgPaintKind.Color, color);
    }

    public struct SvgPathStyle
    {
        public SvgPaint Fill { get; }
        public SvgPaint Stroke { get; }
        public float StrokeWidth { get; }
        public SvgStrokeLineCap StrokeLineCap { get; }
        public LineJoin StrokeLineJoin { get; }

        internal SvgPathStyle(SvgPaint fill, SvgPaint stroke, float strokeWidth,
            SvgStrokeLineCap strokeLineCap, LineJoin strokeLineJoin)
        {
            Fill = fill;
            Stroke = stroke;
            StrokeWidth = strokeWidth;
            StrokeLineCap = strokeLineCap;
            StrokeLineJoin = strokeLineJoin;
        }

        public static SvgPathStyle Default => new SvgPathStyle(
            SvgPaint.FromColor(UnityEngine.Color.black), SvgPaint.None, 1f,
            SvgStrokeLineCap.Butt, LineJoin.Miter);
    }

    public struct SvgFitTransform
    {
        public float Scale { get; }
        public Vector2 Offset { get; }

        internal SvgFitTransform(float scale, Vector2 offset)
        {
            Scale = scale;
            Offset = offset;
        }

        public Vector2 TransformPoint(Vector2 point) => Offset + point * Scale;
    }

    public sealed class SvgDocument
    {
        private readonly List<SvgSubpath> m_Subpaths;
        public Rect ViewBox { get; }
        public IReadOnlyList<SvgSubpath> Subpaths => m_Subpaths;

        internal SvgDocument(Rect viewBox, List<SvgSubpath> subpaths)
        {
            ViewBox = viewBox;
            m_Subpaths = subpaths;
        }

        public SvgFitTransform FitTo(Rect contentRect)
        {
            if (ViewBox.width <= 0f || ViewBox.height <= 0f ||
                contentRect.width <= 0f || contentRect.height <= 0f)
                return new SvgFitTransform(0f, Vector2.zero);

            var scale = Mathf.Min(contentRect.width / ViewBox.width, contentRect.height / ViewBox.height);
            var offset = new Vector2(
                contentRect.x + (contentRect.width - ViewBox.width * scale) * 0.5f - ViewBox.x * scale,
                contentRect.y + (contentRect.height - ViewBox.height * scale) * 0.5f - ViewBox.y * scale);
            return new SvgFitTransform(scale, offset);
        }
    }

    public sealed class SvgSubpath
    {
        private readonly List<SvgPathSegment> m_Segments = new List<SvgPathSegment>();

        public Vector2 Start { get; }
        public IReadOnlyList<SvgPathSegment> Segments => m_Segments;
        public bool Closed { get; internal set; }
        public SvgPathStyle Style { get; internal set; } = SvgPathStyle.Default;

        internal SvgSubpath(Vector2 start)
        {
            Start = start;
        }

        internal void AddLine(Vector2 end) => m_Segments.Add(new SvgPathSegment(end));
        internal void AddCubic(Vector2 control1, Vector2 control2, Vector2 end) =>
            m_Segments.Add(new SvgPathSegment(control1, control2, end));
    }

    /// <summary>Parses the SVG path and geometry subset used by SHIKI SVG assets.</summary>
    public static class SvgPathParser
    {
        private const float CircleKappa = 0.55228475f;
        private static readonly Regex TokenPattern = new Regex(
            @"[A-Za-z]|[-+]?(?:\d*\.\d+|\d+\.?\d*)(?:[eE][-+]?\d+)?",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex NumberPattern = new Regex(
            @"[-+]?(?:\d*\.\d+|\d+\.?\d*)(?:[eE][-+]?\d+)?",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static List<SvgSubpath> ParsePath(string pathData)
        {
            var result = new List<SvgSubpath>();
            if (string.IsNullOrWhiteSpace(pathData))
                return result;

            var tokens = new List<string>();
            foreach (Match match in TokenPattern.Matches(pathData))
                tokens.Add(match.Value);

            var index = 0;
            var command = '\0';
            var current = Vector2.zero;
            var subpathStart = Vector2.zero;
            SvgSubpath currentSubpath = null;
            var previousCommand = '\0';
            var lastCubicControl = Vector2.zero;
            var lastQuadraticControl = Vector2.zero;

            while (index < tokens.Count)
            {
                if (IsCommand(tokens[index]))
                {
                    command = tokens[index][0];
                    index++;
                    if (char.ToUpperInvariant(command) == 'Z')
                    {
                        if (currentSubpath != null)
                        {
                            currentSubpath.Closed = true;
                            current = subpathStart;
                        }

                        previousCommand = command;
                        command = '\0';
                        continue;
                    }
                }

                if (command == '\0')
                    throw new FormatException("SVG path data must begin with a command.");
                if (!HasNumber(tokens, index))
                    throw new FormatException("SVG path command is missing numeric parameters.");

                var relative = char.IsLower(command);
                switch (char.ToUpperInvariant(command))
                {
                    case 'M':
                    {
                        var point = ReadPoint(tokens, ref index, relative, current);
                        current = point;
                        subpathStart = point;
                        currentSubpath = new SvgSubpath(point);
                        result.Add(currentSubpath);
                        previousCommand = command;
                        command = relative ? 'l' : 'L';
                        break;
                    }
                    case 'L':
                    {
                        EnsureSubpath(currentSubpath);
                        current = ReadPoint(tokens, ref index, relative, current);
                        currentSubpath.AddLine(current);
                        previousCommand = command;
                        break;
                    }
                    case 'H':
                    {
                        EnsureSubpath(currentSubpath);
                        var x = ReadNumber(tokens, ref index);
                        current = new Vector2(relative ? current.x + x : x, current.y);
                        currentSubpath.AddLine(current);
                        previousCommand = command;
                        break;
                    }
                    case 'V':
                    {
                        EnsureSubpath(currentSubpath);
                        var y = ReadNumber(tokens, ref index);
                        current = new Vector2(current.x, relative ? current.y + y : y);
                        currentSubpath.AddLine(current);
                        previousCommand = command;
                        break;
                    }
                    case 'C':
                    {
                        EnsureSubpath(currentSubpath);
                        var control1 = ReadPoint(tokens, ref index, relative, current);
                        var control2 = ReadPoint(tokens, ref index, relative, current);
                        var end = ReadPoint(tokens, ref index, relative, current);
                        currentSubpath.AddCubic(control1, control2, end);
                        current = end;
                        lastCubicControl = control2;
                        previousCommand = command;
                        break;
                    }
                    case 'S':
                    {
                        EnsureSubpath(currentSubpath);
                        var control1 = IsCubicCommand(previousCommand)
                            ? current * 2f - lastCubicControl
                            : current;
                        var control2 = ReadPoint(tokens, ref index, relative, current);
                        var end = ReadPoint(tokens, ref index, relative, current);
                        currentSubpath.AddCubic(control1, control2, end);
                        current = end;
                        lastCubicControl = control2;
                        previousCommand = command;
                        break;
                    }
                    case 'Q':
                    {
                        EnsureSubpath(currentSubpath);
                        var quadraticControl = ReadPoint(tokens, ref index, relative, current);
                        var end = ReadPoint(tokens, ref index, relative, current);
                        AddQuadratic(currentSubpath, current, quadraticControl, end);
                        current = end;
                        lastQuadraticControl = quadraticControl;
                        previousCommand = command;
                        break;
                    }
                    case 'T':
                    {
                        EnsureSubpath(currentSubpath);
                        var quadraticControl = IsQuadraticCommand(previousCommand)
                            ? current * 2f - lastQuadraticControl
                            : current;
                        var end = ReadPoint(tokens, ref index, relative, current);
                        AddQuadratic(currentSubpath, current, quadraticControl, end);
                        current = end;
                        lastQuadraticControl = quadraticControl;
                        previousCommand = command;
                        break;
                    }
                    case 'A':
                    {
                        EnsureSubpath(currentSubpath);
                        var rx = ReadNumber(tokens, ref index);
                        var ry = ReadNumber(tokens, ref index);
                        var rotation = ReadNumber(tokens, ref index);
                        var largeArc = ReadNumber(tokens, ref index) >= 0.5f;
                        var sweep = ReadNumber(tokens, ref index) >= 0.5f;
                        var end = ReadPoint(tokens, ref index, relative, current);
                        AppendArc(currentSubpath, current, rx, ry, rotation, largeArc, sweep, end);
                        current = end;
                        previousCommand = command;
                        break;
                    }
                    default:
                        throw new FormatException("Unsupported SVG path command: " + command);
                }

                if (index < tokens.Count && IsCommand(tokens[index]))
                    continue;
                if (index >= tokens.Count)
                    continue;
                if (command == '\0')
                    throw new FormatException("Unexpected SVG path token.");
            }

            return result;
        }

        public static List<SvgSubpath> ParseSvg(string svgSource)
        {
            return new List<SvgSubpath>(ParseSvgDocument(svgSource).Subpaths);
        }

        public static SvgDocument ParseSvgDocument(string svgSource)
        {
            var result = new List<SvgSubpath>();
            if (string.IsNullOrWhiteSpace(svgSource))
                return new SvgDocument(new Rect(0f, 0f, 24f, 24f), result);

            var xmlDocument = new XmlDocument { XmlResolver = null };
            xmlDocument.LoadXml(svgSource);
            var root = xmlDocument.DocumentElement;
            var viewBox = root != null ? ParseViewBox(root.GetAttribute("viewBox")) : new Rect(0f, 0f, 24f, 24f);
            if (root != null)
                ParseElement(root, result, new SvgInheritedStyle());
            return new SvgDocument(viewBox, result);
        }

        private static void ParseElement(XmlElement element, List<SvgSubpath> result, SvgInheritedStyle inheritedStyle)
        {
            var style = new SvgInheritedStyle(inheritedStyle);
            style.Apply(element);
            var firstSubpath = result.Count;
            var name = element.LocalName.ToLowerInvariant();
            switch (name)
            {
                case "path":
                    result.AddRange(ParsePath(element.GetAttribute("d")));
                    break;
                case "circle":
                {
                    var center = new Vector2(Attribute(element, "cx"), Attribute(element, "cy"));
                    AddEllipse(result, center, Attribute(element, "r"), Attribute(element, "r"));
                    break;
                }
                case "ellipse":
                {
                    var center = new Vector2(Attribute(element, "cx"), Attribute(element, "cy"));
                    AddEllipse(result, center, Attribute(element, "rx"), Attribute(element, "ry"));
                    break;
                }
                case "rect":
                    AddRectangle(result, element);
                    break;
                case "line":
                {
                    var start = new Vector2(Attribute(element, "x1"), Attribute(element, "y1"));
                    var end = new Vector2(Attribute(element, "x2"), Attribute(element, "y2"));
                    var line = new SvgSubpath(start);
                    line.AddLine(end);
                    result.Add(line);
                    break;
                }
                case "polyline":
                case "polygon":
                    AddPoints(result, element, name == "polygon");
                    break;
            }

            var pathStyle = style.ToPathStyle();
            for (var index = firstSubpath; index < result.Count; index++)
                result[index].Style = pathStyle;

            foreach (XmlNode child in element.ChildNodes)
            {
                if (child is XmlElement childElement)
                    ParseElement(childElement, result, style);
            }
        }

        private static Rect ParseViewBox(string viewBox)
        {
            var matches = NumberPattern.Matches(viewBox ?? string.Empty);
            if (matches.Count != 4)
                return new Rect(0f, 0f, 24f, 24f);

            var x = ParseFloat(matches[0].Value);
            var y = ParseFloat(matches[1].Value);
            var width = ParseFloat(matches[2].Value);
            var height = ParseFloat(matches[3].Value);
            return width > 0f && height > 0f
                ? new Rect(x, y, width, height)
                : new Rect(0f, 0f, 24f, 24f);
        }

        private sealed class SvgInheritedStyle
        {
            private SvgPaint m_Fill = SvgPaint.FromColor(UnityEngine.Color.black);
            private SvgPaint m_Stroke = SvgPaint.None;
            private float m_StrokeWidth = 1f;
            private SvgStrokeLineCap m_StrokeLineCap = SvgStrokeLineCap.Butt;
            private LineJoin m_StrokeLineJoin = LineJoin.Miter;

            internal SvgInheritedStyle()
            {
            }

            internal SvgInheritedStyle(SvgInheritedStyle parent)
            {
                m_Fill = parent.m_Fill;
                m_Stroke = parent.m_Stroke;
                m_StrokeWidth = parent.m_StrokeWidth;
                m_StrokeLineCap = parent.m_StrokeLineCap;
                m_StrokeLineJoin = parent.m_StrokeLineJoin;
            }

            internal void Apply(XmlElement element)
            {
                if (TryGetStyleValue(element, "fill", out var fill) && !IsInherited(fill))
                    m_Fill = ParsePaint(fill);
                if (TryGetStyleValue(element, "stroke", out var stroke) && !IsInherited(stroke))
                    m_Stroke = ParsePaint(stroke);
                if (TryGetStyleValue(element, "stroke-width", out var strokeWidth) && !IsInherited(strokeWidth))
                {
                    var match = NumberPattern.Match(strokeWidth);
                    if (match.Success)
                    {
                        var width = ParseFloat(match.Value);
                        if (width >= 0f)
                            m_StrokeWidth = width;
                    }
                }
                if (TryGetStyleValue(element, "stroke-linecap", out var lineCap) && !IsInherited(lineCap))
                {
                    switch (lineCap.Trim().ToLowerInvariant())
                    {
                        case "butt": m_StrokeLineCap = SvgStrokeLineCap.Butt; break;
                        case "round": m_StrokeLineCap = SvgStrokeLineCap.Round; break;
                        case "square": m_StrokeLineCap = SvgStrokeLineCap.Square; break;
                    }
                }
                if (TryGetStyleValue(element, "stroke-linejoin", out var lineJoin) && !IsInherited(lineJoin))
                {
                    switch (lineJoin.Trim().ToLowerInvariant())
                    {
                        case "miter": m_StrokeLineJoin = LineJoin.Miter; break;
                        case "round": m_StrokeLineJoin = LineJoin.Round; break;
                        case "bevel": m_StrokeLineJoin = LineJoin.Bevel; break;
                    }
                }
            }

            internal SvgPathStyle ToPathStyle() => new SvgPathStyle(
                m_Fill, m_Stroke, m_StrokeWidth, m_StrokeLineCap, m_StrokeLineJoin);
        }

        private static bool TryGetStyleValue(XmlElement element, string property, out string value)
        {
            value = element.HasAttribute(property) ? element.GetAttribute(property).Trim() : null;
            if (!element.HasAttribute("style"))
                return value != null;

            var declarations = element.GetAttribute("style").Split(';');
            foreach (var declaration in declarations)
            {
                var separator = declaration.IndexOf(':');
                if (separator < 0 || !string.Equals(declaration.Substring(0, separator).Trim(), property,
                        StringComparison.OrdinalIgnoreCase))
                    continue;
                value = declaration.Substring(separator + 1).Trim();
                return true;
            }
            return value != null;
        }

        private static bool IsInherited(string value) =>
            string.Equals(value, "inherit", StringComparison.OrdinalIgnoreCase);

        private static SvgPaint ParsePaint(string value)
        {
            if (string.Equals(value, "none", StringComparison.OrdinalIgnoreCase))
                return SvgPaint.None;
            if (string.Equals(value, "currentColor", StringComparison.OrdinalIgnoreCase))
                return SvgPaint.CurrentColor;
            if (ColorUtility.TryParseHtmlString(value, out var color))
                return SvgPaint.FromColor(color);
            return SvgPaint.CurrentColor;
        }

        private static void AddEllipse(List<SvgSubpath> result, Vector2 center, float rx, float ry)
        {
            if (rx <= 0f || ry <= 0f)
                return;

            var right = new Vector2(center.x + rx, center.y);
            var subpath = new SvgSubpath(right);
            var kx = rx * CircleKappa;
            var ky = ry * CircleKappa;
            subpath.AddCubic(new Vector2(center.x + rx, center.y + ky),
                new Vector2(center.x + kx, center.y + ry), new Vector2(center.x, center.y + ry));
            subpath.AddCubic(new Vector2(center.x - kx, center.y + ry),
                new Vector2(center.x - rx, center.y + ky), new Vector2(center.x - rx, center.y));
            subpath.AddCubic(new Vector2(center.x - rx, center.y - ky),
                new Vector2(center.x - kx, center.y - ry), new Vector2(center.x, center.y - ry));
            subpath.AddCubic(new Vector2(center.x + kx, center.y - ry),
                new Vector2(center.x + rx, center.y - ky), right);
            subpath.Closed = true;
            result.Add(subpath);
        }

        private static void AddRectangle(List<SvgSubpath> result, XmlElement element)
        {
            var x = Attribute(element, "x");
            var y = Attribute(element, "y");
            var width = Attribute(element, "width");
            var height = Attribute(element, "height");
            if (width <= 0f || height <= 0f)
                return;

            var radiusX = Attribute(element, "rx");
            var radiusY = Attribute(element, "ry");
            if (!element.HasAttribute("rx"))
                radiusX = radiusY;
            if (!element.HasAttribute("ry"))
                radiusY = radiusX;
            if (radiusX <= 0f && radiusY <= 0f)
            {
                var rectangle = new SvgSubpath(new Vector2(x, y));
                rectangle.AddLine(new Vector2(x + width, y));
                rectangle.AddLine(new Vector2(x + width, y + height));
                rectangle.AddLine(new Vector2(x, y + height));
                rectangle.Closed = true;
                result.Add(rectangle);
                return;
            }

            var radius = Mathf.Min(Mathf.Max(radiusX, 0f), Mathf.Max(radiusY, 0f), width * 0.5f, height * 0.5f);
            if (radius <= 0f)
            {
                var plainRectangle = new SvgSubpath(new Vector2(x, y));
                plainRectangle.AddLine(new Vector2(x + width, y));
                plainRectangle.AddLine(new Vector2(x + width, y + height));
                plainRectangle.AddLine(new Vector2(x, y + height));
                plainRectangle.Closed = true;
                result.Add(plainRectangle);
                return;
            }

            var k = radius * CircleKappa;
            var rounded = new SvgSubpath(new Vector2(x + radius, y));
            rounded.AddLine(new Vector2(x + width - radius, y));
            rounded.AddCubic(new Vector2(x + width - radius + k, y),
                new Vector2(x + width, y + radius - k), new Vector2(x + width, y + radius));
            rounded.AddLine(new Vector2(x + width, y + height - radius));
            rounded.AddCubic(new Vector2(x + width, y + height - radius + k),
                new Vector2(x + width - radius + k, y + height), new Vector2(x + width - radius, y + height));
            rounded.AddLine(new Vector2(x + radius, y + height));
            rounded.AddCubic(new Vector2(x + radius - k, y + height),
                new Vector2(x, y + height - radius + k), new Vector2(x, y + height - radius));
            rounded.AddLine(new Vector2(x, y + radius));
            rounded.AddCubic(new Vector2(x, y + radius - k),
                new Vector2(x + radius - k, y), new Vector2(x + radius, y));
            rounded.Closed = true;
            result.Add(rounded);
        }

        private static void AddPoints(List<SvgSubpath> result, XmlElement element, bool closed)
        {
            var values = new List<float>();
            foreach (Match match in Regex.Matches(element.GetAttribute("points"),
                         @"[-+]?(?:\d*\.\d+|\d+\.?\d*)(?:[eE][-+]?\d+)?",
                         RegexOptions.CultureInvariant))
            {
                values.Add(ParseFloat(match.Value));
            }

            if (values.Count < 2)
                return;

            var first = new Vector2(values[0], values[1]);
            var subpath = new SvgSubpath(first);
            for (var index = 2; index + 1 < values.Count; index += 2)
                subpath.AddLine(new Vector2(values[index], values[index + 1]));
            subpath.Closed = closed;
            result.Add(subpath);
        }

        private static void AddQuadratic(SvgSubpath subpath, Vector2 start, Vector2 control, Vector2 end)
        {
            var first = start + (control - start) * (2f / 3f);
            var second = end + (control - end) * (2f / 3f);
            subpath.AddCubic(first, second, end);
        }

        private static void AppendArc(SvgSubpath subpath, Vector2 start, float radiusX, float radiusY,
            float rotationDegrees, bool largeArc, bool sweep, Vector2 end)
        {
            var rx = Math.Abs((double)radiusX);
            var ry = Math.Abs((double)radiusY);
            if (start == end)
                return;
            if (rx < 1e-12 || ry < 1e-12)
            {
                subpath.AddLine(end);
                return;
            }

            var phi = rotationDegrees * (Math.PI / 180.0);
            var cosine = Math.Cos(phi);
            var sine = Math.Sin(phi);
            var dx = (start.x - end.x) * 0.5;
            var dy = (start.y - end.y) * 0.5;
            var xPrime = cosine * dx + sine * dy;
            var yPrime = -sine * dx + cosine * dy;
            var lambda = xPrime * xPrime / (rx * rx) + yPrime * yPrime / (ry * ry);
            if (lambda > 1.0)
            {
                var scale = Math.Sqrt(lambda);
                rx *= scale;
                ry *= scale;
            }

            var rxSquared = rx * rx;
            var rySquared = ry * ry;
            var xPrimeSquared = xPrime * xPrime;
            var yPrimeSquared = yPrime * yPrime;
            var denominator = rxSquared * yPrimeSquared + rySquared * xPrimeSquared;
            var numerator = Math.Max(0.0, rxSquared * rySquared - rxSquared * yPrimeSquared - rySquared * xPrimeSquared);
            var sign = largeArc == sweep ? -1.0 : 1.0;
            var coefficient = denominator <= 1e-18 ? 0.0 : sign * Math.Sqrt(numerator / denominator);
            var centerPrimeX = coefficient * rx * yPrime / ry;
            var centerPrimeY = coefficient * -ry * xPrime / rx;
            var centerX = cosine * centerPrimeX - sine * centerPrimeY + (start.x + end.x) * 0.5;
            var centerY = sine * centerPrimeX + cosine * centerPrimeY + (start.y + end.y) * 0.5;

            var ux = (xPrime - centerPrimeX) / rx;
            var uy = (yPrime - centerPrimeY) / ry;
            var vx = (-xPrime - centerPrimeX) / rx;
            var vy = (-yPrime - centerPrimeY) / ry;
            var startAngle = Math.Atan2(uy, ux);
            var delta = Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy);
            if (!sweep && delta > 0.0)
                delta -= Math.PI * 2.0;
            else if (sweep && delta < 0.0)
                delta += Math.PI * 2.0;

            var segmentCount = Math.Max(1, (int)Math.Ceiling(Math.Abs(delta) / (Math.PI * 0.5)));
            var step = delta / segmentCount;
            for (var segment = 0; segment < segmentCount; segment++)
            {
                var a0 = startAngle + step * segment;
                var a1 = a0 + step;
                var factor = 4.0 / 3.0 * Math.Tan((a1 - a0) * 0.25);
                var p0 = EllipsePoint(centerX, centerY, rx, ry, cosine, sine, a0);
                var p1 = EllipsePoint(centerX, centerY, rx, ry, cosine, sine, a1);
                var d0 = EllipseDerivative(rx, ry, cosine, sine, a0);
                var d1 = EllipseDerivative(rx, ry, cosine, sine, a1);
                var vectorFactor = (float)factor;
                var control1 = p0 + d0 * vectorFactor;
                var control2 = p1 - d1 * vectorFactor;
                if (segment == segmentCount - 1)
                    p1 = end;
                subpath.AddCubic(control1, control2, p1);
            }
        }

        private static Vector2 EllipsePoint(double centerX, double centerY, double rx, double ry,
            double cosine, double sine, double angle)
        {
            var x = rx * Math.Cos(angle);
            var y = ry * Math.Sin(angle);
            return new Vector2((float)(centerX + cosine * x - sine * y),
                (float)(centerY + sine * x + cosine * y));
        }

        private static Vector2 EllipseDerivative(double rx, double ry, double cosine, double sine, double angle)
        {
            var x = -rx * Math.Sin(angle);
            var y = ry * Math.Cos(angle);
            return new Vector2((float)(cosine * x - sine * y), (float)(sine * x + cosine * y));
        }

        private static Vector2 ReadPoint(List<string> tokens, ref int index, bool relative, Vector2 origin)
        {
            var x = ReadNumber(tokens, ref index);
            var y = ReadNumber(tokens, ref index);
            return relative ? origin + new Vector2(x, y) : new Vector2(x, y);
        }

        private static float ReadNumber(List<string> tokens, ref int index)
        {
            if (index >= tokens.Count || IsCommand(tokens[index]))
                throw new FormatException("SVG path command is missing numeric parameters.");
            return ParseFloat(tokens[index++]);
        }

        private static float ParseFloat(string value)
        {
            return float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static float Attribute(XmlElement element, string name, float defaultValue = 0f)
        {
            if (!element.HasAttribute(name))
                return defaultValue;
            return ParseFloat(element.GetAttribute(name));
        }

        private static bool HasNumber(List<string> tokens, int index)
        {
            return index < tokens.Count && !IsCommand(tokens[index]);
        }

        private static bool IsCommand(string token)
        {
            return token.Length == 1 && char.IsLetter(token[0]);
        }

        private static bool IsCubicCommand(char command)
        {
            var upper = char.ToUpperInvariant(command);
            return upper == 'C' || upper == 'S';
        }

        private static bool IsQuadraticCommand(char command)
        {
            var upper = char.ToUpperInvariant(command);
            return upper == 'Q' || upper == 'T';
        }

        private static void EnsureSubpath(SvgSubpath subpath)
        {
            if (subpath == null)
                throw new FormatException("SVG path must start with a move command.");
        }
    }
}
