using System.IO;
using System.Text;
using test_yolo.Models;

namespace test_yolo.Services
{
    public class YoloCommandBuilder
    {
        public string BuildTrainingArguments(TrainingSettings settings)
        {
            var builder = new StringBuilder();
            builder.Append(Quote(settings.ScriptPath));
            builder.Append(" --data ").Append(Quote(settings.DataYamlPath));
            builder.Append(" --model ").Append(Quote(settings.ModelPath));
            builder.Append(" --epochs ").Append(settings.Epochs);
            builder.Append(" --imgsz ").Append(settings.ImageSize);
            builder.Append(" --batch ").Append(settings.BatchSize);
            builder.Append(" --device ").Append(settings.Device);
            builder.Append(" --project ").Append(Quote(settings.OutputDirectory));
            builder.Append(" --name ").Append(Quote(settings.RunName));
            return builder.ToString();
        }

        public string BuildDetectionArguments(string scriptPath, string modelPath, string sourcePath, decimal confidence, string outputDirectory)
        {
            var builder = new StringBuilder();
            builder.Append(Quote(scriptPath));
            builder.Append(" --model ").Append(Quote(modelPath));
            builder.Append(" --source ").Append(Quote(sourcePath));
            builder.Append(" --conf ").Append(confidence.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.Append(" --project ").Append(Quote(outputDirectory));
            builder.Append(" --name detect_result");
            return builder.ToString();
        }

        private static string Quote(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return "\"\"";
            }

            return "\"" + path + "\"";
        }
    }
}
