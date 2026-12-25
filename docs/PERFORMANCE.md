# Local performance observations

These observations are from one Windows 11 x64 machine with 4 GB RAM and one 1366 × 768 monitor. They describe individual runs. File caching, background load and memory pressure affect the results.

| Extracted 1.0.0 package | Self-contained | Framework-dependent |
| --- | ---: | ---: |
| ZIP bytes | 76,248,498 | 227,887 |
| First welcome window detected by UI Automation | 3.48 s | 4.47 s |
| Welcome window working set after 3 s | 105.4 MiB | 85.6 MiB |
| Fresh tray-only working set | 73.7 MiB | 69.1 MiB |
| Fresh tray-only private memory | 31.3 MiB | 30.5 MiB |
| CPU time delta while idle | 15.6 ms in 8.01 s | 0.0 ms in 8.02 s |

The startup measurement includes process launch, waiting for the first top-level window and automation polling. It is not a time-to-interactive benchmark. Tray measurements used a new process launched with `--tray`, a three-second settling interval, and an eight-second process CPU time sample. A zero delta can reflect timer resolution. Active editing, large captures and the UI after a session may use substantially more memory.

A separate Release test rendered the three synthetic code, error and conversation regions to a 652 × 730 bitmap. After one warm-up, one 21-render run measured a 2.69 ms median and 3.38 ms 95th percentile. This measures in-memory layout and rendering only. It excludes desktop capture, clipboard encoding, saving and launch.

In a 60-session loop creating, cutting, composing and flattening sample images, the process GDI handle count was 3 before and 3 after. This is a focused resource check, not proof of the absence of all leaks.
