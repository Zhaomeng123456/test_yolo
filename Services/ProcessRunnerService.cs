using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace test_yolo.Services
{
    public class ProcessRunnerService
    {
        public Task<int> RunAsync(string fileName, string arguments, string workingDirectory, Action<string> onOutput)
        {
            return Task.Run(() =>
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    WorkingDirectory = workingDirectory,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using (var process = new Process())
                {
                    process.StartInfo = startInfo;
                    process.OutputDataReceived += (sender, e) =>
                    {
                        if (!string.IsNullOrWhiteSpace(e.Data) && onOutput != null)
                        {
                            onOutput(e.Data);
                        }
                    };
                    process.ErrorDataReceived += (sender, e) =>
                    {
                        if (!string.IsNullOrWhiteSpace(e.Data) && onOutput != null)
                        {
                            onOutput(e.Data);
                        }
                    };

                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    process.WaitForExit();
                    return process.ExitCode;
                }
            });
        }

        public ProcessExecutionResult RunCapture(string fileName, string arguments, string workingDirectory)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (var process = new Process())
            {
                process.StartInfo = startInfo;
                process.Start();
                var output = process.StandardOutput.ReadToEnd();
                var error = process.StandardError.ReadToEnd();
                process.WaitForExit();

                return new ProcessExecutionResult
                {
                    ExitCode = process.ExitCode,
                    Output = output,
                    Error = error
                };
            }
        }
    }

    public class ProcessExecutionResult
    {
        public int ExitCode { get; set; }

        public string Output { get; set; }

        public string Error { get; set; }
    }

    public class EnvironmentCheckResult
    {
        public bool PythonAvailable { get; set; }

        public bool PipAvailable { get; set; }

        public bool UltralyticsAvailable { get; set; }

        public bool UsedFallbackPython { get; set; }

        public string RequestedPythonPath { get; set; }

        public string ResolvedPythonPath { get; set; }

        public string PythonVersion { get; set; }

        public string PipVersion { get; set; }

        public string UltralyticsVersion { get; set; }

        public string InstallCommand { get; set; }

        public IList<string> Messages { get; private set; }

        public EnvironmentCheckResult()
        {
            Messages = new List<string>();
        }

        public string ToDisplayText()
        {
            var builder = new StringBuilder();
            foreach (var message in Messages)
            {
                builder.AppendLine(message);
            }

            if (!string.IsNullOrWhiteSpace(InstallCommand))
            {
                builder.AppendLine("安装命令: " + InstallCommand);
            }

            if (builder.Length == 0)
            {
                builder.AppendLine("尚未执行环境检测。");
            }

            return builder.ToString().TrimEnd();
        }
    }

    public class EnvironmentCheckService
    {
        private readonly ProcessRunnerService _processRunner;

        public EnvironmentCheckService(ProcessRunnerService processRunner)
        {
            _processRunner = processRunner ?? new ProcessRunnerService();
        }

        public EnvironmentCheckResult Check(string pythonPath, string workingDirectory)
        {
            var result = new EnvironmentCheckResult
            {
                RequestedPythonPath = string.IsNullOrWhiteSpace(pythonPath) ? "python" : pythonPath.Trim()
            };

            PythonCandidate firstWorkingCandidate = null;
            foreach (var candidate in GetCandidates(result.RequestedPythonPath))
            {
                var candidateResult = TryCheckCandidate(candidate, workingDirectory);
                if (candidateResult == null || !candidateResult.PythonAvailable)
                {
                    continue;
                }

                if (firstWorkingCandidate == null)
                {
                    firstWorkingCandidate = candidateResult;
                }

                if (candidateResult.UltralyticsAvailable)
                {
                    ApplyCandidate(result, candidateResult);
                    AppendMessages(result);
                    return result;
                }
            }

            if (firstWorkingCandidate != null)
            {
                ApplyCandidate(result, firstWorkingCandidate);
                AppendMessages(result);
                return result;
            }

            result.Messages.Add("Python: 未检测到可用解释器。");
            result.Messages.Add("请手动选择已安装的 python.exe，例如 Miniconda 或 Anaconda 环境中的 python.exe。");
            return result;
        }

        private void ApplyCandidate(EnvironmentCheckResult result, PythonCandidate candidate)
        {
            result.PythonAvailable = candidate.PythonAvailable;
            result.PipAvailable = candidate.PipAvailable;
            result.UltralyticsAvailable = candidate.UltralyticsAvailable;
            result.ResolvedPythonPath = candidate.Path;
            result.PythonVersion = candidate.PythonVersion;
            result.PipVersion = candidate.PipVersion;
            result.UltralyticsVersion = candidate.UltralyticsVersion;
            result.UsedFallbackPython = !PathsEqual(result.RequestedPythonPath, candidate.Path);
            if (candidate.PipAvailable)
            {
                result.InstallCommand = Quote(candidate.Path) + " -m pip install ultralytics";
            }
        }

        private void AppendMessages(EnvironmentCheckResult result)
        {
            if (result.UsedFallbackPython && !string.IsNullOrWhiteSpace(result.ResolvedPythonPath))
            {
                result.Messages.Add("已自动定位 Python: " + result.ResolvedPythonPath);
            }

            result.Messages.Add(result.PythonAvailable
                ? "Python: " + result.PythonVersion
                : "Python: 不可用");

            result.Messages.Add(result.PipAvailable
                ? "pip: " + result.PipVersion
                : "pip: 不可用，请先安装 pip");

            result.Messages.Add(result.UltralyticsAvailable
                ? "ultralytics: " + result.UltralyticsVersion
                : "ultralytics: 未安装，请先执行安装命令");
        }

        private PythonCandidate TryCheckCandidate(string candidate, string workingDirectory)
        {
            try
            {
                var pythonVersion = _processRunner.RunCapture(candidate, "--version", workingDirectory);
                if (pythonVersion.ExitCode != 0)
                {
                    return null;
                }

                var result = new PythonCandidate
                {
                    Path = candidate,
                    PythonAvailable = true,
                    PythonVersion = FirstNonEmptyLine(pythonVersion.Output, pythonVersion.Error)
                };

                try
                {
                    var pipVersion = _processRunner.RunCapture(candidate, "-m pip --version", workingDirectory);
                    result.PipAvailable = pipVersion.ExitCode == 0;
                    result.PipVersion = FirstNonEmptyLine(pipVersion.Output, pipVersion.Error);
                }
                catch
                {
                    result.PipAvailable = false;
                }

                try
                {
                    var ultralytics = _processRunner.RunCapture(candidate, "-c \"import ultralytics; print(ultralytics.__version__)\"", workingDirectory);
                    result.UltralyticsAvailable = ultralytics.ExitCode == 0;
                    result.UltralyticsVersion = FirstNonEmptyLine(ultralytics.Output, ultralytics.Error);
                }
                catch
                {
                    result.UltralyticsAvailable = false;
                }

                return result;
            }
            catch
            {
                return null;
            }
        }

        private IEnumerable<string> GetCandidates(string requestedPythonPath)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var candidate in EnumerateCandidates(requestedPythonPath))
            {
                if (string.IsNullOrWhiteSpace(candidate))
                {
                    continue;
                }

                var normalized = candidate.Trim();
                if (seen.Add(normalized))
                {
                    yield return normalized;
                }
            }
        }

        private IEnumerable<string> EnumerateCandidates(string requestedPythonPath)
        {
            if (!string.IsNullOrWhiteSpace(requestedPythonPath))
            {
                yield return requestedPythonPath.Trim();
            }

            if (string.IsNullOrWhiteSpace(requestedPythonPath) || requestedPythonPath.Trim().Equals("python", StringComparison.OrdinalIgnoreCase))
            {
                yield return "python";
            }

            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var roots = new List<string>
            {
                Path.Combine(userProfile, "Miniconda3"),
                Path.Combine(userProfile, "miniconda3"),
                Path.Combine(userProfile, "Anaconda3"),
                Path.Combine(userProfile, "anaconda3"),
                Path.Combine(localAppData, "Programs", "Python")
            };

            foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                {
                    continue;
                }

                var rootPython = Path.Combine(root, "python.exe");
                if (File.Exists(rootPython))
                {
                    yield return rootPython;
                }

                var envsDirectory = Path.Combine(root, "envs");
                if (Directory.Exists(envsDirectory))
                {
                    foreach (var envDirectory in Directory.GetDirectories(envsDirectory))
                    {
                        var envPython = Path.Combine(envDirectory, "python.exe");
                        if (File.Exists(envPython))
                        {
                            yield return envPython;
                        }
                    }
                }

                foreach (var subDirectory in Directory.GetDirectories(root, "Python*"))
                {
                    var pythonExe = Path.Combine(subDirectory, "python.exe");
                    if (File.Exists(pythonExe))
                    {
                        yield return pythonExe;
                    }
                }
            }
        }

        private static string FirstNonEmptyLine(params string[] values)
        {
            foreach (var value in values)
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                var lines = value.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length > 0)
                {
                    return lines[0].Trim();
                }
            }

            return string.Empty;
        }

        private static bool PathsEqual(string left, string right)
        {
            if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
            {
                return false;
            }

            return string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static string Quote(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "\"\"" : "\"" + value + "\"";
        }

        private sealed class PythonCandidate
        {
            public string Path { get; set; }

            public bool PythonAvailable { get; set; }

            public bool PipAvailable { get; set; }

            public bool UltralyticsAvailable { get; set; }

            public string PythonVersion { get; set; }

            public string PipVersion { get; set; }

            public string UltralyticsVersion { get; set; }
        }
    }
}
