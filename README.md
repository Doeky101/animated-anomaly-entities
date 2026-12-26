# Animated Anomaly Entities (IsoRim)

![All fourteen entities together](images/00-AllEntities.png)

**[Get it on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3863674934)**

*Fourteen Anomaly entities, remodelled and animated for the 3D view of [IsoRim Waylith](https://steamcommunity.com/sharedfiles/filedetails/?id=3819577715).*

They scuttle, drag, twitch and stalk. Every entity has its own detailed model, its own way of moving and its own way of killing. Grim, not cute.

## What you get

- **Fingerspike, Toughspike, Trispike**: jerky walkers that shoot spikes and grow them back
- **Gorehulk**: raises its spines and lets them fly
- **Bulbfreak** and **Dreadmeld**: mountains of bodies, hauling themselves along
- **Sightstealer**: comes out of hiding with a scream
- **Noctol**: creeps upright, hunts on all fours, eyes shining in the dark
- **Revenant**: opens its great eye when it hypnotizes someone, and melts away when killed until only its spine is left
- **Chimera**: stalks low, roars, then charges
- **Metalhorror**: a wave of wires and blades, with a figure for each of its three stages
- **Devourer**: swells up with whoever it swallowed, still struggling inside
- **Nociosphere**: plates that work loose as its activity rises
- **Fleshmass Nucleus**: beating meat in turning cages of dark metal

All of them show their wounds and move on holding platforms and when carried.

**Loose bodies:** sightstealers, revenants, toughspikes, gorehulks and noctols go limp when they fall. The blow throws them, and they land differently every time.

## Gallery

<table>
<tr><td><img src="images/01-Fingerspike.png" alt="Fingerspike: front view, side view and what makes it special"></td><td><img src="images/02-Toughspike.png" alt="Toughspike: front view, side view and what makes it special"></td></tr>
<tr><td><img src="images/03-Trispike.png" alt="Trispike: front view, side view and what makes it special"></td><td><img src="images/04-Bulbfreak.png" alt="Bulbfreak: front view, side view and what makes it special"></td></tr>
<tr><td><img src="images/05-Dreadmeld.png" alt="Dreadmeld: front view, side view and what makes it special"></td><td><img src="images/06-FleshmassNucleus.png" alt="Fleshmass Nucleus: front view, side view and what makes it special"></td></tr>
<tr><td><img src="images/07-Gorehulk.png" alt="Gorehulk: front view, side view and what makes it special"></td><td><img src="images/08-Sightstealer.png" alt="Sightstealer: front view, side view and what makes it special"></td></tr>
<tr><td><img src="images/09-Noctol.png" alt="Noctol: front view, side view and what makes it special"></td><td><img src="images/10-Chimera.png" alt="Chimera: front view, side view and what makes it special"></td></tr>
<tr><td><img src="images/11-Devourer.png" alt="Devourer: front view, side view and what makes it special"></td><td><img src="images/12-Metalhorror.png" alt="Metalhorror: front view, side view and what makes it special"></td></tr>
<tr><td><img src="images/13-Revenant.png" alt="Revenant: front view, side view and what makes it special"></td><td><img src="images/14-Nociosphere.png" alt="Nociosphere: front view, side view and what makes it special"></td></tr>
</table>

## Settings

- Choose which entities get the new look: hold the mouse button and drag over the list to tick several at once
- Size and detail distance for each entity
- Lighter models from a distance and in crowds, to keep big fights smooth
- Loose bodies on or off

## Fighting between floors (with IsoRimZ)

With [IsoRimZ](https://steamcommunity.com/sharedfiles/filedetails/?id=3824503834) installed:

- Entities take the stairs after people on other floors
- Entities with a ranged attack can shoot at people on other floors
- The nociosphere can teleport to other floors
- Devourers can leap to other floors (off by default)

Each of these can be switched off.

## Requirements

- RimWorld 1.7 and the Anomaly DLC
- [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077)
- [IsoRim Waylith](https://steamcommunity.com/sharedfiles/filedetails/?id=3819577715)

**Recommended:** [IsoRimZ](https://steamcommunity.com/sharedfiles/filedetails/?id=3824503834), for fights between floors.

Load this mod after all of them. It can be added to or removed from a save.

## Installing by hand

Copy the folder `AnimatedAnomalyEntities` from this repository into RimWorld's `Mods` folder, then switch it on in the game after the mods above.

## What is in this repository

| Folder | Contents |
|---|---|
| `AnimatedAnomalyEntities/` | The mod as the game loads it |
| `Source/` | The C# code |
| `images/` | The pictures on this page |
| `CHANGELOG.md` | What changed in each version |
| `docs/SteamDescription.txt` | The text of the Workshop page, in Steam's own markup |

## Building

This needs the .NET 10 SDK, RimWorld 1.7, and Harmony and IsoRim Waylith from the Workshop:

```
dotnet build Source/AnimatedEntities.csproj -c Release -p:RimWorldDir="C:\Program Files (x86)\Steam\steamapps\common\RimWorld"
```

The result goes straight into `AnimatedAnomalyEntities/1.7/Assemblies`. If your Workshop folder is somewhere else, also pass `-p:IsoRimDll=...` and `-p:HarmonyDll=...`.

## Made with AI

This mod is almost entirely made by AI: the models, the textures, the animations, the code and the pictures on this page. I'm not a graphics person at all, but this way I can still bring my own vision and ideas to life. If that's not good (enough) for you, just don't use it. No hard feelings!

## Thank you

- **Peren (Lin)** for [IsoRim Waylith](https://steamcommunity.com/sharedfiles/filedetails/?id=3819577715) and [IsoRimZ](https://steamcommunity.com/sharedfiles/filedetails/?id=3824503834), and for the figure API that makes this mod possible
- **Connor (kndzio)** for the original [IsoRim](https://steamcommunity.com/sharedfiles/filedetails/?id=3819266222)
- **Maru** for [M3AT: Maru's 3D Animated Toons](https://steamcommunity.com/sharedfiles/filedetails/?id=3839520750), whose animated pawns inspired these monsters

## Licence

[MIT](LICENSE): use, change and share it as you like, as long as you keep the licence text with it.
