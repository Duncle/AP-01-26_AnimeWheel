using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Role = AnimeWheel.Presentation.AppThemes.Role;

namespace AnimeWheel.Presentation
{
    internal sealed class ThemeIcon : VisualElement
    {
        private readonly AppThemes theme;
        private readonly string icon;
        private readonly bool filled;

        public ThemeIcon(AppThemes theme, string icon, bool filled = false)
        {
            this.theme = theme;
            this.icon = icon;
            this.filled = filled;
            pickingMode = PickingMode.Ignore;
            AddToClassList("icon");
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D pen = context.painter2D;
            Color ink = theme[ClassListContains("gold-text") ? Role.Gold : filled ? Role.OnAccent : Role.Text];
            pen.strokeColor = ink;
            pen.fillColor = ink;
            pen.lineWidth = Mathf.Max(1f, contentRect.width / 15f);
            pen.lineCap = LineCap.Round;
            pen.lineJoin = LineJoin.Round;

            switch (icon)
            {
                case "home":
                    Line(2, 11, 12, 3, 22, 11);
                    Line(5, 10, 5, 21, 10, 21, 10, 15, 14, 15, 14, 21, 19, 21, 19, 10);
                    break;
                case "add":
                    Line(12, 3, 12, 21);
                    Line(3, 12, 21, 12);
                    break;
                case "catalog":
                    Line(2, 8, 12, 3, 22, 8, 12, 13, 2, 8);
                    Line(2, 12, 12, 17, 22, 12);
                    Line(2, 16, 12, 21, 22, 16);
                    break;
                case "history":
                    Circle(12, 12, 9);
                    Line(12, 6, 12, 12, 16, 15);
                    break;
                case "music":
                    Line(8, 18, 8, 6, 20, 3, 20, 15);
                    Circle(5, 18, 3, true);
                    Circle(17, 15, 3, true);
                    break;
                case "settings":
                    Circle(12, 12, 6.8f);
                    Circle(12, 12, 2.5f);
                    Line(12, 2, 12, 5);
                    Line(12, 19, 12, 22);
                    Line(2, 12, 5, 12);
                    Line(19, 12, 22, 12);
                    Line(5, 5, 7, 7);
                    Line(17, 17, 19, 19);
                    Line(5, 19, 7, 17);
                    Line(17, 7, 19, 5);
                    break;
                case "menu":
                    Line(2, 5, 22, 5);
                    Line(2, 12, 22, 12);
                    Line(2, 19, 22, 19);
                    break;
                case "more":
                    Circle(12, 5, 1.6f, true);
                    Circle(12, 12, 1.6f, true);
                    Circle(12, 19, 1.6f, true);
                    break;
                case "chevron-up":
                    Line(5, 15, 12, 8, 19, 15);
                    break;
                case "snowflake":
                    Line(12, 2, 12, 22);
                    Line(3, 7, 21, 17);
                    Line(3, 17, 21, 7);
                    Line(9, 4, 12, 7, 15, 4);
                    Line(9, 20, 12, 17, 15, 20);
                    Line(3, 10, 7, 9, 6, 5);
                    Line(18, 19, 17, 15, 21, 14);
                    Line(3, 14, 7, 15, 6, 19);
                    Line(18, 5, 17, 9, 21, 10);
                    break;
                case "play":
                    Polygon(7, 3, 21, 12, 7, 21);
                    break;
                case "pause":
                    Polygon(6, 4, 10, 4, 10, 20, 6, 20);
                    Polygon(14, 4, 18, 4, 18, 20, 14, 20);
                    break;
                case "previous":
                    Polygon(19, 4, 8, 12, 19, 20);
                    Line(4, 4, 4, 20);
                    break;
                case "next":
                    Polygon(5, 4, 16, 12, 5, 20);
                    Line(20, 4, 20, 20);
                    break;
                case "volume":
                    Line(2, 8, 6, 8, 12, 3, 12, 21, 6, 16, 2, 16, 2, 8);
                    Line(16, 8, 18, 12, 16, 16);
                    Line(19, 5, 22, 12, 19, 19);
                    break;
                case "search":
                    Circle(10, 10, 6.5f);
                    Line(15, 15, 21, 21);
                    break;
                case "close":
                    Line(5, 5, 19, 19);
                    Line(19, 5, 5, 19);
                    break;
                case "arrow-left":
                    Line(21, 12, 3, 12, 10, 5);
                    Line(3, 12, 10, 19);
                    break;
                case "upload":
                case "download":
                    if (icon == "upload")
                    {
                        Line(12, 16, 12, 3, 7, 8);
                        Line(12, 3, 17, 8);
                    }
                    else
                    {
                        Line(12, 3, 12, 16, 7, 11);
                        Line(12, 16, 17, 11);
                    }
                    Line(3, 14, 3, 21, 21, 21, 21, 14);
                    break;
                case "grid":
                    Line(3, 3, 10, 3, 10, 10, 3, 10, 3, 3);
                    Line(14, 3, 21, 3, 21, 10, 14, 10, 14, 3);
                    Line(3, 14, 10, 14, 10, 21, 3, 21, 3, 14);
                    Line(14, 14, 21, 14, 21, 21, 14, 21, 14, 14);
                    break;
                case "people":
                    Circle(9, 7, 3.4f);
                    Circle(18, 7, 2.5f);
                    Line(2, 21, 2, 18, 5, 14, 13, 14, 16, 18, 16, 21, 2, 21);
                    Line(17, 14, 20, 14, 22, 17, 22, 21, 20, 21);
                    break;
                case "journal":
                    Line(3, 5, 21, 5, 21, 19, 3, 19, 3, 5);
                    Line(8, 10, 17, 10);
                    Line(8, 14, 17, 14);
                    break;
                case "check":
                    Line(5, 12, 10, 17, 20, 6);
                    break;
                case "trash":
                    Line(4, 6, 20, 6);
                    Line(9, 5, 9, 3, 15, 3, 15, 5);
                    Line(6, 6, 7, 21, 17, 21, 18, 6);
                    Line(10, 10, 10, 17);
                    Line(14, 10, 14, 17);
                    break;
                case "fullscreen":
                    Line(3, 8, 3, 3, 8, 3);
                    Line(16, 3, 21, 3, 21, 8);
                    Line(21, 16, 21, 21, 16, 21);
                    Line(8, 21, 3, 21, 3, 16);
                    break;
                default:
                    Circle(12, 12, 8);
                    Line(12, 11, 12, 16);
                    Line(12, 8, 12, 8.2f);
                    break;
            }

            Vector2 Point(float x, float y) => new(x * contentRect.width / 24f, y * contentRect.height / 24f);

            void Trace(float[] points)
            {
                pen.BeginPath();
                pen.MoveTo(Point(points[0], points[1]));
                for (int i = 2; i < points.Length; i += 2)
                    pen.LineTo(Point(points[i], points[i + 1]));
            }

            void Line(params float[] points)
            {
                Trace(points);
                pen.Stroke();
            }

            void Polygon(params float[] points)
            {
                Trace(points);
                pen.ClosePath();
                pen.Fill();
            }

            void Circle(float x, float y, float radius, bool fill = false)
            {
                pen.BeginPath();
                pen.Arc(Point(x, y), radius * contentRect.width / 24f, 0, 360);
                pen.ClosePath();
                if (fill)
                    pen.Fill();
                else
                    pen.Stroke();
            }
        }
    }

