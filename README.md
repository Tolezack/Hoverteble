# Hoverteble

A Terraria 1.4.4 content mod for tModLoader, focused on challenging progression, original bosses, enemy encounters, equipment and events.

## Development

- Terraria: 1.4.4
- Mod loader: tModLoader
- Language: C#
- Project namespace: `Hoverteble`

## Asset workflow

Gameplay code and asset registration are kept separate where practical. Add your art, sound effects and music under the matching content folder:

```text
Content/
  Bosses/<BossName>/
    Textures/
    Sounds/
    Music/
  NPCs/
  Items/
  Weapons/
  Projectiles/
  Tiles/
  Biomes/
  Sounds/
  Music/
```

Use descriptive, stable file names. The code will reference assets by their paths relative to the mod's content root. Placeholder assets are not required for systems that do not yet register a texture or sound.

## Current foundation

- Mod entry point and metadata.
- Server-side configuration for encounter difficulty.
- World-persistent boss defeat tracking, synchronized to clients.
- A global NPC hook that applies the configured enemy damage multiplier.
- The Voidborne: a summonable two-phase boss using the Eye of Cthulhu placeholder sprite, with five first-phase attacks and four second-phase attacks.
- GitHub Actions workflow that installs tModLoader 1.4.4 and packages `Hoverteble.tmod` on every push to `main`.

## Build

### Automatic build

Every push to `main` starts the **Build Hoverteble** workflow. Open the repository's **Actions** tab, select the latest successful run, and download the `Hoverteble-tmod` artifact. It contains `Hoverteble.tmod`.

### Manual build

Open the repository as a tModLoader mod source folder, or place it in the tModLoader `ModSources` directory and build it from the in-game Mod Sources menu.