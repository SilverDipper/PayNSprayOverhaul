# Pay 'n' Spray Overhaul

A GTA IV Complete Edition mod that separates repair and paint services and adds selectable factory and custom colors, live previews, and workshop lighting.

## Download and installation

Get the released mod from [Nexus Mods](https://www.nexusmods.com/gta4/mods/1885). Requires GTA IV Complete Edition and [ScriptHookDotNet (Priler fork)](https://github.com/Priler/gta4_scripthookdotnet) with its required hooks. No game files or SDK binaries are included. The source version is 1.4. See [English installation notes](docs/INSTALL-EN.txt) or [Korean installation notes](docs/INSTALL-KO.txt).

## Build from source

On Windows, install the required hooks in your own game installation. Run PowerShell:

```powershell
.\build.ps1 -GamePath 'C:\Path\To\GTAIV'
```

The script uses the .NET Framework C# compiler and references your installed ScriptHookDotNet. It writes the x86 DLL and INI into `dist/`. Do not bundle or redistribute the game or SDK.

## Credits

The native HUD renderer and menu styling were adapted from [Brucie Autos 1.2](https://github.com/SilverDipper/BrucieAutos) by SilverDipper under CC BY-NC-SA 4.0. The layout and paint controls are tailored to Pay 'n' Spray.

Aru, HazardX, Priler and the GTA IV research community. Developed with OpenAI Codex under the mod author's direction and tested in-game by the author.

## License

Original project material is licensed under [Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International](https://creativecommons.org/licenses/by-nc-sa/4.0/). See [LICENSE](LICENSE) for the full legal text. Please credit **SilverDipper**, link to this repository, indicate changes, and share redistributed adaptations under the same or a compatible license. Commercial use, including sale or paid access to the mod or adaptations, is not granted by this license. Third-party software and game content are not relicensed; they retain their respective rights and terms.

This is an independently developed, unofficial mod. It is not endorsed by Rockstar Games.
