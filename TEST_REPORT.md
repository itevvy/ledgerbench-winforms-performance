# UP-002 developer verification
Release executable, .NET Framework 4.8 target, Windows host, 32-bit process, 22 logical processors. Automated verification used a live WinForms message loop. Each measured run processed 200,000 deterministic synthetic accounts. The cancellation and fault cases ran first. Run order was Before/After, After/Before, Before/After.

| Pair | Before elapsed (ms) | After elapsed (ms) | Before max UI gap (ms) | After max UI gap (ms) | UI ticks Before / After |
|---|---:|---:|---:|---:|---|
| 1 | 644 | 679 | 644 | 71 | 0 / 10 |
| 2 | 636 | 662 | 636 | 77 | 0 / 10 |
| 3 | 649 | 778 | 649 | 68 | 0 / 12 |
| Median | 644 | 679 | 644 | 71 | 0 / 10 |

The message loop serviced 10 to 12 ticks during each background run. All 200,000 account balances matched for all three pairs. The background runs took longer on this host. These three local observations establish UI responsiveness on this machine and provide no general throughput guarantee.

## Functional evidence
17 assertions passed. The test exercised the After cancel button during actual work, partial-output disposal, a forced failure in each mode, a successful restart, six completed batches, three responsiveness comparisons, three full row-by-row comparisons and rejection of mismatched batch sizes. The attached PNG is a capture of the running form after pair 3. Raw evidence is in measurements.csv and test-results.txt under evidence/.

Developer verification complete. User testing on Windows and business-owner review are complete. The owner approved v1.0.0 for public release. The developer build and run were verified through MSBuild on Windows. Launching through the Visual Studio IDE and on a second Windows machine have not been independently tested.
