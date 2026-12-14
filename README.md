# Auto Recycle Tiers

A [BepInEx](https://github.com/BepInEx/BepInEx) mod for Void Crew that extends the fabricator's auto-recycle. The game only auto-recycles alloy clusters, once the fabricator reaches level 2. This mod lets you choose any recyclable item (Mk I-III modules, Animus crates, weapons such as the Benediction Cannon, ammo, mods and so on), behind the same level 2 unlock.

## Features

- An **Auto Recycle** tab on the fabricator, shown once the fabricator has the auto-recycle upgrade.
- Items that come in three ranks (Mk I-III, or Small/Medium/Large) have one entry each, and Rank 1/2/3 boxes choose which ranks are recycled.
- Select all / Unselect all (items only), plus a separate **Recycle blank crates** option, off by default.
- Items the fabricator has just printed are never recycled automatically. Take one out and put it back in and it is.
- Quest and unique items are never listed.
- Only items the fabricator can recycle are listed.

## Defaults

The tab's choices last for the current run. The defaults each run starts with are set in **Void Manager** (F5, Auto Recycle Tiers, Auto recycle defaults) or by editing `BepInEx/config/voidcrew.autorecycletiers.cfg`. They are not changed from the fabricator.

## Install

Install through r2modman or the Thunderstore app, which also installs the dependencies:

- BepInExPack 5.4.2305
- Void Manager 1.2.11

To install by hand, put `VoidCrewAutoRecycle.dll` in `BepInEx/plugins`.

## Building

Needs the .NET SDK and a Void Crew install. Put `BepInEx.dll`, `0Harmony.dll` and `VoidManager.dll` in `libs/`, then run:

```powershell
./build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Void Crew"
```

This produces `VoidCrewAutoRecycle.dll`. Copy it to `package/plugins/` and zip `package/` for Thunderstore.

## Layout

| File | Purpose |
| --- | --- |
| `Plugin.cs` | Plugin entry, config defaults, per-run selection, recycle patch, fabricator tab |
| `Catalog.cs` | Builds the list of recyclable items and their ranks from the game's data |
| `VoidManagerMenu.cs` | Void Manager registration and the defaults menu |
| `package/` | Thunderstore package contents |
