using System;
using System;
using System.Drawing;
using System.Globalization;

namespace test_yolo.Models
{
    public class AnnotationBox
    {
        public int ClassId { get; set; }

        public string Label { get; set; }

        public float CenterX { get; set; }

        public float CenterY { get; set; }

        public float Width { get; set; }

        public float Height { get; set; }

        public RectangleF ToPixelRectangle(Size imageSize)
        {
            var x = (CenterX - (Width / 2f)) * imageSize.Width;
            var y = (CenterY - (Height / 2f)) * imageSize.Height;
            var width = Width * imageSize.Width;
            var height = Height * imageSize.Height;
            return new RectangleF(x, y, width, height);
        }

        public static AnnotationBox FromPixelRectangle(RectangleF rectangle, Size imageSize, int classId, string label)
        {
            if (imageSize.Width <= 0 || imageSize.Height <= 0)
            {
                throw new ArgumentException("Image size must be greater than zero.", nameof(imageSize));
            }

            var normalizedX = rectangle.X / imageSize.Width;
            var normalizedY = rectangle.Y / imageSize.Height;
            var normalizedWidth = rectangle.Width / imageSize.Width;
            var normalizedHeight = rectangle.Height / imageSize.Height;

            return new AnnotationBox
            {
                ClassId = classId,
                Label = label,
                CenterX = normalizedX + (normalizedWidth / 2f),
                CenterY = normalizedY + (normalizedHeight / 2f),
                Width = normalizedWidth,
                Height = normalizedHeight
            };
        }

        public string ToYoloLine()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0} {1:F6} {2:F6} {3:F6} {4:F6}",
                ClassId,
                CenterX,
                CenterY,
                Width,
                Height);
        }

        public override string ToString()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "{0}: cx={1:F3}, cy={2:F3}, w={3:F3}, h={4:F3}",
                string.IsNullOrWhiteSpace(Label) ? "object" : Label,
                CenterX,
                CenterY,
                Width,
                Height);
        }
    }
}
