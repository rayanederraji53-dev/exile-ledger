# Exile Ledger

Find Path of Exile 2 currency exchange routes to find the most profitable trades and make those divs  , then check the quantities against offers in game.

**Windows desktop** · **.NET Framework 4.8** · **Conquerors of Wraeclast softcore** · **v1.0.0**

[Download for Windows](https://github.com/rayanederraji53-dev/exile-ledger/releases/latest/download/ExileLedger.exe) · [All downloads](https://github.com/rayanederraji53-dev/exile-ledger/releases/latest) · [Trading guide](docs/Trading.md) · [Build and test](docs/Development.md) · [Release notes](CHANGELOG.md)

![Trade routes and editable order amounts using the bundled 21 Chaos example](docs/images/routes.png)

## Download and run

1. Open the [latest release](https://github.com/rayanederraji53-dev/exile-ledger/releases/latest).
2. Download **ExileLedger.exe** for the standalone app, or extract the **windows.zip** package for the app and offline guides.
3. Run **ExileLedger.exe**. No installer, game credentials or API key are required. This build is unsigned. The release includes SHA-256 checksums.

The app checks for market data at launch and every hour while open. Click **Refresh** to check manually. The footer reports the check time in UTC. The timestamp at the top shows the exchange snapshot hour, which can stay the same after a successful check.

## Try a small trade

Set **Budget** to 21 Chaos and **Keep aside** to 15 to limit a trade to 6 Chaos. Set **Gold cap** to the amount you can spend. Select a route and replace each amount in **Order check** with the quantity available in game.

**Check the timestamp and verify the final sale first.** Estimates use completed trades from an hourly snapshot. Prices and stock can change between orders. The app never places orders or controls the game.

| Feature | What it does |
| --- | --- |
| Trade routes | Tests whole quantities under your budget, gold, cushion and volume limits. Ranks each path by profit, ROI, gold efficiency or initial spend. |
| Order check | Recalculates gain, final balance and fees as you edit. Copies the current steps to the clipboard. |
| Price index | Searches 15 exchange categories and 9 listing categories. Listing estimates stay out of the route rankings. |
| CSV export | Saves the original targets for the currently filtered routes. |
| Offline example | Lets you explore the interface if the data services are unavailable. The screenshot above uses the bundled example. |

## Data and privacy

The app reads public exchange snapshots from [PoE2Scout](https://api.poe2scout.com/swagger/index.html) and category prices from [poe.ninja](https://poe.ninja/poe2/economy/conquerorsofwraeclast/currency?value=chaos). The bundled gold fees and recipes use [PoE2DB](https://poe2db.tw/us/Currency_Exchange). The [guide](docs/Trading.md) explains how the figures are calculated and when the app refreshes.

Settings and the most recent successful downloads stay under `%LOCALAPPDATA%\ExileLedger\Conquerors`. CSVs go to a location you choose. Exile Ledger is an independent community tool with no affiliation to Grinding Gear Games or the data providers.

## Build from source

On Windows, open a terminal in the source folder and run `.\Build.cmd test`. The executable appears in `build\ExileLedger.exe`. See [Development](docs/Development.md) for clean packages, test coverage and contribution guidelines.
