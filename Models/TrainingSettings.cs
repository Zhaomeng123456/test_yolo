namespace test_yolo.Models
{
    public class TrainingSettings
    {
        public string PythonPath { get; set; }

        public string ScriptPath { get; set; }

        public string DataYamlPath { get; set; }

        public string ModelPath { get; set; }

        public int Epochs { get; set; }

        public int ImageSize { get; set; }

        public int BatchSize { get; set; }

        public string Device { get; set; }

        public string OutputDirectory { get; set; }

        public string RunName { get; set; }
    }
}
