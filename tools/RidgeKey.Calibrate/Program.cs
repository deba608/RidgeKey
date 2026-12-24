using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using RidgeKey.Core;

namespace RidgeKey.Calibrate
{
    /// <summary>
    /// Accuracy test for TEST-PLAN.md §2: records genuine and impostor MatchISO scores against the
    /// enrolled templates, then recommends a match threshold with zero false accepts.
    /// Scores are written only to %LOCALAPPDATA%\RidgeKey\calibration\ (never to the repo or logs).
    /// Each accepted read is appended and flushed immediately, and --resume continues the most
    /// recent CSV, so closing the window never loses recorded attempts.
    /// </summary>
    internal static class Program
    {
        private static readonly CancellationTokenSource Cts = new CancellationTokenSource();

        private static int Main(string[] args)
        {
            int genuineTarget = ReadIntArg(args, "--genuine", 50);
            int impostorTarget = ReadIntArg(args, "--impostor", 200);
            bool resume = HasFlag(args, "--resume");

            Console.OutputEncoding = Encoding.UTF8;
            Console.CancelKeyPress += (s, e) =>
            {
                e.Cancel = true;
                Cts.Cancel();
            };

            Console.WriteLine("RidgeKey calibration — accuracy test and match-threshold tuning");
            Console.WriteLine();

            if (Process.GetProcessesByName("RidgeKey").Length > 0)
            {
                Console.WriteLine("RidgeKey is running and holds the scanner. Exit it from the tray menu, then run this again.");
                return 2;
            }

            EnrollmentStore store;
            string error;
            if (!TemplateStore.TryLoad(out store, out error) || store.TemplateCount == 0)
            {
                Console.WriteLine("No readable enrolled fingerprint. Enroll one in RidgeKey first." +
                                  (error == null ? string.Empty : " (" + error + ")"));
                return 2;
            }

            AppSettings settings = AppSettings.Load();
            var genuine = new List<int>();
            var impostor = new List<int>();
            string resumedFrom = null;
            if (resume)
            {
                resumedFrom = FindLatestCsv();
                if (resumedFrom == null)
                {
                    Console.WriteLine("No earlier calibration CSV found; starting a new one.");
                }
                else
                {
                    LoadCsv(resumedFrom, genuine, impostor);
                    Console.WriteLine("Resuming " + Path.GetFileName(resumedFrom) + ": " + genuine.Count +
                                      " genuine and " + impostor.Count + " impostor attempt(s) already recorded.");
                }
            }

            Console.WriteLine("Enrolled: " + store.Fingers.Count + " finger(s), " + store.TemplateCount + " template(s).");
            Console.WriteLine("Current threshold: " + settings.MatchThreshold + ", minimum quality: " + settings.MinQuality + ".");
            Console.WriteLine("Progress is saved after every accepted read. Press Ctrl+C to stop early; run with --resume to continue this CSV.");
            Console.WriteLine();

            using (var device = new Mfs100Device())
            {
                if (!device.IsConnected)
                {
                    Console.WriteLine("Scanner not connected. Plug in the MFS100 and try again.");
                    return 2;
                }

                var matcher = new Matcher((p, g) => device.MatchIso(p, g));
                using (var csv = new CsvLog(resumedFrom ?? NewCsvPath(), resumedFrom != null))
                {
                    if (genuine.Count < genuineTarget)
                    {
                        Console.WriteLine("STEP 1 of 2 — GENUINE: use your ENROLLED finger " + genuineTarget +
                                          " times (" + (genuineTarget - genuine.Count) + " to go).");
                        Console.WriteLine("Vary placement a little (slightly left/right, lighter/firmer) like real use.");
                        Collect(device, matcher, store, settings, "genuine", genuineTarget, genuine, csv);
                    }

                    if (!Cts.IsCancellationRequested && impostor.Count < impostorTarget)
                    {
                        Console.WriteLine();
                        Console.WriteLine("STEP 2 of 2 — IMPOSTOR: use fingers that are NOT enrolled, " + impostorTarget +
                                          " times (" + (impostorTarget - impostor.Count) + " to go).");
                        Console.WriteLine("Rotate through all your other fingers (and other people's, if available).");
                        Collect(device, matcher, store, settings, "impostor", impostorTarget, impostor, csv);
                    }

                    Console.WriteLine();
                    Console.WriteLine("Scores saved to " + csv.Path);
                }
            }

            Report(genuine, impostor, settings);
            return 0;
        }