    internal sealed class WheelGraphic : VisualElement
    {
        private readonly AppThemes theme;
        private readonly IReadOnlyList<string> names;
        private readonly float[] boundaries;
        private readonly VisualElement rotor;
        private readonly VisualElement rim;
        private readonly Label caption;
        private readonly Label count;
        private readonly List<Label> labels = new();

        public WheelGraphic(AppThemes theme, IReadOnlyList<string> names, bool elimination, IReadOnlyList<int> weights)
        {
            this.theme = theme;
            this.names = names;
            boundaries = new float[names.Count + 1];
            long total = 0;
            foreach (int weight in weights)
                total += weight;
            long offset = 0;
            for (int i = 0; i < names.Count; i++)
            {
                offset += weights[i];
                boundaries[i + 1] = (float)(offset * 360.0 / total);
            }
            AddToClassList("wheel-graphic");
            pickingMode = PickingMode.Ignore;
            rotor = Absolute();
            rotor.generateVisualContent += DrawSectors;
            Add(rotor);
            if (names.Count is > 0 and <= 16)
            {
                foreach (string name in names)
                {
                    var label = new Label(name.Replace('\n', ' ').Replace('\r', ' '))
                    {
                        enableRichText = false,
                        pickingMode = PickingMode.Ignore
                    };
                    label.AddToClassList("sector-label");
                    labels.Add(label);
                    rotor.Add(label);
                }
            }

            rim = Absolute();
            rim.generateVisualContent += DrawRim;
            Add(rim);
            caption = new Label(elimination ? "Осталось" : "Участников") { pickingMode = PickingMode.Ignore };
            count = new Label(names.Count.ToString()) { pickingMode = PickingMode.Ignore };
            caption.AddToClassList("wheel-hub-caption");
            count.AddToClassList("wheel-hub-count");
            Add(caption);
            Add(count);
            RegisterCallback<GeometryChangedEvent>(evt =>
            {
                float size = evt.newRect.width;
                if (size <= 0)
                    return;
                PositionLabels(size);
            });
        }

