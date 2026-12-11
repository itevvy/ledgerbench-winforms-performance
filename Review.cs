using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LedgerBench
{
    static class Review
    {
        static void Check(bool value, string message, StreamWriter report)
        {
            report.WriteLine((value ? "PASS " : "FAIL ") + message);
            if (!value) throw new InvalidOperationException(message);
        }

        static async Task WaitUntil(Func<bool> predicate)
        {
            var watch = Stopwatch.StartNew();
            while (!predicate())
            {
                if (watch.Elapsed.TotalSeconds > 60) throw new TimeoutException("UI verification exceeded 60 seconds.");
                await Task.Delay(15);
            }
        }

        public static async Task Run(Bench window, string directory)
        {
            try
            {
                Directory.CreateDirectory(directory);
                using (var report = new StreamWriter(Path.Combine(directory, "test-results.txt"), false, Encoding.UTF8))
                using (var csv = new StreamWriter(Path.Combine(directory, "measurements.csv")))
                {
                    report.AutoFlush = true;
                    report.WriteLine("UTC {0:u} | {1} | {2}-bit process | {3} logical CPUs", DateTime.UtcNow, Environment.OSVersion, IntPtr.Size * 8, Environment.ProcessorCount);
                    window.Rows.Value = 200000;
                    window.StartButtons[1].PerformClick();
                    await WaitUntil(() => window.Processed > 0 || !window.Busy);
                    Check(window.Busy && window.StopButton.Enabled, "After accepts input during processing", report);
                    window.StopButton.PerformClick();
                    await WaitUntil(() => !window.Busy);
                    Check(window.States[1] == "Cancelled" && window.Results[1] == null, "Cancel discards partial output", report);
                    window.Inject.Checked = true;
                    foreach (int mode in new[] { 0, 1 })
                    {
                        window.StartButtons[mode].PerformClick();
                        await WaitUntil(() => !window.Busy);
                        Check(window.States[mode] == "Error" && window.Results[mode] == null, "Injected fault handled, mode " + mode, report);
                    }
                    window.Inject.Checked = false;
                    csv.WriteLine("pair,mode,rows,elapsed_ms,max_ui_gap_ms,ui_ticks");
                    for (int pair = 1; pair <= 3; pair++)
                    {
                        foreach (int mode in pair == 2 ? new[] { 1, 0 } : new[] { 0, 1 })
                        {
                            window.StartButtons[mode].PerformClick();
                            await WaitUntil(() => !window.Busy);
                            Check(window.States[mode] == "Complete" && window.Results[mode].Length == window.Rows.Value, "Completed full batch, pair " + pair + " mode " + mode, report);
                            csv.WriteLine("{0},{1},{2},{3},{4},{5}", pair, mode == 0 ? "Before" : "After", window.Rows.Value, window.Times[mode], window.Gaps[mode], window.Ticks[mode]);
                        }
                        Check(window.Ticks[0] == 0 && window.Ticks[1] > 0 && window.Gaps[1] < window.Gaps[0], "UI timer serviced only in After with a smaller maximum gap, pair " + pair, report);
                        Check(window.Results[0].SequenceEqual(window.Results[1]) && window.Verdict.Text.StartsWith("Verified"), "All account IDs and balances match by position, pair " + pair, report);
                    }
                    // Let the native progress-bar animation reach its final position.
                    await Task.Delay(1000);
                    window.Update();
                    using (var bitmap = new Bitmap(window.Width, window.Height))
                    {
                        window.DrawToBitmap(bitmap, new Rectangle(Point.Empty, window.Size));
                        bitmap.Save(Path.Combine(directory, "comparison.png"), ImageFormat.Png);
                    }
                    window.Rows.Value = 1000; window.StartButtons[1].PerformClick();
                    await WaitUntil(() => !window.Busy);
                    Check(!window.Verdict.Text.StartsWith("Verified"), "Different row counts cannot pass comparison", report);
                }
            }
            catch (Exception ex)
            {
                Environment.ExitCode = 1;
                File.AppendAllText(Path.Combine(directory, "test-results.txt"), ex.ToString());
            }
            finally { window.Close(); }
        }
    }
}