        private static void Collect(
            Mfs100Device device,
            Matcher matcher,
            EnrollmentStore store,
            AppSettings settings,
            string kind,
            int target,
            List<int> scores,
            CsvLog csv)
        {
            int timeoutMs = Math.Max(2000, settings.CaptureTimeoutSeconds * 1000);
            while (scores.Count < target && !Cts.IsCancellationRequested)
            {
                Console.Write("  [" + kind + " " + (scores.Count + 1) + "/" + target + "] place finger… ");
                CaptureResult result = device.CaptureAsync(timeoutMs, Cts.Token).GetAwaiter().GetResult();

                if (!result.Success)
                {
                    if (result.Outcome == CaptureOutcome.Canceled)
                    {
                        Console.WriteLine("stopped.");
                        return;
                    }

                    Console.WriteLine(Describe(result));
                    continue;
                }

                if (result.Quality < settings.MinQuality)
                {
                    Console.WriteLine("quality " + result.Quality + " below " + settings.MinQuality + ", not counted.");
                    continue;
                }

                MatchEvaluation evaluation = matcher.Evaluate(result.IsoTemplate, store, settings.MatchThreshold);
                scores.Add(evaluation.BestScore);
                csv.Write(kind, scores.Count, result.Quality, evaluation.BestScore);
                Console.WriteLine("quality " + result.Quality + ", score " + evaluation.BestScore +
                                  (evaluation.Matched ? " (match at current threshold)" : " (no match at current threshold)"));

                Console.Write("     lift your finger… ");
                Thread.Sleep(1500);
                Console.WriteLine();
            }
        }

        private static string Describe(CaptureResult result)
        {
            switch (result.Outcome)
            {
                case CaptureOutcome.Timeout:
                case CaptureOutcome.NoFinger:
                    return "no finger detected, try again.";
                case CaptureOutcome.LowQuality:
                    return "low-quality read, press flat and try again.";
                case CaptureOutcome.Disconnected:
                    return "scanner disconnected, reconnect it.";
                default:
                    return "scanner error: " + result.ErrorMessage;
            }
        }

        private static void Report(List<int> genuine, List<int> impostor, AppSettings settings)
        {
            Console.WriteLine();
            Console.WriteLine("Genuine attempts:  " + genuine.Count + (genuine.Count > 0 ? "  (score " + Min(genuine) + "–" + Max(genuine) + ")" : string.Empty));
            Console.WriteLine("Impostor attempts: " + impostor.Count + (impostor.Count > 0 ? "  (score " + Min(impostor) + "–" + Max(impostor) + ")" : string.Empty));

            ThresholdStats current = ThresholdAdvisor.Evaluate(genuine, impostor, settings.MatchThreshold);
            Console.WriteLine();
            Console.WriteLine("At current threshold " + current.Threshold + ": " + current.FalseAccepts + " false accept(s), " +
                              current.FalseRejects + " false reject(s) (" + Percent(current.FalseRejectRate) + ").");

            ThresholdRecommendation r = ThresholdAdvisor.Recommend(genuine, impostor);
            Console.WriteLine();
            if (r.Recommended == null)
            {
                Console.WriteLine(r.Note);
                return;
            }

            ThresholdStats rec = r.AtRecommended;
            Console.WriteLine("Recommended threshold " + r.Recommended + ": " + rec.FalseAccepts + " false accept(s), " +
                              rec.FalseRejects + " false reject(s) (" + Percent(rec.FalseRejectRate) + ").");
            Console.WriteLine(r.Note);

            if (rec.FalseAccepts > 0 || r.Recommended.Value == settings.MatchThreshold || Cts.IsCancellationRequested)
            {
                return;
            }

            Console.WriteLine();
            Console.Write("Save threshold " + r.Recommended + " to RidgeKey settings? [y/N] ");
            string answer = Console.ReadLine();
            if (string.Equals((answer ?? string.Empty).Trim(), "y", StringComparison.OrdinalIgnoreCase))
            {
                settings.MatchThreshold = r.Recommended.Value;
                settings.Save();
                Log.Info("Calibration set match threshold to " + r.Recommended.Value + ".");
                Console.WriteLine("Saved. Start RidgeKey again to use it.");
            }
            else
            {
                Console.WriteLine("Not saved. You can set it later in RidgeKey Settings.");
            }
        }

