# LedgerBench �� UP-002
A C# WinForms demo for investigating a desktop application that becomes unresponsive during a batch calculation. Both buttons run the same synthetic 36-month account forecast. Each row has a stable account index, an opening balance and a rate. Each monthly interest posting is rounded to cents.

## Run on Windows
Build the Release configuration using the instructions below. Open `bin/Release/LedgerBench.exe` on Windows with .NET Framework 4.8 or later installed. No NuGet packages, database, network or paid controls are required.

1. Leave Accounts at 200,000. Click **Run before**. The window cannot process user input or update progress until the calculation returns.
2. Click **Run after**. The worker publishes its processed count. A 50 ms WinForms timer samples progress on the UI thread. The two table rows retain the most recent measurements.
3. Check the verification line. Both completed runs must have the same row count and the same balance in cents at every account index.
4. To test cancellation, select 500,000 accounts, start After and immediately click **Cancel run**. A cancelled or failed run discards its output. The processed counter is sampled in blocks of 256.
5. Select **Simulate a data error** to inject a fault halfway through either run. Read the account number in the activity log. Clear the box and start again.

## Build from source
In Visual Studio on Windows, install the .NET desktop development workload and the .NET Framework 4.8 targeting pack. Open `LedgerBench.csproj`, select Release and build. Press F5 to launch. From a Visual Studio Developer Command Prompt:
```bat
msbuild LedgerBench.csproj /p:Configuration=Release
bin\Release\LedgerBench.exe
```

## Reproduce the developer tests
From PowerShell at the extracted project root:
```powershell
$p = Start-Process '.\bin\Release\LedgerBench.exe' -ArgumentList '--verify review-output' -Wait -PassThru
$p.ExitCode
```
Use a writable working directory. Exit code 0 means the UI checks passed. The run saves its own CSV, text results and PNG in review-output. The delivered run is under evidence. Review.cs drives the displayed window through its normal buttons and message loop. Bench.cs owns presentation and scheduling. Program.cs contains startup and the shared forecast calculation.

## Measurement
Elapsed time covers the calculation, including worker scheduling and return to the UI when applicable. Output comparison and painting are outside this interval. Max UI gap is the longest interval between run start, UI timer callbacks and run completion. This measures the application's ability to service its message loop. It does not directly measure mouse-to-screen latency. See TEST_REPORT.md for the paired results and scope.

## Acceptance and measured outcome
Development, user testing on Windows and business-owner review are complete for v1.0.0. Across three paired trials, the median maximum UI gap fell from 644 ms to 71 ms. Median elapsed batch time increased from 644 ms to 679 ms. The observed gain was UI responsiveness. All account balances matched.

