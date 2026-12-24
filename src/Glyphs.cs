using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CursoresGlow
{
    public enum PartKind { Body, Facet, Detail }

    public class Part
    {
        public GraphicsPath Path;
        public float Width;          // 0 = filled shape, otherwise a line this thick
        public PartKind Kind;
    }

    /// <summary>The 17 Windows roles, in the order a scheme lists them.</summary>
    public class Role
    {
        public readonly string Key, Label;
        Role(string key, string label) { Key = key; Label = label; }

        public static readonly Role[] All =
        {
            new Role("Arrow", "Normal"), new Role("Help", "Ayuda"), new Role("AppStarting", "Trabajando"),
            new Role("Wait", "Ocupado"), new Role("Crosshair", "Precisión"), new Role("IBeam", "Texto"),
            new Role("NWPen", "Lápiz"), new Role("No", "No disponible"), new Role("SizeNS", "Alto"),
            new Role("SizeWE", "Ancho"), new Role("SizeNWSE", "Diagonal 1"), new Role("SizeNESW", "Diagonal 2"),
            new Role("SizeAll", "Mover"), new Role("UpArrow", "Alternativo"), new Role("Hand", "Vínculo"),
            new Role("Pin", "Ubicación"), new Role("Person", "Persona")
        };
    }

    /// <summary>Shape of one cursor in a 32 x 32 space.</summary>
    public class Glyph : IDisposable
    {
        public readonly List<Part> Parts = new List<Part>();
        public PointF Hot;
        public bool Spins;
        public PointF SpinCenter;
        public float SpinRadius, SpinWidth;
        public readonly bool Angular;

        Glyph(bool angular) { Angular = angular; }

        public void Dispose() { foreach (Part p in Parts) p.Path.Dispose(); }

        public static Glyph For(string role, Style style)
        {
            var g = new Glyph(style == Style.Gamer);
            switch (role)
            {
                case "Arrow": g.Arrow(); break;
                case "Help": g.Arrow(); g.Question(); break;
                case "AppStarting": g.Arrow(); g.Spinner(23.2f, 23.2f, 4.3f, 2.6f); break;
                case "Wait": g.Spinner(16, 16, 9.2f, 4.4f); g.Hot = new PointF(16, 16); break;
                case "Crosshair": g.Crosshair(); break;
                case "IBeam": g.IBeam(); break;
                case "NWPen": g.Pen(); break;
                case "No": g.Arrow(); g.Forbidden(); break;
                case "SizeNS": g.DoubleArrow(0, 11.5f, 4.9f); break;
                case "SizeWE": g.DoubleArrow(90, 11.5f, 4.9f); break;
                case "SizeNWSE": g.DoubleArrow(-45, 12f, 4.9f); break;
                case "SizeNESW": g.DoubleArrow(45, 12f, 4.9f); break;
                case "SizeAll": float w = g.Angular ? 3.4f : 4f; g.DoubleArrow(0, 12.5f, w); g.DoubleArrow(90, 12.5f, w); break;
                case "UpArrow": g.Up(); break;
                case "Hand": g.HandShape(); break;
                case "Pin": g.Arrow(); g.PinBadge(); break;
                case "Person": g.Arrow(); g.PersonBadge(); break;
                default: throw new ArgumentException(role);
            }
            return g;
        }

        void Poly(PartKind kind, params float[] xy)
        {
            var pts = new PointF[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[2 * i], xy[2 * i + 1]);
            var path = new GraphicsPath();
            path.AddPolygon(pts);
            Parts.Add(new Part { Path = path, Kind = kind });
        }

        void Line(PartKind kind, float width, params float[] xy)
        {
            var pts = new PointF[xy.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[2 * i], xy[2 * i + 1]);
            var path = new GraphicsPath();
            path.AddLines(pts);
            Parts.Add(new Part { Path = path, Width = width, Kind = kind });
        }

        void Arrow()
        {
            Hot = new PointF(4, 3);
            if (Angular)
            {
                Poly(PartKind.Body, 4.5f, 3.5f, 23.5f, 12f, 15.2f, 14.2f, 13f, 22.5f);
                Poly(PartKind.Facet, 4.5f, 3.5f, 23.5f, 12f, 15.2f, 14.2f);
            }
            else
                Poly(PartKind.Body, 4.8f, 3.6f, 4.8f, 21.4f, 9f, 17.6f, 12.1f, 24.4f, 15.3f, 23f, 12.2f, 16.3f, 17.9f, 16f);
        }

        void Question()
        {
            var path = new GraphicsPath();
            if (Angular)
                path.AddLines(new[] { new PointF(20, 18.8f), new PointF(21.4f, 17.4f), new PointF(24.8f, 17.4f),
                    new PointF(26, 18.8f), new PointF(26, 20.4f), new PointF(23, 22.6f), new PointF(23, 23.8f) });
            else
            {
                path.AddArc(20.2f, 16.6f, 5.8f, 5.8f, 190, 225);
                path.AddLine(23.1f, 22.9f, 23.1f, 23.8f);
            }
            Parts.Add(new Part { Path = path, Width = 2f });
            Line(PartKind.Body, 2.2f, 23.05f, 27.1f, 23.05f, 27.6f);
        }

        void Spinner(float x, float y, float radius, float width)
        {
            Spins = true;
            SpinCenter = new PointF(x, y);
            SpinRadius = radius;
            SpinWidth = width;
            var path = new GraphicsPath();
            const int n = 60;
            var pts = new PointF[Angular ? 6 : n];
            for (int i = 0; i < pts.Length; i++) pts[i] = RingPoint(i / (float)pts.Length);
            path.AddPolygon(pts);
            Parts.Add(new Part { Path = path, Width = width });
        }

        /// <summary>Point of the ring at t (0..1): a circle, or a hexagon in the gamer style.</summary>
        public PointF RingPoint(float t)
        {
            t = t - (float)Math.Floor(t);
            if (!Angular) return Polar(t);
            float k = t * 6;
            int i = (int)k;
            PointF a = Polar(i / 6f), b = Polar((i + 1) / 6f);
            return new PointF(a.X + (b.X - a.X) * (k - i), a.Y + (b.Y - a.Y) * (k - i));
        }

        PointF Polar(float t)
        {
            double a = t * 2 * Math.PI - Math.PI / 2;
            return new PointF(SpinCenter.X + SpinRadius * (float)Math.Cos(a), SpinCenter.Y + SpinRadius * (float)Math.Sin(a));
        }

        void Crosshair()
        {
            Hot = new PointF(16, 16);
            const float near = 3.6f, far = 11.5f, w = 1.5f;
            Line(PartKind.Body, w, 16, 16 - far, 16, 16 - near);
            Line(PartKind.Body, w, 16, 16 + near, 16, 16 + far);
            Line(PartKind.Body, w, 16 - far, 16, 16 - near, 16);
            Line(PartKind.Body, w, 16 + near, 16, 16 + far, 16);
            if (Angular) Poly(PartKind.Body, 16, 15.1f, 16.9f, 16, 16, 16.9f, 15.1f, 16);
        }

        void IBeam()
        {
            Hot = new PointF(16, 16);
            if (Angular)
            {
                Line(PartKind.Body, 1.6f, 12, 5, 14.4f, 5, 16, 6.8f, 17.6f, 5, 20, 5);
                Line(PartKind.Body, 1.6f, 12, 27, 14.4f, 27, 16, 25.2f, 17.6f, 27, 20, 27);
                Line(PartKind.Body, 1.6f, 16, 6.8f, 16, 25.2f);
                return;
            }
            Line(PartKind.Body, 1.6f, 12.4f, 5.4f, 19.6f, 5.4f);
            Line(PartKind.Body, 1.6f, 12.4f, 26.6f, 19.6f, 26.6f);
            Line(PartKind.Body, 1.6f, 16, 5.4f, 16, 26.6f);
        }

        void Pen()
        {
            Hot = new PointF(5, 27);
            Poly(PartKind.Body, 5.4f, 26.6f, 7.4f, 20.2f, 21.6f, 6f, 26f, 10.4f, 11.8f, 24.6f);
            Line(PartKind.Detail, 1f, 18.6f, 9f, 23f, 13.4f);
            if (Angular) Poly(PartKind.Facet, 5.4f, 26.6f, 7.4f, 20.2f, 11.8f, 24.6f);
        }

        void Forbidden()
        {
            var ring = new GraphicsPath();
            ring.AddEllipse(18.8f, 18.8f, 8.8f, 8.8f);
            Parts.Add(new Part { Path = ring, Width = 1.8f });
            Line(PartKind.Body, 1.8f, 20.3f, 20.3f, 26.1f, 26.1f);
        }

        void DoubleArrow(float angle, float half, float w)
        {
            Hot = new PointF(16, 16);
            float t = 16 - half, b = 16 + half, back = (Angular ? 1.4f : 1.2f) * w, neck = Angular ? back - 1.8f : back;
            var path = new GraphicsPath();
            path.AddPolygon(new[] {
                new PointF(16, t), new PointF(16 + w, t + back), new PointF(17.5f, t + neck),
                new PointF(17.5f, b - neck), new PointF(16 + w, b - back), new PointF(16, b),
                new PointF(16 - w, b - back), new PointF(14.5f, b - neck),
                new PointF(14.5f, t + neck), new PointF(16 - w, t + back) });
            using (var m = new Matrix()) { m.RotateAt(angle, new PointF(16, 16)); path.Transform(m); }
            Parts.Add(new Part { Path = path });
        }

        void Up()
        {
            Hot = new PointF(16, 4);
            float back = Angular ? 14f : 12.4f;
            Poly(PartKind.Body, 16, 4.4f, 22.4f, back, 17.9f, 12.2f, 17.9f, 27, 14.1f, 27, 14.1f, 12.2f, 9.6f, back);
            if (Angular) Poly(PartKind.Facet, 16, 4.4f, 22.4f, back, 17.9f, 12.2f, 16, 12.2f);
        }

        void HandShape()
        {
            Hot = new PointF(12.5f, 4);
            if (Angular)
            {
                Poly(PartKind.Body, 10.6f, 6.4f, 12.5f, 4, 14.4f, 6.4f, 14.4f, 12.4f, 17.6f, 12.4f, 18.4f, 13.6f, 21.2f, 13.6f,
                    22, 14.8f, 24, 14.8f, 25.4f, 16.6f, 25.4f, 22, 22.6f, 27.6f, 13.6f, 27.6f, 6.4f, 19.6f, 6.4f, 16.8f,
                    8.2f, 16.2f, 10.6f, 18.2f);
                Poly(PartKind.Facet, 12.5f, 4, 14.4f, 6.4f, 14.4f, 12.4f, 12.5f, 14.4f);
            }
            else
            {
                Line(PartKind.Body, 3.7f, 12.5f, 6, 12.5f, 19);
                Line(PartKind.Body, 3.6f, 16.1f, 13.2f, 16.1f, 20);
                Line(PartKind.Body, 3.6f, 19.6f, 14, 19.6f, 21);
                Line(PartKind.Body, 3.5f, 23f, 15.4f, 23f, 21);
                Line(PartKind.Body, 3.7f, 7.6f, 17.6f, 11.8f, 22.4f);
                var palm = new GraphicsPath();
                palm.AddLines(new[] { new PointF(10.7f, 17), new PointF(24.75f, 17), new PointF(24.75f, 21) });
                palm.AddBezier(24.75f, 21, 24.75f, 25, 22.6f, 27.6f, 19.4f, 27.6f);
                palm.AddLine(19.4f, 27.6f, 16.4f, 27.6f);
                palm.AddBezier(16.4f, 27.6f, 13.6f, 27.6f, 12, 25.4f, 10.2f, 23.2f);
                palm.CloseFigure();
                Parts.Add(new Part { Path = palm });
            }
            Line(PartKind.Detail, 0.9f, 14.35f, 14.6f, 14.35f, 18.8f);
            Line(PartKind.Detail, 0.9f, 17.9f, 15.4f, 17.9f, 18.8f);
            Line(PartKind.Detail, 0.9f, 21.4f, 16.4f, 21.4f, 18.8f);
        }

        void PinBadge()
        {
            var path = new GraphicsPath();
            path.AddArc(19.2f, 16.4f, 7.6f, 7.6f, 150, 240);
            path.AddLine(26.3f, 22.1f, 23, 27.6f);
            path.CloseFigure();
            Parts.Add(new Part { Path = path });
            Line(PartKind.Detail, 2.4f, 22.95f, 20.2f, 23.05f, 20.2f);
        }

        void PersonBadge()
        {
            var head = new GraphicsPath();
            head.AddEllipse(20.9f, 15.9f, 4.4f, 4.4f);
            Parts.Add(new Part { Path = head });
            var body = new GraphicsPath();
            body.AddArc(19f, 21.8f, 8.2f, 9.6f, 180, 180);
            body.CloseFigure();
            Parts.Add(new Part { Path = body });
        }
    }
}
