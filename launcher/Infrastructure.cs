// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace MonadoNext
{
    internal sealed class Settings
    {
        public string Install { get; set; }
        public string Dump { get; set; }
        public string Profile { get; set; }
        public bool AutoBackup { get; set; }
        public bool DownloadDlss { get; set; }

        public Settings()
        {
            Install = "";
            Dump = "";
            Profile = "Vanilla";
            AutoBackup = true;
            DownloadDlss = false;
        }
    }

    internal sealed class Ini
    {
        private readonly string path;
        private readonly List<string> lines;

        public Ini(string path)
        {
            this.path = path;
            lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private List<int> Entries(string section, string key)
        {
            var matches = new List<int>();
            var active = false;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("[") && line.EndsWith("]"))
                    active = Same(line.Trim('[', ']'), section);
                int equals = line.IndexOf('=');
                if (active && equals >= 0 && Same(line.Substring(0, equals).Trim(), key))
                    matches.Add(i);
            }
            return matches;
        }

        public string Get(string section, string key, string fallback)
        {
            var positions = Entries(section, key);
            if (positions.Count == 0) return fallback;
            string line = lines[positions[positions.Count - 1]];
            string value = line.Substring(line.IndexOf('=') + 1);
            int comment = value.IndexOfAny(new[] { ';', '#' });
            return (comment < 0 ? value : value.Substring(0, comment)).Trim();
        }

        public void Set(string section, string key, string value)
        {
            var positions = Entries(section, key);
            for (int i = positions.Count - 1; i >= 0; i--) lines.RemoveAt(positions[i]);
            if (value == null) return;
            int start = lines.FindLastIndex(line => Same(line.Trim(), "[" + section + "]"));
            if (start < 0)
            {
                lines.Add("");
                lines.Add("[" + section + "]");
                start = lines.Count - 1;
            }
            lines.Insert(start + 1, key + " = " + value);
        }

        public void Save() { LocalFiles.Write(path, string.Join(Environment.NewLine, lines) + Environment.NewLine); }
    }

    internal sealed class GraphicsPreset
    {
        public readonly string Name, Resolution, Filter, Detail, Height;

        private GraphicsPreset(string[] fields)
        {
            Name = fields[0]; Height = fields[2]; Resolution = fields[1] + "x" + Height;
            Filter = fields[3]; Detail = fields[4];
        }

        public static GraphicsPreset[] Load()
        {
            var presets = new List<GraphicsPreset>();
            using (var reader = new StreamReader(typeof(GraphicsPreset).Assembly.GetManifestResourceStream("MonadoNext.GraphicsPresets")))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    string[] fields = line.Split('\t');
                    if (fields.Length != 5) throw new InvalidDataException("Invalid graphics preset.");
                    presets.Add(new GraphicsPreset(fields));
                }
            }
            return presets.ToArray();
        }
    }

    internal static class LocalFiles
    {
        public static void Write(string path, string contents)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, contents, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        public static string Tail(string path, int count)
        {
            if (!File.Exists(path)) return "";
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                stream.Seek(Math.Max(0, stream.Length - count), SeekOrigin.Begin);
                using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
            }
        }

        public static string[] Folders(string root)
        {
            return Directory.Exists(root) ? Directory.GetDirectories(root)
                .Where(p => (File.GetAttributes(p) & FileAttributes.ReparsePoint) == 0)
                .Select(Path.GetFileName).Where(n => !n.StartsWith(".")).OrderBy(n => n).ToArray()
                : new string[0];
        }

        public static bool ValidName(string name)
        {
            return !string.IsNullOrEmpty(name) && Regex.IsMatch(name, @"^[A-Za-z0-9][A-Za-z0-9 _.-]{0,63}$")
                && !name.EndsWith(".") && !name.EndsWith(" ")
                && !Regex.IsMatch(name.Split('.')[0].TrimEnd(), @"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])$", RegexOptions.IgnoreCase);
        }
    }

    internal sealed class SetupProgress
    {
        private static readonly string[] Steps = { "tools", "doctor", "ingest", "lift", "link", "streamline", "done" };
        private static readonly string[] Activities = {
            "Preparing the build tools", "Checking system requirements", "Extracting game files",
            "Preparing the game code", "Compiling the Windows game", "Installing NVIDIA DLSS", "Finishing setup"
        };

        // Approximate relative effort from a clean build. The compiler dominates the setup time.
        private readonly int[] weights = { 12, 2, 54, 16, 315, 32, 4 };
        private double fraction;
        private DateTimeOffset? estimatedFinish;
        public readonly DateTime StartedAt = DateTime.UtcNow;
        public bool HasStatus { get; private set; }
        public string Activity { get; private set; }
        public int Percent { get { return Math.Min(99, (int)(fraction * 100)); } }

        public SetupProgress(bool downloadDlss)
        {
            if (!downloadDlss) weights[5] = 0;
            Activity = "Checking your NUP and preparing setup";
        }

        public void Observe(Dictionary<string, object> status)
        {
            if (status == null) return;
            object state;
            if (!status.TryGetValue("state", out state)) return;
            if (Equals(state, "done"))
            {
                HasStatus = true;
                Activity = "Finishing setup";
                fraction = 0.99;
                estimatedFinish = null;
                return;
            }
            object step;
            if (!Equals(state, "running") || !status.TryGetValue("step", out step)) return;
            int index = Array.IndexOf(Steps, step as string);
            if (index < 0) return;
            HasStatus = true;

            double part = 0;
            object progress, rawPercent;
            var details = status.TryGetValue("progress", out progress) ? progress as Dictionary<string, object> : null;
            if (details != null && details.TryGetValue("percent", out rawPercent))
            {
                double value;
                if (double.TryParse(Convert.ToString(rawPercent, CultureInfo.InvariantCulture), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out value) && value >= 0 && value <= 100)
                    part = value / 100;
            }

            Activity = Activities[index];
            if (Steps[index] == "link")
            {
                if (part == 1) Activity = "Finishing the Windows executable";
                part *= 0.95;
            }
            double observed = (weights.Take(index).Sum() + weights[index] * part) / weights.Sum();
            if (observed <= fraction) return;
            fraction = observed;

            // Update the estimate only when more work is measured. Keep it approximate when a stage stalls.
            object rawStart, rawUpdate;
            DateTimeOffset start, update;
            if (fraction >= 0.12 && status.TryGetValue("started_at", out rawStart) &&
                status.TryGetValue("updated_at", out rawUpdate) &&
                DateTimeOffset.TryParse(rawStart as string, CultureInfo.InvariantCulture, DateTimeStyles.None, out start) &&
                DateTimeOffset.TryParse(rawUpdate as string, CultureInfo.InvariantCulture, DateTimeStyles.None, out update) &&
                (update - start).TotalSeconds >= 8)
                estimatedFinish = update.AddSeconds((update - start).TotalSeconds * (1 - fraction) / fraction);
        }

        public string TimeRemaining(DateTimeOffset now)
        {
            if (Percent == 99) return "Almost done";
            if (!estimatedFinish.HasValue || estimatedFinish.Value <= now) return "Estimating time remaining…";
            var remaining = estimatedFinish.Value - now;
            if (remaining.TotalMinutes < 1) return "Less than a minute left";
            if (remaining.TotalMinutes < 2) return "About 1 minute left";
            return string.Format(CultureInfo.CurrentCulture, "About {0:0} minutes left", remaining.TotalMinutes);
        }
    }

    internal sealed class Runtime
    {
        private static readonly Regex Present = new Regex(@"last 600 presents: frame (\d+) us \(max (\d+), (\d+) over 100 ms\)");
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        public readonly string Root;
        public readonly string Home;
        public readonly string StateFile;
        public Settings Options;

        public Runtime(string root, string stateFile, string home = null)
        {
            Root = root;
            Home = home ?? root;
            StateFile = stateFile;
            Options = File.Exists(StateFile) ? Json.Deserialize<Settings>(File.ReadAllText(StateFile)) : new Settings();
            if (Options == null) Options = new Settings();
        }

        public void Save() { LocalFiles.Write(StateFile, Json.Serialize(Options)); }
        public string RunPath(params string[] parts) { return Path.Combine(Options.Install, Path.Combine(parts)); }
        public string DataPath(params string[] parts) { return RunPath("monado-data", Path.Combine(parts)); }
        public bool Ready {
            get { return !string.IsNullOrWhiteSpace(Options.Install) && File.Exists(RunPath("xcde.exe")) &&
                File.Exists(RunPath("launch.env")) && File.Exists(RunPath("xc2_rt.dll")); }
        }
        public bool HasCurrentGameHooks {
            get {
                string marker = DataPath("sites-exe.sha256");
                string sites = Path.Combine(Root, "config", "sites-main.txt");
                if (!Ready || !File.Exists(marker) || !File.Exists(sites)) return false;
                using (var sha = System.Security.Cryptography.SHA256.Create())
                using (var stream = File.OpenRead(sites)) {
                    string siteHash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                    return File.ReadAllText(marker).StartsWith(siteHash + " ", StringComparison.OrdinalIgnoreCase);
                }
            }
        }
        public bool Running {
            get {
                if (!Ready) return false;
                foreach (var process in Process.GetProcessesByName("xcde"))
                using (process)
                {
                    try {
                        if (string.Equals(process.MainModule.FileName, RunPath("xcde.exe"), StringComparison.OrdinalIgnoreCase))
                            return true;
                    } catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                }
                return false;
            }
        }

        public string Metrics()
        {
            string tail = LocalFiles.Tail(RunPath("user", "log", "eden_log.txt"), 1024 * 512);
            var matches = Present.Matches(tail);
            if (matches.Count == 0) return "Waiting for the first 600 Vulkan presents.";
            var m = matches[matches.Count - 1];
            double mean = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) / 1000;
            double peak = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) / 1000;
            string scope = Running ? "Latest renderer sample" : "Last session";
            return string.Format(CultureInfo.InvariantCulture,
                "{0}  ·  {1:0.0} FPS  ·  {2:0.00} ms mean  ·  {3:0.0} ms peak  ·  {4} over 100 ms",
                scope, 1000 / Math.Max(0.001, mean), mean, peak, m.Groups[3].Value);
        }

        public string ProfileMods { get { return DataPath("profiles", Options.Profile, "mods"); } }

        public Dictionary<string, object> ReadBuildStatus(DateTime startedAt)
        {
            if (string.IsNullOrWhiteSpace(Options.Install)) return null;
            string path = RunPath("setup", "status.json");
            try {
                if (File.GetLastWriteTimeUtc(path) < startedAt) return null;
                return Json.Deserialize<Dictionary<string, object>>(LocalFiles.Tail(path, 32768));
            } catch (Exception error) {
                if (error is InvalidOperationException || error is IOException || error is UnauthorizedAccessException ||
                    error is ArgumentException) return null;
                throw;
            }
        }

        public Task<string> PowerShell(string script, params string[] arguments)
        {
            return PowerShell(script, null, arguments);
        }

        public Task<string> PowerShell(string script, Action<string> append, params string[] arguments)
        {
            string shell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            if (!File.Exists(shell)) throw new InvalidOperationException("Windows PowerShell is missing. Enable Windows PowerShell to use Monado Next setup and play.");
            string[] start = { "-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                "-File", Path.Combine(Root, "tools", script) };
            string modules = Path.Combine(Path.GetDirectoryName(shell), "Modules");
            return Command(shell, start.Concat(arguments), append, modules, BaselineDirectory);
        }

        private string BaselineDirectory { get { return Path.Combine(Home, ".local", "xcde-baseline"); } }

        public async Task<string> LocalData(params string[] arguments)
        {
            string py = Path.Combine(BaselineDirectory, "tools", "python", "python.exe");
            if (!File.Exists(py)) await PowerShell("Get-Baseline.ps1");
            string[] start = { Path.Combine(Root, "tools", "local_data.py"), Options.Install };
            return await Command(py, start.Concat(arguments), null);
        }

        internal static string Quote(string value)
        {
            return "\"" + Regex.Replace(value, @"(\\*)(""|$)", m => new string('\\',
                m.Groups[1].Length * 2 + (m.Groups[2].Length == 0 ? 0 : 1)) + m.Groups[2].Value) + "\"";
        }

        private static Task<string> Command(string executable, IEnumerable<string> args, Action<string> append,
            string powerShellModules = null, string baselineDirectory = null)
        {
            return Task.Run(() => {
                var start = new ProcessStartInfo(executable, string.Join(" ", args.Select(Quote)))
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                start.EnvironmentVariables["PYTHONUTF8"] = "1";
                // A launcher started from PowerShell 7 can inherit its incompatible modules.
                if (powerShellModules != null) start.EnvironmentVariables["PSModulePath"] = powerShellModules;
                if (baselineDirectory != null) start.EnvironmentVariables["MONADO_NEXT_BASELINE_DIR"] = baselineDirectory;
                var output = new StringBuilder();
                using (var process = new Process { StartInfo = start })
                {
                    DataReceivedEventHandler received = (sender, e) => {
                        if (e.Data == null) return;
                        lock (output) output.AppendLine(e.Data);
                        if (append != null) append(e.Data);
                    };
                    process.OutputDataReceived += received;
                    process.ErrorDataReceived += received;
                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    process.WaitForExit();
                    string result = output.ToString().Trim();
                    if (process.ExitCode != 0)
                        throw new InvalidOperationException(result.Length > 0 ? result : "Process exited with code " + process.ExitCode);
                    return result;
                }
            });
        }

        public static Task<string> CheckUpdate()
        {
            return LatestReleaseTag("Duck912/xcde-ns2-recomp");
        }

        public static async Task<Version> LatestLauncherVersion()
        {
            string tag = await LatestReleaseTag("danekon1/monado-next").ConfigureAwait(false);
            Version version;
            if (!tag.StartsWith("v", StringComparison.Ordinal) ||
                !Version.TryParse(tag.Substring(1), out version) ||
                version.Build < 0 || version.Revision >= 0)
                throw new InvalidDataException("GitHub returned an unrecognized Monado Next release version.");
            return version;
        }

        private static Task<string> LatestReleaseTag(string repository)
        {
            return Task.Run(() => {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var request = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + repository + "/releases/latest");
                request.Timeout = 12000;
                request.ReadWriteTimeout = 12000;
                request.UserAgent = "Monado-Next";
                using (var response = request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                {
                    string body = reader.ReadToEnd();
                    Dictionary<string, object> release;
                    try { release = Json.Deserialize<Dictionary<string, object>>(body); }
                    catch (ArgumentException e) { throw new InvalidDataException("GitHub returned an invalid release response.", e); }
                    catch (InvalidOperationException e) { throw new InvalidDataException("GitHub returned an invalid release response.", e); }
                    object value;
                    if (release == null || !release.TryGetValue("tag_name", out value) || !(value is string))
                        throw new InvalidDataException("The GitHub response is missing its release version.");
                    return (string)value;
                }
            });
        }
    }

    internal static class Pads
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct State { public uint Packet; public ushort Buttons; public byte Lt, Rt; public short Lx, Ly, Rx, Ry; }
        [DllImport("xinput1_4.dll")]
        private static extern uint XInputGetState(uint number, out State state);
        public static string Status()
        {
            var connected = new List<string>();
            for (uint i = 0; i < 4; i++)
            {
                State state;
                if (XInputGetState(i, out state) == 0)
                    connected.Add("Slot " + (i + 1) + "  ·  buttons 0x" + state.Buttons.ToString("X4"));
            }
            return connected.Count > 0 ? string.Join("     ", connected) : "No XInput controller detected.";
        }
    }
}
