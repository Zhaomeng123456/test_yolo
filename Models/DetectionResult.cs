using System.Drawing;
using System.Globalization;

namespace test_yolo.Models
{
    public class DetectionResult
    {
        public string ImagePath { get; set; }

        public string Label { get; set; }

        public float Confidence { get; set; }

        public RectangleF BoundingBox { get; set; }

        public override string ToString()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0} {1} ({2:F2}) [{3:F0},{4:F0},{5:F0},{6:F0}]",
                System.IO.Path.GetFileName(ImagePath),
                Label,
                Confidence,
                BoundingBox.X,
                BoundingBox.Y,
                BoundingBox.Width,
                BoundingBox.Height);
        }
    }
}
