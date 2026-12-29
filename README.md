# Dumpster Diving Simulator — BepInEx Mod Suite

A collection of 10 modular **BepInEx 5** mods for **Dumpster Diving Simulator** built on a shared framework (`DDS_ModFramework`), adding native in-game Tablet apps, a 6-category Skill Tree, Procedural World generation, Dynamic Events, Side-Hustle Jobs, Scrap/Crypto Exchange, Expanded Storage Auctions, Black Market (ShadowNet), Custom Music playback, and a runtime 3D Prefab Loader.

---

## Included Mods

| Mod | Version | Tablet App | Default Hotkey | Description |
| --- | --- | --- | --- | --- |
| **DDS_ModFramework** | `1.0.0` | — | — | Shared core framework (required by all mods): per-slot mod save persistence, Tablet app registry, modifier pipeline, event hooks, hotkey manager, and UI kit. |
| **DDS_SkillTree** | `1.0.0` | **Skills** | `K` | 6-category multi-branching Skill Tree & XP progression system with HUD popups, keystones, and configurable respec. |
| **DDS_RandomWorld** | `0.2.0` | **World Atlas** | `F8` | Procedural town & island generator with saved world library, map updates, and travel back to Vanilla Island (`F7` quick generate, `F9` audit, `F10` inspect). |
| **DDS_DynamicEvents** | `1.1.0` | **Events+** | `F2` | Daily dynamic town events, weather surges, blackouts, and festivals with configurable roll chance. |
| **DDS_CustomJobs** | `1.1.0` | **SideGigs** | `F3` | Additional side-hustle job modules, completion streaks, and native Tablet app integration. |
| **DDS_ScrapMarketTicker** | `1.1.0` | **ScrapEx** | `F4` | Live ScrapCrypto, commodities futures, and stock ticker exchange with portfolio tracking. |
| **DDS_StorageWars** | `1.1.0` | **Auction+** | `F5` | Expanded storage auctions with themed units, rival bidder AI, scouting, jackpots, and extra daily auctions. |
| **DDS_BlackMarket** | `1.1.0` | **ShadowNet** | `F6` | Midnight fence, underground perks, stolen goods dealer, and heat system. |
| **DDS_PrefabLoader** | `1.0.0` | **Prefabs** | `F8`* | Runtime `.fbx`, `.obj`, and `.blend` 3D prefab loader that injects custom loot items into dumpsters, heavy catalogs, and cleaning/repair benches. |
| **DDS_MusicExpansion** | `1.0.0` | **Music** *(native)* | *(configurable)* | Adds a dedicated Custom Music section to the in-game Tablet Music app supporting `.mp3`, `.ogg`, `.wav`, and `.aiff` with disk metadata caching. |

> \* **Hotkey Note:** Both `DDS_RandomWorld` and `DDS_PrefabLoader` default to `F8`. You can rebind either one (or disable any hotkey by setting it to `None`) in `BepInEx/config/com.dds.randomworld.cfg` or `com.dds.prefabloader.cfg` after launching once, or open any app directly from the in-game Tablet.

---

## Easy Installation (Drag & Drop)

1. Go to the **[Releases](https://github.com/starstilanx/Dumpster-Diving-Simulator-Mods/releases)** page and download:
   - **`DDS-Mods-Bundle-v1.0.0.zip`** *(includes BepInEx 5.4.23.6 + all 10 mods)*
   - *(Optional)* **`DDS-PrefabLoader-CustomPrefabs-v1.0.0.zip`** *(26 curated 3D model packs for `DDS_PrefabLoader`)*
2. Locate your **Dumpster Diving Simulator** installation folder (typically `C:\Program Files (x86)\Steam\steamapps\common\Dumpster Diving Simulator` — you can also right-click the game in Steam → **Manage** → **Browse local files**).
3. Extract the contents of `DDS-Mods-Bundle-v1.0.0.zip` directly into the game's root folder (the same folder containing `DDS.exe`), merging folders if prompted.
   - You should see `BepInEx/`, `winhttp.dll`, `doorstop_config.ini`, and `.doorstop_version` next to `DDS.exe`.
4. *(Optional)* If you downloaded the **CustomPrefabs** pack, extract it into the same game root folder so the packs land in `BepInEx/plugins/DDS_PrefabLoader/CustomPrefabs/`.
5. Launch the game normally through Steam.

### Removing Individual Mods
Every mod (except `DDS_ModFramework`, which the others depend on) is modular. To disable a specific mod, simply delete or move its subfolder inside `BepInEx/plugins/`.

### Uninstalling Completely
Delete `BepInEx/`, `winhttp.dll`, `doorstop_config.ini`, and `.doorstop_version` from the game's root folder.

---

## Adding Custom Music & Custom Prefabs

- **Custom Music (`DDS_MusicExpansion`):**
  Drop `.mp3`, `.ogg`, `.wav`, or `.aiff` files into:
  ```text
  BepInEx/plugins/DDS_MusicExpansion/CustomMusic/
  ```
  Subfolders automatically become albums in the in-game Music app.

- **Custom 3D Prefabs (`DDS_PrefabLoader`):**
  Extract the optional `DDS-PrefabLoader-CustomPrefabs` release zip, or drop your own `.fbx`, `.obj`, or `.blend` models (with textures) into:
  ```text
  BepInEx/plugins/DDS_PrefabLoader/CustomPrefabs/
  ```

---

## Configuration

After running the game once with the mods installed, BepInEx generates config files in `BepInEx/config/` (`com.dds.*.cfg`). You can edit hotkeys, XP multipliers, daily event chances, extra auction counts, texture size limits, and more.

---

## Building from Source

### Prerequisites
- [.NET SDK](https://dotnet.microsoft.com/download) (capable of building `netstandard2.1` / C# 11)
- A local installation of **Dumpster Diving Simulator** (for Unity & `Assembly-CSharp` references)

### Build
```powershell
dotnet build DDS_Mods.sln -c Release
```

If your game is installed outside the default Steam path (`C:\Program Files (x86)\Steam\steamapps\common\Dumpster Diving Simulator`), pass `DDSGameDir`:
```powershell
dotnet build DDS_Mods.sln -c Release -p:DDSGameDir="D:\SteamLibrary\steamapps\common\Dumpster Diving Simulator"
```

Compiled DLLs are written to each project's `bin/Release/` folder.

---

## Credits

- Bundled release archives include [BepInEx 5](https://github.com/BepInEx/BepInEx) (`5.4.23.6`, LGPL-2.1) for plug-and-play installation.
