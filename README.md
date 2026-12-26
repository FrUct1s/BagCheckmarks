<img src="images/icon.png" width="128" align="right" alt="A leather bag with a golden check mark">

# BagCheckmarks

A small [Dalamud](https://github.com/goatcorp/Dalamud) plugin for Final Fantasy XIV. It puts the game's own golden check mark in the top right corner of every item in your bags that your character has already obtained or registered, so you can see at a glance what you no longer need.

> **Written by AI:** this plugin, including its code, icon and documentation, was written by Claude, Anthropic's AI model, at the request of [FrUct1s](https://github.com/FrUct1s).

## What gets a check mark

Items that unlock something once, if this character already has it: minions, mounts, emotes, orchestrion rolls, Triple Triad cards, hairstyles, fashion accessories, facewear, framer's kits, chocobo barding, master recipe and folklore books, and similar. Tradable or not makes no difference.

## Where it works

- Inventory, in all three layouts
- Chocobo saddlebag and premium saddlebag
- Retainer inventory, in both layouts
- Free company chest

There is nothing to set up. The plugin only reads and draws. It never uses, moves, sells or discards an item.

## Install

1. In the game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, add this address, press **+** and save:
   ```
   https://raw.githubusercontent.com/FrUct1s/BagCheckmarks/main/repo.json
   ```
3. Type `/xlplugins`, search for **BagCheckmarks** and install it.

## Release an update

1. In `BagCheckmarks/BagCheckmarks.csproj`, raise the number in `<Version>`.
2. In `BagCheckmarks/BagCheckmarks.json`, write what changed under `Changelog`.
3. Push both to `main`. You can also edit them directly on GitHub.

GitHub then builds the plugin, publishes the release and updates `repo.json`, and everyone who added the repository gets the update.

After a major game patch, Dalamud usually needs a new API version. Raise the number in the first line of `BagCheckmarks/BagCheckmarks.csproj` to match, then release.

## How it works

| File | What it does |
|---|---|
| `Plugin.cs` | Runs when a bag is drawn and decides which slots get a check mark |
| `BagWindows.cs` | Knows the game's bag windows and which item is in which slot |
| `CheckMark.cs` | Adds the check mark image to a slot |

To build it yourself, install the .NET 10 SDK and run `dotnet build BagCheckmarks -c Release`.

## License

[MIT](LICENSE). Final Fantasy XIV is a trademark of Square Enix. This project is not affiliated with Square Enix.