        public float Angle { get; private set; }

        public void SetAngle(float angle)
        {
            Angle = angle;
            rotor.style.rotate = new Rotate(new Angle(angle));
        }

        public void RefreshColors()
        {
            caption.style.color = theme[Role.Text];
            count.style.color = theme[Role.Gold];
            for (int i = 0; i < labels.Count; i++)
            {
                Color fill = SectorColor(i);
                float luminance = fill.r * 0.299f + fill.g * 0.587f + fill.b * 0.114f;
                labels[i].style.color = luminance > 0.65f ? new Color(0.08f, 0.04f, 0.1f) : Color.white;
            }
            rotor.MarkDirtyRepaint();
            rim.MarkDirtyRepaint();
        }

        private static VisualElement Absolute()
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.AddToClassList("absolute");
            return element;
        }

        private void PositionLabels(float size)
        {
            Vector2 center = new(size / 2f, size / 2f);
            float diameter = Mathf.Max(0, size - 30f);
            float radius = diameter * 0.325f;
            float width = diameter * 0.292f;
            float height = Mathf.Clamp(size / 8.2f, 25f, 55f);
            for (int i = 0; i < labels.Count; i++)
            {
                float span = boundaries[i + 1] - boundaries[i];
                float degrees = -90f + (boundaries[i + 1] + boundaries[i]) / 2f;
                float radians = degrees * Mathf.Deg2Rad;
                var middle = center + new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * radius;
                Label label = labels[i];
                label.style.display = span < 15f || diameter < 170f ? DisplayStyle.None : DisplayStyle.Flex;
                label.style.left = middle.x - width / 2f;
                label.style.top = middle.y - height / 2f;
                label.style.width = width;
                label.style.height = height;
                label.style.fontSize = Mathf.Clamp(diameter / 32f, 10f, 18f);
                label.style.rotate = new Rotate(new Angle(degrees));
            }

            caption.style.display = diameter < 250f ? DisplayStyle.None : DisplayStyle.Flex;
            caption.style.top = center.y - diameter * 0.075f;
            caption.style.fontSize = Mathf.Clamp(diameter / 27f, 10f, 21f);
            float countSize = Mathf.Clamp(diameter / 9.6f, 12f, 53f);
            count.style.top = center.y - countSize * (diameter < 250f ? 0.62f : 0.19f);
            count.style.fontSize = countSize;
            RefreshColors();
        }

        private void DrawSectors(MeshGenerationContext context)
        {
            if (names.Count == 0 || !GetGeometry(out Vector2 center, out float radius))
                return;
            Painter2D pen = context.painter2D;
            pen.lineWidth = 0.6f;
            pen.strokeColor = new Color(1f, 1f, 1f, 0.43f);
            for (int i = 0; i < names.Count; i++)
            {
                float start = -90f + boundaries[i];
                float finish = -90f + boundaries[i + 1];
                pen.fillColor = SectorColor(i);
                pen.BeginPath();
                if (names.Count > 1)
                    pen.MoveTo(center);
                pen.Arc(center, radius, start, finish);
                pen.ClosePath();
                pen.Fill();
                if (names.Count is > 1 and <= 24)
                    pen.Stroke();
            }
        }

        private void DrawRim(MeshGenerationContext context)
        {
            if (!GetGeometry(out Vector2 center, out float radius))
                return;
            Painter2D pen = context.painter2D;
            pen.strokeColor = theme[Role.Gold];
            pen.lineWidth = 2.5f;
            pen.BeginPath();
            pen.Arc(center, radius, 0, 360);
            pen.ClosePath();
            if (names.Count == 0)
            {
                pen.fillColor = theme[Role.Panel];
                pen.Fill();
            }
            pen.Stroke();

            pen.fillColor = theme[Role.Background];
            pen.BeginPath();
            pen.Arc(center, radius * 0.323f, 0, 360);
            pen.ClosePath();
            pen.Fill();
            pen.Stroke();

            float top = center.y - radius - 5f;
            float arrow = Mathf.Clamp(radius * 0.076f, 8f, 18f);
            pen.fillColor = theme[Role.Gold];
            pen.strokeColor = theme[Role.Background];
            pen.lineJoin = LineJoin.Round;
            pen.lineWidth = 1.4f;
            pen.BeginPath();
            pen.MoveTo(new Vector2(center.x - arrow, Mathf.Max(2, top)));
            pen.LineTo(new Vector2(center.x + arrow, Mathf.Max(2, top)));
            pen.LineTo(new Vector2(center.x, top + arrow * 1.85f));
            pen.ClosePath();
            pen.Fill();
            pen.Stroke();
        }