        private static string NewCsvPath()
        {
            string dir = Path.Combine(AppPaths.DataDir, "calibration");
            Directory.CreateDirectory(dir);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string path = Path.Combine(dir, "calibration-" + stamp + ".csv");
            int n = 2;
            while (File.Exists(path))
            {
                path = Path.Combine(dir, "calibration-" + stamp + "-" + n + ".csv");
                n++;
            }

            return path;
        }

        private static string FindLatestCsv()
        {
            string dir = Path.Combine(AppPaths.DataDir, "calibration");
            if (!Directory.Exists(dir))
            {
                return null;
            }

            string[] files = Directory.GetFiles(dir, "calibration-*.csv");
            if (files.Length == 0)
            {
                return null;
            }

            Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
            return files[0];
        }

        private static void LoadCsv(string path, List<int> genuine, List<int> impostor)
        {
            try
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    if (string.IsNullOrWhiteSpace(line) ||
                        line.StartsWith("kind", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string[] parts = line.Split(',');
                    int quality;
                    int score;
                    if (parts.Length < 4 ||
                        !int.TryParse(parts[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out quality) ||
                        !int.TryParse(parts[3].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out score))
                    {
                        continue;
                    }

                    string kind = parts[0].Trim();
                    if (string.Equals(kind, "genuine", StringComparison.OrdinalIgnoreCase))
                    {
                        genuine.Add(score);
                    }
                    else if (string.Equals(kind, "impostor", StringComparison.OrdinalIgnoreCase))
                    {
                        impostor.Add(score);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Could not read " + path + ": " + ex.Message);
                genuine.Clear();
                impostor.Clear();
            }
        }

        private static int Min(List<int> values)
        {
            int m = int.MaxValue;
            foreach (int v in values)
            {
                m = Math.Min(m, v);
            }

            return m;
        }

        private static int Max(List<int> values)
        {
            int m = int.MinValue;
            foreach (int v in values)
            {
                m = Math.Max(m, v);
            }

            return m;
        }

        private static string Percent(double value)
        {
            return (value * 100).ToString("0.#", CultureInfo.InvariantCulture) + "% FRR";
        }

        private static int ReadIntArg(string[] args, string name, int fallback)
        {
            for (int i = 0; i + 1 < args.Length; i++)
            {
                int value;
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(args[i + 1], out value) && value > 0)
                {
                    return value;
                }
            }

            return fallback;
        }

        private static bool HasFlag(string[] args, string name)
        {
            foreach (string arg in args)
            {
                if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Appends each accepted attempt to the CSV and flushes it immediately.</summary>
        private sealed class CsvLog : IDisposable
        {
            private readonly StreamWriter _writer;

            public string Path { get; private set; }

            public CsvLog(string path, bool append)
            {
                Path = path;
                bool hasHeader = append && File.Exists(path) && new FileInfo(path).Length > 0;
                _writer = new StreamWriter(
                    new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read),
                    new UTF8Encoding(false));
                if (!hasHeader)
                {
                    _writer.WriteLine("kind,attempt,quality,best_score");
                    _writer.Flush();
                }
            }

            public void Write(string kind, int attempt, int quality, int score)
            {
                _writer.WriteLine(kind + "," + attempt + "," + quality + "," + score);
                _writer.Flush();
            }

            public void Dispose()
            {
                try
                {
                    _writer.Dispose();
                }
                catch
                {
                    // Best effort.
                }
            }
        }
    }
}
