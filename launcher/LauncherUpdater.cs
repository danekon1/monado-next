// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace MonadoNext
{
    internal static class LauncherUpdater
    {
        private const string Exe = "Monado Next.exe";
        private const long MaxDownload = 128L * 1024 * 1024;
        private const long MaxPayload = 512L * 1024 * 1024;
        private static readonly Regex VersionText = new Regex(@"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$");
        private static readonly Regex FolderName = new Regex(@"^v([0-9]+\.[0-9]+\.[0-9]+)-[a-f0-9]{32}$");
        private static readonly HashSet<string> Files = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Exe, "Monado Next.ico", "VERSION", "README.md", "LICENSE", "CHANGELOG.md", "ROADMAP.md",
            "DEVELOPMENT.md", "recomplauncher.json"
        };
        private static readonly HashSet<string> Directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "config", "docs", "launcher", "patches", "runtime", "tools"
        };

        public static string Home(string root)
        {
            string stamp = Path.Combine(root, "launcher-origin.txt");
            if (!File.Exists(stamp)) return root;
            string origin = File.ReadAllText(stamp).Trim();
            if (Path.IsPathRooted(origin) && FolderName.IsMatch(Path.GetFileName(root)) &&
                string.Equals(Path.GetDirectoryName(root), Store(origin), StringComparison.OrdinalIgnoreCase))
                return origin;
            return root;
        }

        private static string Store(string home)
        {
            byte[] identity = System.Text.Encoding.UTF8.GetBytes(
                Path.GetFullPath(home).TrimEnd(Path.DirectorySeparatorChar).ToUpperInvariant());
            using (var sha = SHA256.Create())
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Monado Next", "updates", Hex(sha.ComputeHash(identity)).Substring(0, 24));
        }

        public static bool TryRedirect(string home, Version current, string install)
        {
            try
            {
                string store = Store(home);
                string pointer = Path.Combine(store, "active.txt");
                if (!File.Exists(pointer)) return false;
                string folder = File.ReadAllText(pointer).Trim();
                var target = InstalledVersion(folder);
                if (target == null || target <= current) return false;
                string candidate = Path.Combine(store, folder);
                CheckPackage(candidate, target);
                using (var process = Process.Start(LauncherStart(candidate, install, false)))
                    return process != null && (!process.WaitForExit(1500) || process.ExitCode == 0);
            }
            catch (IOException) { return false; }
            catch (InvalidDataException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }

        public static void Install(string home, Version target, string install, Action<string> status)
        {
            string store = Store(home);
            Directory.CreateDirectory(store);
            string stage = Path.Combine(store, "download-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            string archive = Path.Combine(stage, "launcher.zip");
            string fileName = "Monado-Next-" + target + "-Windows-x64.zip";
            var download = "https://github.com/danekon1/monado-next/releases/download/v" + target + "/" + fileName;
            try
            {
                status("Downloading Monado Next " + target + "…");
                string checksum;
                using (var manifest = new MemoryStream())
                {
                    Download(download + ".sha256", manifest, 4096);
                    checksum = System.Text.Encoding.ASCII.GetString(manifest.ToArray());
                }
                using (var file = new FileStream(archive, FileMode.CreateNew))
                    Download(download, file, MaxDownload);
                status("Verifying the download and preparing Monado Next " + target + "…");
                Activate(store, home, target, install, archive, checksum);
            }
            finally { Clean(stage); }
        }

        internal static void Activate(string store, string home, Version target, string install,
            string archive, string checksum)
        {
            string version = target.ToString();
            if (!VersionText.IsMatch(version)) throw new InvalidDataException("The update version is invalid.");
            string filename = "Monado-Next-" + version + "-Windows-x64.zip";
            var manifest = Regex.Match(checksum.Trim(), @"^([a-fA-F0-9]{64})[ \t]+" + Regex.Escape(filename) + "$");
            using (var sha = SHA256.Create())
            using (var file = File.OpenRead(archive))
            {
                if (!manifest.Success || !string.Equals(Hex(sha.ComputeHash(file)), manifest.Groups[1].Value,
                    StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The update ZIP did not match its GitHub checksum.");
            }

            string folder = "v" + version + "-" + Guid.NewGuid().ToString("N");
            string candidate = Path.Combine(store, folder);
            using (var activationLock = new FileStream(Path.Combine(store, "install.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                string marker = Path.Combine(store, "active.txt");
                string previous = File.Exists(marker) ? File.ReadAllText(marker).Trim() : null;
                var installed = InstalledVersion(previous);
                if (installed != null && installed > target)
                    throw new InvalidOperationException("A newer launcher update is already installed. Reopen Monado Next to use it.");
                bool active = false;
                try
                {
                    Directory.CreateDirectory(candidate);
                    Extract(archive, candidate);
                    CheckPackage(candidate, target);
                    LocalFiles.Write(Path.Combine(candidate, "launcher-origin.txt"), home);
                    VerifyUi(candidate, install);
                    LocalFiles.Write(marker, folder);
                    try
                    {
                        using (var process = Process.Start(LauncherStart(candidate, install, false)))
                            if (process == null || process.WaitForExit(1500))
                                throw new InvalidOperationException("The updated launcher closed during startup.");
                        active = true;
                    }
                    finally
                    {
                        if (!active)
                        {
                            if (previous == null) File.Delete(marker);
                            else LocalFiles.Write(marker, previous);
                        }
                    }
                }
                finally { if (!active) Clean(candidate); }
            }
        }

        private static Version InstalledVersion(string folder)
        {
            var match = FolderName.Match(folder ?? "");
            Version version;
            return match.Success && Version.TryParse(match.Groups[1].Value, out version) ? version : null;
        }

        private static void CheckPackage(string folder, Version expected)
        {
            foreach (string path in new[] { Exe, "VERSION", "runtime/xc2_rt.dll", "tools/Start-Baseline.ps1",
                "tools/Build-Game.ps1", "config/sites-main.txt", "docs/monado-next-wordmark.png" })
                if (!File.Exists(Path.Combine(folder, path)))
                    throw new InvalidDataException("The update is missing " + path + ".");
            string fileVersion = FileVersionInfo.GetVersionInfo(Path.Combine(folder, Exe)).FileVersion;
            if (File.ReadAllText(Path.Combine(folder, "VERSION")).Trim() != expected.ToString() ||
                fileVersion != expected + ".0")
                throw new InvalidDataException("The extracted launcher version does not match the GitHub release.");
        }

        private static ProcessStartInfo LauncherStart(string folder, string install, bool verify)
        {
            string arguments = verify ? "--verify-ui" : "--update-start";
            if (!string.IsNullOrWhiteSpace(install)) arguments += " --install " + Runtime.Quote(install);
            return new ProcessStartInfo(Path.Combine(folder, Exe), arguments)
            {
                WorkingDirectory = folder, UseShellExecute = false
            };
        }

        private static void VerifyUi(string folder, string install)
        {
            using (var process = Process.Start(LauncherStart(folder, install, true)))
            {
                if (process == null) throw new InvalidOperationException("Could not validate the updated launcher.");
                if (!process.WaitForExit(30000))
                {
                    process.Kill();
                    process.WaitForExit();
                    throw new InvalidOperationException("The updated launcher did not finish its startup check.");
                }
                if (process.ExitCode != 0)
                    throw new InvalidOperationException("The updated launcher failed its startup check.");
            }
        }

        private static void Download(string url, Stream output, long limit)
        {
            var uri = new Uri(url);
            var started = Stopwatch.StartNew();
            for (int redirect = 0; redirect < 5; redirect++)
            {
                if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
                    !(uri.Host == "github.com" || uri.Host == "release-assets.githubusercontent.com" ||
                      uri.Host == "objects.githubusercontent.com" || uri.Host == "github-releases.githubusercontent.com"))
                    throw new InvalidDataException("The GitHub download redirected to an unrecognized address.");
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.UserAgent = "Monado-Next";
                request.Timeout = 20000;
                request.ReadWriteTimeout = 20000;
                request.AllowAutoRedirect = false;
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    int code = (int)response.StatusCode;
                    if (code >= 300 && code < 400)
                    {
                        string next = response.Headers[HttpResponseHeader.Location];
                        if (string.IsNullOrEmpty(next) || !Uri.TryCreate(uri, next, out uri))
                            throw new InvalidDataException("GitHub returned an invalid download redirect.");
                        continue;
                    }
                    if (code != 200 || response.ContentLength > limit)
                        throw new InvalidDataException("GitHub returned an invalid update download.");
                    using (var stream = response.GetResponseStream())
                        Copy(stream, output, limit, started);
                    return;
                }
            }
            throw new InvalidDataException("Too many redirects while downloading the update.");
        }

        private static void Extract(string archive, string folder)
        {
            var entries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long remaining = MaxPayload;
            using (var zip = ZipFile.OpenRead(archive))
            {
                if (zip.Entries.Count > 4096) throw new InvalidDataException("The update contains too many files.");
                foreach (var entry in zip.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/');
                    bool directory = name.EndsWith("/", StringComparison.Ordinal);
                    string relative = directory ? name.Substring(0, name.Length - 1) : name;
                    string[] parts = relative.Split('/');
                    if (parts.Any(part => !LocalFiles.ValidName(part)) || !entries.Add(relative) ||
                        (parts.Length == 1 && !directory ? !Files.Contains(parts[0]) : !Directories.Contains(parts[0])) ||
                        (directory && entry.Length != 0) || entry.Length > remaining)
                        throw new InvalidDataException("The update contains an unexpected file or folder.");
                    string output = Path.Combine(folder, Path.Combine(parts));
                    if (directory) Directory.CreateDirectory(output);
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(output));
                        using (var source = entry.Open())
                        using (var destination = new FileStream(output, FileMode.CreateNew))
                            remaining -= Copy(source, destination, remaining);
                    }
                }
            }
        }

        private static long Copy(Stream source, Stream destination, long limit, Stopwatch timer = null)
        {
            var buffer = new byte[65536];
            long total = 0;
            int count;
            while ((count = source.Read(buffer, 0, buffer.Length)) != 0)
            {
                total += count;
                if (total > limit) throw new InvalidDataException("The update exceeded the maximum expected size.");
                if (timer != null && timer.Elapsed > TimeSpan.FromMinutes(5))
                    throw new IOException("The update download timed out. Please try again.");
                destination.Write(buffer, 0, count);
            }
            return total;
        }

        private static string Hex(byte[] bytes) { return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant(); }

        private static void Clean(string folder)
        {
            try { Directory.Delete(folder, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
