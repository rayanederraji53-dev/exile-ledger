# Development

## Build and test on Windows

Use a Windows machine with .NET Framework 4.8 and WPF. The build scripts use the framework C# compiler. No NuGet restore or standalone .NET SDK is required. Run commands from the project directory.

| Command | Result |
| --- | --- |
| `.\Build.cmd` | Compiles an optimized standalone app into `build\ExileLedger.exe`. |
| `.\Build.cmd test` | Compiles the app and runs the offline optimizer and WPF tests. Produces PNG previews under `build`. |
| `.\build\Preview.exe --window-test` | Optional interactive-desktop test. Uses a hidden window to exercise startup, resizing, maximizing and restoring across monitors. |
| `.\build\Preview.exe --refresh-test` | Optional live button test. Clicks **Refresh** in WPF, checks the exchange, categories and results, and renders `build\refreshed.png` without writing to your app cache. |
| `.\build\Check.exe live` | Optional network test. Downloads a snapshot and checks all reference categories. Writes JSON to the ignored build directory. |

Run the offline tests first to create both test executables. They use `sample.json` and `reference.json`. Tests cover budgets from 1 to 500 Chaos, sorting, gold and volume limits, integer conversions, editing orders, filtering, price directions and UI layouts.

## Code map

| File | Responsibility |
| --- | --- |
| `Market.cs` | Snapshot validation, exchange pairs, route values and settings |
| `Optimizer.cs` | Path enumeration, integer sizing, cost and liquidity checks, ranking |
| `Feeds.cs` | Public HTTP requests, snapshot consistency, category updates |
| `Desktop.cs`, `Main.xaml` | WPF window, local storage, background refresh, order checks and CSV export |
| `WindowFit.cs`, `app.manifest` | Monitor work areas, DPI and window sizing |
| `Check.cs`, `Preview.cs` | Offline assertions, optional integration checks and previews |
| `gold.tsv`, `sample.json`, `reference.json` | Embedded fee table, example exchange snapshot and reference catalog |

## Route calculations

For a pair with traded quantities X and Y, the forward rate is Y / X. The reverse rate is X / Y. The scanner applies the cushion to the rate before flooring each output. It then works backward with ceiling division to avoid spending unused units. Conversions use exact ingredient counts. The optimizer keeps one valid batch per path for the selected ranking.

When adjusting this logic, test both directions and small budgets. Preserve the checks on both sides of each pair and reject paths with unknown fees. The [trading guide](Trading.md) includes a worked example.

## Make a clean release

Use a Git checkout with all intended changes committed, including the version in `AssemblyInfo.cs`, the manifest and the changelog. Git for Windows and Windows PowerShell are required for this step.

1. Run `.\Release.cmd`. It exports the current commit into a fresh staging folder, runs `Build.cmd test` there and writes the app, portable archive, source archive and checksums under `dist\v<version>`.
2. Check the version and compare the output of `Get-FileHash .\ExileLedger.exe -Algorithm SHA256` in the release directory with the entry in `SHA256SUMS.txt`. Extract the Windows archive and check the app and guides.
3. Tag that commit with the same version and upload the four files to its GitHub release. GitHub's automatic source downloads are separate from the checksummed source archive.

## Reporting issues and contributing

Include the app version, Windows version and the smallest steps that reproduce a problem. For layout issues, include resolution and display scaling. For a route, include the UTC snapshot time, settings and expected whole quantities. Remove account names and personal paths from screenshots.

For code changes, run the offline tests and describe the result. Include an updated example screenshot for visible interface changes. Keep generated binaries, private exports, caches and raw service responses out of commits.

[Back to the overview](../README.md)
