<p align="center">
  <img src="images/icon.png" width="128" alt="A leather bag and a company chest with a rainbow check mark">
</p>

<p align="center"><img src="images/title.svg" height="44" alt="BagCheckmarks"></p>

<p align="center">
  <img src="https://img.shields.io/badge/game-Final_Fantasy_XIV-1f6feb" alt="game: Final Fantasy XIV">
  <img src="https://img.shields.io/badge/plugin_for-Dalamud-d73a49" alt="plugin for: Dalamud">
  <a href="https://github.com/FrUct1s/BagCheckmarks/releases"><img src="https://img.shields.io/github/downloads/FrUct1s/BagCheckmarks/total?label=downloads&color=2ea44f" alt="Number of downloads"></a>
  <a href="https://discord.com/users/73709835916414976"><img src="https://img.shields.io/badge/Discord-fruct1s-5865F2?logo=discord&logoColor=white" alt="Discord: fruct1s"></a>
</p>

<p align="center"><img src="images/rainbow-line.svg" width="100%" height="4" alt=""></p>

A small **[Dalamud](https://github.com/goatcorp/Dalamud)** plugin for Final Fantasy XIV that shows which items you already have. Everything you've unlocked gets the game's golden **check mark**, everything you're still missing gets a **glowing border**. Works in your bags, in shops and on the market board.

## Install

1. In the game, type `/xlsettings` and open the **Experimental** tab.
2. Add this address under **Custom Plugin Repositories**, press **+** and save:
   ```
   https://fruct1s.github.io/Plugins/repo.json
   ```
3. Type `/xlplugins`, search for **BagCheckmarks** and install it.

**[All my plugins](https://github.com/FrUct1s/Plugins)** use the same address, so you only need to add it once.

> [!NOTE]
> **AI ([Copilot](https://ai-declaration.md/)):** Claude writes most of the code, and **[FrUct1s](https://github.com/FrUct1s)** plans, reviews and tests. Images/Icons are generated.

## What gets marked

<p align="center">
  <img src="images/overview.png" alt="Check marks and borders in golden, green and rainbow, in bags, on the market board and in shops, and the list of what's still missing, inside the game's tooltip or in its own window">
</p>

Anything you unlock once: **minions**, **mounts**, **emotes**, **orchestrion rolls**, **Triple Triad cards**, **hairstyles**, **fashion accessories**, **facewear**, **framer's kits**, **chocobo barding**, **master recipe** and **folklore books** and so on. It doesn't matter if you can trade them or not.

**Coffers**, **treasure maps**, **card packs** and **exchange items** get the check mark once you have everything you can get from them. Hover over one to see what you're still missing.

<details markdown="1">
<summary><picture><img src="images/click-to-open.svg" height="24" align="absmiddle" alt="Click to open"></picture> <b>More about coffers, maps and exchange items</b></summary>

This works for:

- **Coffers**, sacks, lockboxes, **card packs**, **faded orchestrion rolls** and **treasure maps**, including the dungeon a map can lead to
- **Exchange items** like totems, vouchers, potsherds, certificates and event tokens

You can also hover over currencies like bicolor gemstones, MGP and scrips.

The game doesn't say what's inside coffers and maps, so I use a [list](BagCheckmarks/Contents.json), made with the [FFXIV wiki](https://ffxiv.consolegameswiki.com), [Teamcraft](https://ffxivteamcraft.com) and [Garland Tools](https://www.garlandtools.org). It's built into the plugin, which also gets the newest one when it starts. What shops give comes from the game itself.

</details>

The check mark is at the bottom right of the icon. In bags it moves to the top right if the item shows a count.

## Where it works

- **Inventory** and **retainers**, in every layout
- **Chocobo saddlebag**, also the premium one
- **Free company chest**
- **Shops:** gil, item exchange, tomestones and other currencies, scrips, grand company and company credits
- **Market board:** the game already has its own check marks there, so you mostly just get the border. Treasure maps, coffers, card packs, faded rolls and exchange items get the check mark too.

> [!TIP]
> **The plugin only looks at your items.** It never uses, buys, moves, sells or discards anything.

## Settings

Type `/bagcheckmarks` or `/bagc`, or press the gear in the plugin installer. Everything is on by default except the Server Info Bar.

<details markdown="1">
<summary><picture><img src="images/click-to-open.svg" height="24" align="absmiddle" alt="Click to open"></picture> <b>All settings</b></summary>

- **Check mark:** <img src="images/golden.svg" height="20" align="absmiddle" alt="golden"> (default), <img src="images/green.svg" height="20" align="absmiddle" alt="green"> or <img src="images/rainbow.svg" height="20" align="absmiddle" alt="rainbow">
- **Glowing border:** <img src="images/golden.svg" height="20" align="absmiddle" alt="golden">, <img src="images/green.svg" height="20" align="absmiddle" alt="green"> or <img src="images/rainbow.svg" height="20" align="absmiddle" alt="rainbow"> (default)
- **Shops** and **market board**
- **Server Info Bar:** shows ✓ □ in your colors. Left click for the next color, right click for the settings. It can also count what you can still unlock from your bags, for example ✓ □ 3.
- **List what's missing:** shows up when you hover over a coffer, map, faded roll, exchange item or currency, with the amount you need in a shop, for example "Uolon Horn (x100)". It's inside the game's tooltip (default) or in a window next to it. The tooltip needs a Dalamud version that is still in beta. Until that's out, you get the window.
- **Theme:** the round buttons at the top right change the look of the settings window: golden, green, rainbow or your own Dalamud style (default).
- **Chat commands:** hover over a setting to see its commands, for example `/bagc border green` or just `/bagc b g`. `/bagc status` shows all settings.

</details>

## License

**[MIT](LICENSE)**. Final Fantasy XIV is a trademark of Square Enix. Game images © SQUARE ENIX. This project is not affiliated with Square Enix.

---

Source on GitHub: **[FrUct1s/BagCheckmarks](https://github.com/FrUct1s/BagCheckmarks)** · All plugins: **[FrUct1s/Plugins](https://github.com/FrUct1s/Plugins)**
