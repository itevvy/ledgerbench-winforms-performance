using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LedgerBench
{
    sealed class Bench : Form
    {
        internal readonly NumericUpDown Rows = new NumericUpDown();
        internal readonly CheckBox Inject = new CheckBox();
        internal readonly Button[] StartButtons = new Button[2];
        internal readonly Button StopButton;
        internal readonly long[][] Results = new long[2][];
        internal readonly long[] Times = new long[2], Gaps = new long[2];
        internal readonly int[] Ticks = new int[2];
        internal readonly string[] States = { "Ready", "Ready" };
        internal readonly Label Verdict;
        internal bool Busy { get { return source != null; } }
        internal int Processed { get { return Volatile.Read(ref processed); } }
        readonly Label[] metrics = new Label[2], details = new Label[2], gaps = new Label[2];
        readonly ProgressBar[] bars = new ProgressBar[2];
        readonly ListBox log = new ListBox();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 50 };
        readonly Stopwatch clock = new Stopwatch();
        readonly Color ink = Color.FromArgb(26, 45, 58), teal = Color.FromArgb(0, 105, 99);
        CancellationTokenSource source;
        int active, count, processed;
        long last;
        bool closing;

        public Bench()
        {
            Text = "LedgerBench | WinForms performance comparison";
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(916, 626);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.FromArgb(244, 247, 248);
            Font = new Font("Segoe UI", 10);
            ClientSize = new Size(900, 470);
            BackColor = Color.White;
            LabelAt(this, "Account forecast benchmark", 20, 12, 650, 36, 18, ink);
            LabelAt(this, "Synthetic data   /   36 monthly interest postings per account", 21, 53, 810, 25, 10, SystemColors.GrayText);
            var toolbar = new Panel { BackColor = SystemColors.Control, Bounds = new Rectangle(0, 89, 900, 52) };
            Controls.Add(toolbar);
            LabelAt(toolbar, "Accounts", 20, 16, 82, 25, 10, ink);
            Rows.SetBounds(104, 13, 118, 28);
            Rows.Minimum = 1000; Rows.Maximum = 500000; Rows.Increment = 10000;
            Rows.Value = 200000; Rows.ThousandsSeparator = true; toolbar.Controls.Add(Rows);
            Inject.Text = "Simulate data error"; Inject.SetBounds(245, 10, 180, 32); toolbar.Controls.Add(Inject);
            StopButton = ButtonAt(toolbar, "Cancel", 776, 8, 104, ink);
            StopButton.Enabled = false;
            StopButton.Click += (s, e) => { if (source != null) { source.Cancel(); StopButton.Enabled = false; } };
            int[] columns = {20, 265, 476, 592, 718};
            string[] headings = {"Execution mode", "Processed", "Elapsed", "Max UI gap", "Progress"};
            for (int col = 0; col < columns.Length; col++)
                LabelAt(this, headings[col], columns[col], 159, 112, 27, 10, SystemColors.GrayText);
            for (int i = 0; i < 2; i++)
            {
                int mode = i, y = 193 + i * 42;
                LabelAt(this, i == 0 ? "Before  /  UI thread" : "After  /  Background task", 20, y, 233, 30, 11, ink);
                metrics[i] = LabelAt(this, "Ready", columns[1], y, 205, 28, 10, ink);
                details[i] = LabelAt(this, "-", columns[2], y, 112, 28, 10, ink);
                gaps[i] = LabelAt(this, "-", columns[3], y, 120, 28, 10, ink);
                bars[i] = new ProgressBar { Bounds = new Rectangle(columns[4], y + 6, 162, 12) };
                Controls.Add(bars[i]);
                StartButtons[i] = ButtonAt(toolbar, i == 0 ? "Run before" : "Run after", 554 + i * 111, 8, 104, ink);
                StartButtons[i].Click += async (s, e) => await RunMode(mode);
            }
            Verdict = LabelAt(this, "Run both modes to compare account balances.", 20, 277, 860, 29, 11, teal);
            LabelAt(this, "Run history", 20, 323, 300, 24, 11, ink);
            log.SetBounds(20, 355, 860, 100); log.HorizontalScrollbar = true; Controls.Add(log);
            AddLog("Ready. Select a batch size and run either mode.");
            timer.Tick += (s, e) => { RecordGap(); Ticks[active]++; Render(); };
            FormClosing += (s, e) => { if (Busy) { closing = true; e.Cancel = true; source.Cancel(); } };
        }

        Label LabelAt(Control parent, string text, int x, int y, int w, int h, int size, Color color)
        {
            var label = new Label { Text = text, ForeColor = color, Font = new Font("Segoe UI", size),
                Bounds = new Rectangle(x, y, w, h), AutoEllipsis = true };
            parent.Controls.Add(label); return label;
        }

        Button ButtonAt(Control parent, string text, int x, int y, int w, Color color)
        {
            var button = new Button { Text = text, UseVisualStyleBackColor = true,
                FlatStyle = FlatStyle.Standard, Bounds = new Rectangle(x, y, w, 38) };
            button.FlatAppearance.BorderSize = 0; parent.Controls.Add(button); return button;
        }

        void AddLog(string message)
        {
            if (log.Items.Count >= 200) log.Items.RemoveAt(0);
            log.Items.Add(DateTime.Now.ToString("HH:mm:ss") + "    " + message);
            log.TopIndex = log.Items.Count - 1;
        }

        void RecordGap()
        {
            long now = clock.ElapsedMilliseconds;
            Gaps[active] = Math.Max(Gaps[active], now - last);
            last = now;
        }

        void Render()
        {
            int done = Processed, percent = (int)(100L * done / count);
            bars[active].Value = percent;
            metrics[active].Text = string.Format("{0:N0} ({1}%)", done, percent);
            if (States[active] == "Error" || States[active] == "Cancelled")
                metrics[active].Text = States[active] + "  " + metrics[active].Text;
            details[active].Text = clock.ElapsedMilliseconds.ToString("N0") + " ms";
            gaps[active].Text = Gaps[active].ToString("N0") + " ms";
        }

        async Task RunMode(int mode)
        {
            if (Busy) return;
            active = mode; count = (int)Rows.Value; processed = 0;
            bool inject = Inject.Checked;
            source = new CancellationTokenSource();
            var token = source.Token;
            Results[mode] = null;
            Rows.Enabled = Inject.Enabled = StartButtons[0].Enabled = StartButtons[1].Enabled = false;
            StopButton.Enabled = mode == 1;
            States[mode] = "Running"; Verdict.Text = "Comparison pending";
            last = Gaps[mode] = Ticks[mode] = 0;
            clock.Reset(); Render(); Refresh();
            clock.Start(); timer.Start();
            try
            {
                Func<long[]> calculate = () => Forecast.Calculate(count, token, inject, n => Volatile.Write(ref processed, n));
                var result = mode == 0 ? calculate() : await Task.Run(calculate, token);
                token.ThrowIfCancellationRequested();
                Results[mode] = result; States[mode] = "Complete";
            }
            catch (OperationCanceledException) { States[mode] = "Cancelled"; }
            catch (Exception ex) { States[mode] = "Error"; AddLog(ex.Message); }
            finally
            {
                clock.Stop(); timer.Stop(); RecordGap(); Times[mode] = clock.ElapsedMilliseconds;
                Render(); AddLog((mode == 0 ? "Before" : "After") + "   /   " + metrics[mode].Text + "   /   " + States[mode] + "  /  elapsed " + details[mode].Text + ", UI gap " + gaps[mode].Text);
                source.Dispose(); source = null;
                Rows.Enabled = Inject.Enabled = StartButtons[0].Enabled = StartButtons[1].Enabled = true;
                StopButton.Enabled = false;
                Verdict.Text = "Run both modes with the same account count to compare.";
                if (Results[0] != null && Results[1] != null && Results[0].Length == Results[1].Length)
                    Verdict.Text = Results[0].SequenceEqual(Results[1]) ?
                        string.Format("Verified   /   All {0:N0} account balances match", Results[0].Length) : "Mismatch   /   Account balances differ";
                if (closing) Close();
            }
        }
    }
}