        private Color SectorColor(int index) => SectorColor(theme, index, names.Count);

        internal static Color SectorColor(AppThemes theme, int index, int count)
        {
            float phase = count > 50 ? index * 0.618034f : index / Mathf.Max(1f, count);
            float range = Mathf.Repeat(phase, 1f) * 6f;
            int current = Mathf.FloorToInt(range);
            return Color.Lerp(theme[Role.Wheel1 + current], theme[Role.Wheel1 + (current + 1) % 6], range - current);
        }

        private bool GetGeometry(out Vector2 center, out float radius)
        {
            center = contentRect.center;
            radius = Mathf.Min(contentRect.width, contentRect.height) / 2f - 15f;
            return radius > 0;
        }
    }

    internal sealed class MatchHighlight : VisualElement
    {
        public MatchHighlight(AppThemes theme, bool selected, bool current)
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += context =>
            {
                var pen = context.painter2D;
                float w = contentRect.width, h = contentRect.height;
                if (w < 20 || h < 20)
                    return;
                Color gold = theme[Role.Gold], accent = theme[Role.Accent];
                float time = Time.unscaledTime;
                if (current)
                {
                    Outline(13, gold * new Color(1, 1, 1, 0.10f));
                    Outline(7, gold * new Color(1, 1, 1, 0.22f));
                    Outline(2, gold);
                    for (int i = 0; i < 32; i++)
                    {
                        float phase = Mathf.Repeat(time * 0.55f + i * 0.618f, 1);
                        float along = Mathf.Repeat(i * 0.371f + time * 0.03f, 1);
                        float d = 3 + phase * 7;
                        Vector2 p = (i % 4) switch
                        {
                            0 => new Vector2(w * along, -d),
                            1 => new Vector2(w + d, h * along),
                            2 => new Vector2(w * (1 - along), h + d),
                            _ => new Vector2(-d, h * (1 - along))
                        };
                        pen.fillColor = gold;
                        pen.BeginPath();
                        pen.Arc(p, 1.65f * Mathf.Sin(Mathf.PI * phase) + 0.1f, 0, 360);
                        pen.Fill();
                    }
                }
                if (selected)
                {
                    Outline(current ? 3 : 5, accent);
                    pen.fillColor = accent;
                    pen.BeginPath();
                    pen.MoveTo(new Vector2(w, h / 2 - 10));
                    pen.LineTo(new Vector2(w + 13, h / 2));
                    pen.LineTo(new Vector2(w, h / 2 + 10));
                    pen.ClosePath();
                    pen.Fill();
                }

                void Outline(float width, Color color)
                {
                    pen.lineWidth = width;
                    pen.strokeColor = color;
                    pen.BeginPath();
                    pen.MoveTo(new Vector2(9, 0));
                    pen.ArcTo(new Vector2(w, 0), new Vector2(w, h), 9);
                    pen.ArcTo(new Vector2(w, h), new Vector2(0, h), 9);
                    pen.ArcTo(new Vector2(0, h), Vector2.zero, 9);
                    pen.ArcTo(Vector2.zero, new Vector2(w, 0), 9);
                    pen.ClosePath();
                    pen.Stroke();
                }
            };
            if (current)
                schedule.Execute(MarkDirtyRepaint).Every(50);
        }
    }

    internal sealed class BracketGraphic : VisualElement
    {
        private readonly AppThemes theme;
        private readonly List<(Vector2 from, Vector2 to)> links = new();

        public BracketGraphic(AppThemes theme)
        {
            this.theme = theme;
            AddToClassList("bracket-graphic");
            generateVisualContent += DrawLinks;
        }

        public void Connect(Vector2 from, Vector2 to) => links.Add((from, to));

        private void DrawLinks(MeshGenerationContext context)
        {
            Painter2D pen = context.painter2D;
            pen.strokeColor = theme[Role.Muted];
            pen.lineWidth = 1.45f;
            pen.lineJoin = LineJoin.Round;
            foreach ((Vector2 from, Vector2 to) in links)
            {
                float elbow = (from.x + to.x) * 0.5f;
                pen.BeginPath();
                pen.MoveTo(from);
                pen.LineTo(new Vector2(elbow, from.y));
                pen.LineTo(new Vector2(elbow, to.y));
                pen.LineTo(to);
                pen.Stroke();
            }
        }
    }
}
