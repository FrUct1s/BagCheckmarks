<p align="center">
  <img src="images/icon.png" width="128" alt="A leather bag and a company chest with a golden check mark">
</p>

<h1 align="center">BagCheckmarks</h1>

A small [Dalamud](https://github.com/goatcorp/Dalamud) plugin for Final Fantasy XIV. It puts the game's own golden check mark on every item in your bags and in shops that your character has already obtained or registered, and a softly glowing border around those it doesn't have yet. So you can see at a glance what you no longer need and what is still missing.

> **Written by AI:** this plugin, including its code, icon and documentation, was written by Claude, Anthropic's AI model, at the request of [FrUct1s](https://github.com/FrUct1s).

| | Golden | Green |
|---|---|---|
| **Inventory** | <img src="images/inventory-golden.png" alt="Inventory with golden check marks"> | <img src="images/inventory-green.png" alt="Inventory with green check marks"> |
| **Shop** | <img src="images/shop-golden.png" alt="Shop with golden check marks on cards that are already owned"> | <img src="images/shop-green.png" alt="Shop with green check marks on cards that are already owned"> |
| **Market board** | <img src="images/market-board.png" alt="Market board with a rainbow border around an item that is still missing"> | |
| **Company chest** | | <img src="images/company-chest.png" alt="Free company chest with green check marks"> |

## What gets marked

Items that unlock something once: minions, mounts, emotes, orchestrion rolls, Triple Triad cards, hairstyles, fashion accessories, facewear, framer's kits, chocobo barding, master recipe and folklore books, and similar. Tradable or not makes no difference. If this character already has it, the item gets a check mark. If not, it gets a glowing border.

## Where it works

- Inventory, in all three layouts
- Chocobo saddlebag and premium saddlebag
- Retainer inventory, in both layouts
- Free company chest
- Shops: gil, item exchange, tomestone and other currency, scrip, grand company and company credit shops
- Market board: only the border in the search results, because the game shows its own check marks there

The plugin only reads and draws. It never uses, buys, moves, sells or discards an item.

## Settings

Type `/bagcheckmarks`, or press the gear in the plugin installer.

- **Check mark:** golden, as in item tooltips (default), green or rainbow
- **Glowing border:** on (default) or off, in golden, green or rainbow (default)
- **Shops** and **market board:** on (default) or off

## Install

1. In the game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, add this address, press **+** and save:
   ```
   https://fruct1s.github.io/Plugins/repo.json
   ```
3. Type `/xlplugins`, search for **BagCheckmarks** and install it.

That address has [all of FrUct1s' plugins](https://github.com/FrUct1s/Plugins), so you only need to add it once.

**Used the old address** (`…/BagCheckmarks/main/repo.json`)? It still gets updates. To switch, delete the plugin in the installer, replace the old address with the new one and install the plugin again. Your settings stay.

### Testing versions

New versions come out as a testing version first. To get them, turn on **Get plugin testing builds** in `/xlsettings` under **Experimental**, then right-click BagCheckmarks in the plugin installer and choose **Receive plugin testing versions**.

## License

[MIT](LICENSE). Final Fantasy XIV is a trademark of Square Enix. This project is not affiliated with Square Enix.
