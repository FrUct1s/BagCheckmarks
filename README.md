<p align="center">
  <img src="images/icon.png" width="128" alt="A leather bag and a company chest with a rainbow check mark">
</p>

<h1 align="center"><img src="images/title.svg" height="44" alt="BagCheckmarks"></h1>

<p align="center">
  <img src="https://img.shields.io/badge/game-Final_Fantasy_XIV-1f6feb" alt="game: Final Fantasy XIV">
  <img src="https://img.shields.io/badge/plugin_for-Dalamud-d73a49" alt="plugin for: Dalamud">
  <a href="https://github.com/FrUct1s/BagCheckmarks/releases"><img src="https://img.shields.io/github/downloads/FrUct1s/BagCheckmarks/total?label=downloads&color=2ea44f" alt="Number of downloads"></a>
  <a href="https://discord.com/users/73709835916414976"><img src="https://img.shields.io/badge/Discord-fruct1s-5865F2?logo=discord&logoColor=white" alt="Discord: fruct1s"></a>
</p>

<p align="center"><img src="images/rainbow-line.svg" width="100%" height="4" alt=""></p>

A small **[Dalamud](https://github.com/goatcorp/Dalamud)** plugin for Final Fantasy XIV. It puts the game's own **golden check mark** on every item in your bags and in shops that your character has **already obtained or registered**, and a **softly glowing border** around those it **doesn't have yet**. So you can see at a glance what you no longer need and what is still missing.

> [!NOTE]
> **AI ([Pair](https://ai-declaration.md/)):** **[FrUct1s](https://github.com/FrUct1s)** and Claude create the code together. Images/Icons are generated.

<p align="center">
  <img src="images/overview.png" alt="Check marks and borders in golden, green and rainbow, in bags, on the market board and in shops, and the list of what's still missing, inside the game's tooltip or in its own window">
</p>

## What gets marked

Items that unlock something once: **minions**, **mounts**, **emotes**, **orchestrion rolls**, **Triple Triad cards**, **hairstyles**, **fashion accessories**, **facewear**, **framer's kits**, **chocobo barding**, **master recipe** and **folklore books**, and similar. Tradable or not makes no difference.

**Coffers**, sacks, lockboxes, **Triple Triad card packs**, **treasure maps** and **faded orchestrion rolls** get the check mark once you have everything they can give. For treasure maps, that includes the treasure dungeon they can lead to. Hover over one to see what you're still missing.

The game doesn't say what coffers and maps contain, so this comes from a [list](BagCheckmarks/Contents.json) made with the [FFXIV wiki](https://ffxiv.consolegameswiki.com), [Teamcraft](https://ffxivteamcraft.com) and [Garland Tools](https://www.garlandtools.org). It is built into the plugin, which also downloads the newest one from this repository when it starts.

**Exchange items** such as totems, vouchers, potsherds, certificates and event tokens get the check mark once you have everything that shops give for them and that can be unlocked. Hovering also works for currencies such as bicolor gemstones, MGP and scrips. This comes from the game's own shop data.

- **Already have it:** the item gets a **check mark**, at the bottom right of the icon. In bags it moves to the top right if the item shows a count.
- **Don't have it yet:** it gets a **glowing border**.

## Where it works

- **Inventory**, in all three layouts
- **Chocobo saddlebag** and premium saddlebag
- **Retainer inventory**, in both layouts
- **Free company chest**
- **Shops:** gil, item exchange, tomestone and other currency, scrip, grand company and company credit shops
- **Market board:** the border in the search results, and check marks only on treasure maps, coffers, card packs, faded rolls and exchange items, because the game shows its own on everything else

> [!TIP]
> **The plugin only reads and draws.** It never uses, buys, moves, sells or discards an item.

## Settings

Type `/bagcheckmarks` (`/bagc`), or press the gear in the plugin installer.

- **Check mark:** on (default) or off, in <img src="images/golden.svg" height="20" align="absmiddle" alt="golden"> as in item tooltips (default), <img src="images/green.svg" height="20" align="absmiddle" alt="green"> or <img src="images/rainbow.svg" height="20" align="absmiddle" alt="rainbow">
- **Glowing border:** on (default) or off, in <img src="images/golden.svg" height="20" align="absmiddle" alt="golden">, <img src="images/green.svg" height="20" align="absmiddle" alt="green"> or <img src="images/rainbow.svg" height="20" align="absmiddle" alt="rainbow"> (default)
- **Shops** and **market board:** on (default) or off
- **Server Info Bar:** on or off (default). Shows ✓ □ in your colors. Left click for the next color, right click for the settings. It can also count the items in your bags that you can still unlock, for example ✓ □ 3.
- **List what's missing:** on (default) or off. Shows what a coffer, treasure map, faded roll, exchange item or currency can still give you when you hover over it, with the amount you need in a shop, for example "Uolon Horn (x100)". It is inside the game's tooltip (default) or in a window next to it. Inside the tooltip needs a version of Dalamud that is still in beta; until then you see the window.
- **Theme:** the round buttons at the top right change the look of the settings window: golden, green, rainbow or Dalamud (default), which uses your own Dalamud style.
- **Chat commands:** hover over a setting to see its commands, for example `/bagc border green` or short `/bagc b g`. `/bagc status` shows all settings.

## Install

1. In the game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, add this address, press **+** and save:
   ```
   https://fruct1s.github.io/Plugins/repo.json
   ```
3. Type `/xlplugins`, search for **BagCheckmarks** and install it.

That address has **[all of FrUct1s' plugins](https://github.com/FrUct1s/Plugins)**, so you only need to add it once.

## License

**[MIT](LICENSE)**. Final Fantasy XIV is a trademark of Square Enix. This project is not affiliated with Square Enix.

---

Source on GitHub: **[FrUct1s/BagCheckmarks](https://github.com/FrUct1s/BagCheckmarks)** · All plugins: **[FrUct1s/Plugins](https://github.com/FrUct1s/Plugins)**
