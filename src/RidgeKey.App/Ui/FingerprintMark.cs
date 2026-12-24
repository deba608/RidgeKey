using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace RidgeKey.App
{
    /// <summary>
    /// The RidgeKey fingerprint: a loop print with broken ridges, drawn for this project. Each ridge is
    /// a smooth line through points in a 100 x 100 box. Smaller sizes use fewer, thicker ridges so the
    /// gaps never close. scripts/make-icon.ps1 compiles this file too, so it is the only copy of the
    /// drawing; keep it free of other project types and of syntax newer than C# 5.
    /// </summary>
    public static class FingerprintMark
    {
        private const float FullFrom = 44f;
        private const float MediumFrom = 26f;

        private static readonly Detail Full = new Detail(3.2f, new[]
        {
            "71.6,84.8 69.4,82.4 67.0,79.5 64.9,77.0 62.7,74.0 60.8,71.2 59.1,68.4 57.4,65.0 56.1,62.0 55.0,58.4 54.3,55.2 53.7,51.5 53.4,48.2 53.2,44.9 53.2,41.1 53.0,37.8 50.1,35.8 47.2,37.1 46.4,40.6 46.4,43.9 46.6,47.2 46.8,51.0 47.2,54.3 47.8,57.9 48.6,61.2",
            "50.7,67.0 52.1,70.0 53.9,73.3 55.9,76.5 57.8,79.2 59.7,81.8 62.1,84.7 64.5,87.6 66.8,90.0",
            "75.3,79.3 73.1,76.9 70.7,74.0 68.7,71.4 66.8,68.7 64.8,65.5 63.3,62.6 61.8,59.1 60.9,55.9 60.2,52.7 59.7,49.0 59.5,45.7 59.4,42.4 59.3,38.6 58.8,35.4 57.1,32.5 54.2,30.3 51.0,29.3 47.7,29.4 44.2,30.7 41.7,32.8 39.8,36.0 39.1,39.2 39.0,42.5 39.1,46.2 39.3,49.5",
            "39.9,55.7 40.5,59.4 41.3,62.7 42.4,66.2 43.7,69.7 45.2,73.1 46.7,76.1 48.6,79.3",
            "37.4,95.1 40.3,93.6 43.5,91.7 46.7,89.7 49.4,87.8 52.0,85.8 54.9,83.4",
            "47.9,98.4 50.8,96.0 53.6,93.6 56.3,91.0 58.9,88.3",
            "78.3,73.0 76.2,70.5 73.9,67.5 72.0,64.8 70.2,62.0 68.5,58.7 67.4,55.6 66.5,51.9 66.0,48.6 65.8,45.3 65.7,41.6 65.6,38.3 65.3,35.0 64.1,31.5 62.4,28.7 60.1,26.3 56.9,24.2 53.9,23.0 50.2,22.4 46.9,22.5 43.6,23.2 40.2,24.7 37.6,26.6",
            "33.7,31.5 32.4,34.5 31.7,38.2 31.6,41.5 31.6,44.8 31.7,48.6 31.9,51.9 32.3,55.2 32.8,58.9 33.4,62.1 34.3,65.7 35.3,68.9 36.5,72.0 37.9,75.5 39.4,78.4",
            "31.4,90.4 34.6,89.3 37.6,88.0 40.2,86.8 43.2,85.2 46.0,83.6",
            "81.0,66.2 78.7,63.2 76.8,60.5 75.0,57.2 73.6,53.7 72.8,50.1 72.4,46.8 72.2,43.1",
            "72.1,36.9 71.6,33.6 70.6,30.0 69.2,27.0 67.0,24.0 64.7,21.6 61.8,19.3 58.9,17.7 55.4,16.3 52.2,15.6 48.9,15.3 45.1,15.4 41.9,16.1 38.4,17.4 35.5,19.0 32.5,21.2 30.2,23.6 28.2,26.3 26.5,29.6 25.3,32.7 24.5,36.3 24.2,39.6 24.3,43.3 24.3,46.7 24.5,50.0 24.7,53.7 25.1,57.0 25.7,60.7 26.3,63.9 27.2,67.6 28.2,70.7 29.5,74.3 30.7,77.3",
            "26.6,84.9 29.8,84.2 33.0,83.3 36.2,82.2",
            "82.9,58.0 81.0,54.8 79.8,51.7 79.1,48.0 78.8,44.7 78.7,41.0 78.7,37.7 78.4,33.9 77.7,30.7 76.5,27.1 74.9,23.8 73.1,21.0 70.7,18.1 68.3,15.8 65.4,13.6 62.5,11.9 59.1,10.3 55.6,9.2 52.3,8.5 48.6,8.2 45.3,8.2 41.6,8.8 38.4,9.6 34.9,11.0 31.6,12.8 28.9,14.7 26.2,17.2 24.0,19.7 21.8,22.8 20.2,25.7 18.8,29.1 17.9,32.3 17.3,36.0",
            "17.1,42.2 17.2,45.5 17.3,49.3 17.5,52.6 17.9,56.3 18.3,59.6 18.9,62.9 19.7,66.5 20.5,69.7 21.6,73.3 22.7,76.4",
            "65.3,6.1 62.0,4.5 58.9,3.4 55.3,2.4 52.0,1.9 48.3,1.6 44.5,1.7 41.2,2.1 37.6,3.0",
        });

        private static readonly Detail Medium = new Detail(5.0f, new[]
        {
            "70.3,84.6 67.5,81.4 64.8,78.1 62.3,74.6 60.0,71.1 57.9,67.4",
            "54.7,59.0 53.8,54.9 53.3,51.1 52.9,46.8 52.8,42.6 52.8,38.7 50.7,35.1 46.7,34.3 43.2,36.5 42.3,40.2 42.3,44.4 42.5,48.7 42.8,52.5 43.3,56.8 44.2,60.9 45.4,65.0 46.7,68.6 48.5,72.5 50.5,76.2 52.6,79.5 55.0,82.9",
            "55.7,97.5 58.8,94.0 61.8,90.4",
            "75.9,75.4 73.2,72.1 70.6,68.7 68.3,65.1 66.1,61.0 64.6,57.0 63.7,52.9 63.1,48.6 62.9,44.4 62.8,40.1 62.5,35.9 61.1,31.9 58.3,28.1 54.9,25.6 50.9,24.1 46.7,23.7 42.5,24.4 38.6,26.2 35.4,28.9 33.0,32.4 31.4,36.8 31.1,41.1 31.2,45.3 31.4,49.6",
            "32.3,58.5 33.1,62.7 34.1,66.4 35.2,70.0 36.8,74.0 38.6,77.9 40.4,81.3",
            "37.9,97.3 41.2,95.4 44.4,93.3 47.2,91.3 50.2,89.0",
            "79.9,64.1 77.5,60.6 75.5,56.8 74.1,52.8 73.4,48.2 73.1,43.9 73.1,39.7 72.8,35.4 71.9,31.3 70.4,27.3 68.1,23.7 65.0,20.2 61.7,17.5 58.0,15.4 54.0,13.9 49.8,13.1 45.6,12.9 41.4,13.4 37.3,14.6 33.1,16.6 29.6,19.1 26.6,22.1 24.1,25.6",
            "20.8,33.8 20.1,38.0 20.1,42.3 20.2,46.5 20.4,50.8 20.7,55.0 21.2,59.3 22.0,63.5 22.9,67.6 24.1,71.7 25.5,75.7 27.2,79.7",
            "64.9,7.5 61.1,5.6 57.2,4.1 53.0,3.1 48.8,2.6 44.5,2.5 40.3,2.9 36.2,3.9 32.1,5.3",
        });

        // Ridges sit on whole pixels when the mark is 12, 24 or 36 px wide (16, 32 and 48 px icons).
        private static readonly Detail Small = new Detail(8.8f, new[]
        {
            "14.5,74.0 13.8,70.2 13.3,66.4 13.0,62.5 12.8,58.5 12.6,54.3 12.5,49.8 12.5,45.1 12.5,40.0 15.4,24.3 22.9,13.1 33.6,6.4 45.8,4.2 58.1,6.4 68.8,13.1 76.3,24.3 79.2,40.0 79.3,44.9 79.7,49.1 80.4,52.8 81.3,56.1 82.4,59.1 83.8,61.8 85.4,64.4 87.2,67.0",
            "33.2,92.0 31.8,86.7 30.9,81.1 30.1,75.3 29.7,69.2 29.4,62.9 29.2,56.3 29.2,49.3 29.2,42.0 30.6,32.7 34.4,26.1 39.7,22.2 45.8,20.8 52.0,22.2 57.3,26.1 61.1,32.7 62.5,42.0 62.7,48.5 63.4,54.4 64.6,59.9 66.2,65.0 68.4,69.7 70.9,74.1 74.0,78.1 77.5,82.0",
            "45.8,46.0 45.9,52.7 46.3,59.1 46.9,65.4 48.0,71.5 49.4,77.4 51.3,83.1 53.8,88.7 56.8,94.0",
        });

        /// <summary>Draws the mark centred in <paramref name="bounds"/>, filling its smaller side.</summary>
        public static void Draw(Graphics g, RectangleF bounds, Color color)
        {
            float size = Math.Min(bounds.Width, bounds.Height);
            if (size <= 4f)
            {
                return;
            }

            Detail detail = size >= FullFrom ? Full : size >= MediumFrom ? Medium : Small;
            float scale = size / 100f;
            float left = bounds.X + (bounds.Width - size) / 2f;
            float top = bounds.Y + (bounds.Height - size) / 2f;

            // One path, so a translucent colour does not darken where a ridge meets its round end.
            using (var path = new GraphicsPath())
            using (var pen = new Pen(color, detail.Width * scale))
            {
                foreach (PointF[] ridge in detail.Ridges)
                {
                    var points = new PointF[ridge.Length];
                    for (int i = 0; i < points.Length; i++)
                    {
                        points[i] = new PointF(left + ridge[i].X * scale, top + ridge[i].Y * scale);
                    }

                    path.StartFigure();
                    path.AddCurve(points, 0.5f);
                }

                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                SmoothingMode oldMode = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawPath(pen, path);
                g.SmoothingMode = oldMode;
            }
        }

        private sealed class Detail
        {
            public readonly float Width;
            public readonly List<PointF[]> Ridges = new List<PointF[]>();

            public Detail(float width, string[] ridges)
            {
                Width = width;
                foreach (string ridge in ridges)
                {
                    string[] pairs = ridge.Split(' ');
                    var points = new PointF[pairs.Length];
                    for (int i = 0; i < pairs.Length; i++)
                    {
                        string[] xy = pairs[i].Split(',');
                        points[i] = new PointF(
                            float.Parse(xy[0], CultureInfo.InvariantCulture),
                            float.Parse(xy[1], CultureInfo.InvariantCulture));
                    }

                    Ridges.Add(points);
                }
            }
        }
    }
}
