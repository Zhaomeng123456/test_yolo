using System;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using test_yolo.Models;

namespace test_yolo.Services
{
    public class YoloAnnotationService
    {
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

        public IList<AnnotationBox> LoadAnnotation(string imagePath, IList<string> classNames = null)
        {
            var labelPath = GetLabelPath(imagePath);
            var boxes = new List<AnnotationBox>();

            if (!File.Exists(labelPath))
            {
                return boxes;
            }

            foreach (var line in File.ReadAllLines(labelPath, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 5)
                {
                    continue;
                }

                int classId;
                float centerX;
                float centerY;
                float width;
                float height;

                if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out classId) ||
                    !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out centerX) ||
                    !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out centerY) ||
                    !float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out width) ||
                    !float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out height))
                {
                    continue;
                }

                boxes.Add(new AnnotationBox
                {
                    ClassId = classId,
                    Label = ResolveLabel(classId, classNames),
                    CenterX = centerX,
                    CenterY = centerY,
                    Width = width,
                    Height = height
                });
            }

            return boxes;
        }

        public void SaveAnnotation(string imagePath, IEnumerable<AnnotationBox> boxes)
        {
            var labelPath = GetLabelPath(imagePath);
            var lines = boxes == null
                ? new string[0]
                : boxes.Select(box => box.ToYoloLine()).ToArray();

            File.WriteAllLines(labelPath, lines, Utf8NoBom);
        }

        public string ExportDataset(IEnumerable<string> imagePaths, string outputDirectory, IList<string> classNames)
        {
            if (imagePaths == null)
            {
                throw new ArgumentNullException(nameof(imagePaths));
            }

            if (classNames == null || classNames.Count == 0)
            {
                throw new InvalidOperationException("至少需要一个类别名称。");
            }

            var distinctImages = imagePaths
                .Where(File.Exists)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(path => path)
                .ToList();

            if (distinctImages.Count == 0)
            {
                throw new InvalidOperationException("没有可导出的图片。");
            }

            var trainImages = Path.Combine(outputDirectory, "images", "train");
            var valImages = Path.Combine(outputDirectory, "images", "val");
            var trainLabels = Path.Combine(outputDirectory, "labels", "train");
            var valLabels = Path.Combine(outputDirectory, "labels", "val");

            Directory.CreateDirectory(trainImages);
            Directory.CreateDirectory(valImages);
            Directory.CreateDirectory(trainLabels);
            Directory.CreateDirectory(valLabels);

            for (var i = 0; i < distinctImages.Count; i++)
            {
                var imagePath = distinctImages[i];
                var imageName = Path.GetFileName(imagePath);
                var labelPath = GetLabelPath(imagePath);
                var toValidation = i % 5 == 0;
                var imageTarget = Path.Combine(toValidation ? valImages : trainImages, imageName);
                var labelTarget = Path.Combine(
                    toValidation ? valLabels : trainLabels,
                    Path.GetFileNameWithoutExtension(imagePath) + ".txt");

                File.Copy(imagePath, imageTarget, true);

                if (File.Exists(labelPath))
                {
                    File.Copy(labelPath, labelTarget, true);
                }
                else
                {
                    File.WriteAllText(labelTarget, string.Empty, Utf8NoBom);
                }
            }

            var yamlPath = Path.Combine(outputDirectory, "data.yaml");
            var yaml = new StringBuilder();
            yaml.AppendLine("path: " + outputDirectory.Replace("\\", "/"));
            yaml.AppendLine("train: images/train");
            yaml.AppendLine("val: images/val");
            yaml.AppendLine("names:");
            for (var i = 0; i < classNames.Count; i++)
            {
                yaml.AppendLine("  " + i + ": " + classNames[i]);
            }
            File.WriteAllText(yamlPath, yaml.ToString(), Utf8NoBom);

            return yamlPath;
        }

        public string GetLabelPath(string imagePath)
        {
            return Path.Combine(
                Path.GetDirectoryName(imagePath) ?? string.Empty,
                Path.GetFileNameWithoutExtension(imagePath) + ".txt");
        }

        private static string ResolveLabel(int classId, IList<string> classNames)
        {
            if (classNames != null && classId >= 0 && classId < classNames.Count)
            {
                return classNames[classId];
            }

            return "object";
        }
    }
}
