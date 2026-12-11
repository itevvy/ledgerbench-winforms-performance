using System;
using System.Threading;
using System.Windows.Forms;

namespace LedgerBench
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var window = new Bench();
            if (args.Length == 2 && args[0] == "--verify")
                window.Shown += async (s, e) => await Review.Run(window, args[1]);
            Application.Run(window);
            return Environment.ExitCode;
        }
    }

    static class Forecast
    {
        // Each synthetic account accrues interest for 36 months, rounded to cents.
        public static long[] Calculate(int count, CancellationToken token, bool inject, Action<int> progress)
        {
            var cents = new long[count];
            for (int i = 0; i < count; i++)
            {
                if ((i & 255) == 0) { token.ThrowIfCancellationRequested(); progress(i); }
                if (inject && i == count / 2) throw new InvalidOperationException("Injected invalid account at row " + (i + 1) + ".");
                decimal balance = 100m + (i * 7919L % 1000000) / 100m;
                decimal rate = (100 + i % 900) / 120000m;
                for (int month = 0; month < 36; month++)
                    balance += decimal.Round(balance * rate, 2, MidpointRounding.AwayFromZero);
                cents[i] = decimal.ToInt64(balance * 100m);
            }
            progress(count);
            token.ThrowIfCancellationRequested();
            return cents;
        }
    }
}
