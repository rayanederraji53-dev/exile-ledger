# Using Exile Ledger

A portable Windows scanner for Path of Exile 2, Conquerors of Wraeclast softcore. Double-click **ExileLedger.exe**. It uses the Windows .NET Framework 4.8 runtime and needs no installer, account, game client access or API key.

The window fits the usable area of the display where it opens. You can resize, maximize, or move it between displays. On short windows, scroll inside **Order check** to reach the last amount. The copy and export buttons stay visible.

## First trade

1. Check the date and UTC time at the top right. **Example** means the embedded snapshot is shown. **Cached**, **Offline** or **Stale** means you should check the age of the data. Refresh checks the public feeds at launch and once an hour while the app stays open.
2. Enter your Chaos budget and any amount you want to keep. With 21 Chaos, setting **Keep aside** to 15 limits the first test to 6 Chaos. Set **Gold cap** to what you can spend. Zero means unlimited.
3. Pick a route. The list shows the intermediate items. **Order check** shows the amounts, including Exalted Orbs. Verify the final sale first in the in-game Currency Exchange, then work back through each order. Check the whole quantity at each price.
4. Replace each amount in the right panel with what you could actually get for the previous quantity. The app recalculates the gain, gold and final balance. **Reset amounts** restores the proposed order. **Copy orders** copies the current quantities. **Save routes CSV** exports the original filtered targets.
5. Skip the trade if an order has insufficient stock or the result no longer works for you. Rerun the check if any price changes. The app never places trades.

## Settings and calculations

- Each exchange uses the ratio of the two quantities traded in one hourly snapshot. Rates are historical averages. They can combine purchases and sales at different times. Both sides of an order may have worse prices now.
- **Cushion** reduces the output of each exchange by 6% by default. Each step rounds down to whole items. The scanner works back from the final output using rounded-up input requirements. Unused currency never counts as profit.
- **Min units / hr** defaults to 400 traded units on each pair's item side. The Chaos and Exalted pair uses Exalted volume. **Max volume** defaults to 5% of either side of the hourly volume. Neither measure guarantees stock.
- Routes begin and end with Chaos and use Exalted as a bridge. The scanner checks both directions, including one or two intermediate items. It also checks 10 Chance Shards into one Orb of Chance and selected three-to-one recipes for Liquid Envy, Liquid Disgust and Essence of Opulence. You must perform any conversion in game.
- Each distinct path shows one batch under the active sort. Use the sort button to cycle between highest profit, highest return on spend, lowest gold per Chaos gained, and lowest initial spend. Lower the spend limit to try smaller batches.
- **Gain** is final Chaos minus starting spend. **Balance** includes unspent Chaos. **Gold** is the sum of each requested quantity times its bundled unit fee. Missing fees exclude that path. Confirm the actual fee before trading, especially after patches.
- **Price index** shows 15 exchange categories and 9 listing categories. Direct ratios are quoted per item. Equipment reference prices cannot confirm resale, so equipment listings are excluded from ranked routes.

## Data and storage

[PoE2Scout](https://api.poe2scout.com/swagger/index.html) provides ExchangeSnapshot and SnapshotPairs. [poe.ninja](https://poe.ninja/docs/api) provides category reference prices. [PoE2DB](https://poe2db.tw/us/Currency_Exchange) provides the bundled fee table and [reforging recipes](https://poe2db.tw/us/Reforging_Bench). The embedded example is from 17 December 2026 at 00:00 UTC. Third-party data can lag, change format or become unavailable.

The app keeps settings and last good snapshots in `%LOCALAPPDATA%\ExileLedger\Conquerors`. It checks for a new exchange hour before downloading all pairs. The reference catalog uses a separate 45-minute cache. The app is unsigned.

### Checking for updates

After the startup check finishes, you can click **Refresh** immediately. While it reads the feeds, the button shows **Updating**. The footer reports the check time and whether a new exchange snapshot was loaded. **Same market hour** means the provider still has the previous snapshot. Your edited quantities stay in place when that happens.

Manual checks are spaced five minutes apart. If you click again sooner, the footer gives the next available UTC time. Automatic hourly checks run independently. A feed failure leaves the last usable data on screen.

## Worked example

Suppose you start with 21 Chaos, reserve 15 and spend 6. If the last order returns 8 Chaos, your gain is 2 Chaos, your return on spend is 33.3%, and your final balance is 23 Chaos. Gold is tracked separately. If the last order would return only 6 Chaos, you break even in Chaos and still pay gold. These numbers illustrate the arithmetic.

## Reading the price index

Choose **Price index** and select a category, or search across **All categories**. The **poe.ninja** column is a reference value in Chaos. **Chaos** and **Exalted** are the amounts of each currency per unit from the exchange snapshot. **Gold** is the estimated fee per item you receive. A dash means the pair or fee is unavailable. Hover over an item to see its reference check time.

![Price index with the bundled example data](images/prices.png)

## Troubleshooting

| What you see | What to check |
| --- | --- |
| Example or stale prices | Check your connection, the UTC timestamp and the league. If a refresh fails, wait at least five minutes before retrying. A snapshot more than three hours old is marked stale. |
| No routes | Clear search, select **All routes**, check the reserve and gold cap, or try **Defaults**. A market can have no matching paths. |
| A route disappears when the budget changes | Whole items, exchange volume and gold can make the smaller batch infeasible. |
| The last amount is below the panel | Scroll inside **Order check** or maximize the window. |
| Copy orders is disabled | Check for zero, missing or invalid quantities, overspending, gold above the cap, or no positive gain. |
| A very large estimated gain | Check stock and the final sale first. Separate fills during one hour can produce a ratio you cannot trade now. |

To reset saved settings, close the app and rename `options.json` in the local cache folder. The next launch uses the defaults. Keep the original file if you want to restore your settings.

[Back to the overview](../README.md)
