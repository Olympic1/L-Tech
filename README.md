# L-Tech Scientific Industries Continued
**This is a continuation of [L-Tech Scientific Industries](https://forum.kerbalspaceprogram.com/topic/49319-ltech/).**

L-Tech Scientific Industries adds new ways to generate science in Kerbal Space Program's career and science modes, and experiments with new kinds of devices.

[![][shield:ksp]][site:ksp]
[![][shield:ckan]][thread:ckan]
[![][shield:mit]][file:license]

[![][logo:ltech]][thread:ltech]

### Parts
* **L-Tech Skylab**: an orbital laboratory where a crew of scientists runs long experiments (micro gravity, model rockets, habitation, flames, crystal growth, plant growth and a long stay that take days and run next to the others, fluid physics, chemistry, a lab centrifuge and microbe cultures that record the radiation they receive). Open it from the part menu; experiments use ClipBoards, Model Rockets, Seeds, Reagents, Cultures or LiquidFuel, often with ElectricCharge, over time, also while the vessel is out of physics range.
* **Kerb-I External Camera** (film) and **I-C External Camera** (digital): look through the camera and take pictures for science. The science comes from what is in the picture (a celestial body, a landscape or an anomaly) and how good the picture is. The Kerb-I has lenses to choose in the editor, color or black and white film, and film magazines to reload on EVA; the I-C zooms, has filters and can transmit its pictures.
* **Peeper-5 Telescope** and **Kubble Space Telescope**: cameras with a very long zoom, for pictures of planets and moons from afar. They work in space, or on a planet or moon without atmosphere, and keep a targeted planet or moon in view. The small Peeper-5 reaches the moons around you, the Kubble (1.25 m, with solar panels and a lens cover) the other planets.
* **NUK-0 Radiation Sensor**: radiation scans around the solar system.
* **Radio-Spyatron**: extend the antenna and listen to radio waves, the radio traffic around you, or (radio astronomy) a targeted planet or moon. Farther sources take longer, loud ones (the Sun, planets with a strong magnetic field) less, and listening uses ElectricCharge. Behind a moon, out of sight of Kerbin, radio astronomy gives a result of its own.
* **Handy Radio Receiver**: listens to radio waves too, and searches for signals that lead you to nearby anomalies.
* **Science Container** and **S-125 Sample Return Bin**: store your results.
* **Resource tanks** (inline and radial) for ClipBoards, Model Rockets, Seeds, Reagents and Cultures.

In career mode L-Tech offers contracts for pictures: a portrait of a planet or moon, the source of a mysterious signal, or a vessel in orbit. There are also contracts for experiments in the Skylab and for radiation measurements. Four stories (The Signal, The Claim, The Cup Holder and The Company Car) each follow a mystery in six contracts, with a search area on the map for the anomalies.

The small parts fit in the stock inventory. The settings (toolbar button) and Skylab windows are stock KSP dialogs, and the mod is fully localizable.

### Creators
* [ludsoe](https://forum.kerbalspaceprogram.com/profile/6624-ludsoe/) (Code)
* [Dungchunker](https://forum.kerbalspaceprogram.com/profile/67255-dungchunker/) (Models)
* [Olympic1](https://forum.kerbalspaceprogram.com/profile/79730-olympic1/) (Skylab interior)

Thanks to SuicidalInsanity for the Skylab, science container and sample return bin, Angel-125 for the resource tanks, CobaltWolf for several science parts, and hubbazoot (Ordan Industries) and NovaSilisko for the telescopes.

### Maintainers
* [Olympic1](https://forum.kerbalspaceprogram.com/profile/79730-olympic1/)
* [linuxgurugamer](https://forum.kerbalspaceprogram.com/profile/129964-linuxgurugamer/) (0.5.x)

### Requirements
* KSP 1.12.x
* [Module Manager](https://forum.kerbalspaceprogram.com/topic/50533-mm/)

### Supported Mods (optional)
* [Alternate Resource Panel](https://forum.kerbalspaceprogram.com/topic/54876-arp/): resource icons
* [Connected Living Space](https://forum.kerbalspaceprogram.com/topic/109972-cls/): the Skylab is passable
* [FreeIVA](https://github.com/FirstPersonKSP/FreeIva): walk around in the Skylab, climb its ladder and go through its hatches
* [HullCam VDS](https://forum.kerbalspaceprogram.com/topic/145633-vds/) and [RasterPropMonitor](https://forum.kerbalspaceprogram.com/topic/190737-rpm/): camera views
* [Kerbal Construction Time](https://forum.kerbalspaceprogram.com/topic/182877-kct/): experiments run faster with more research points (see the L-Tech difficulty settings)
* [Kerbal Inventory System](https://forum.kerbalspaceprogram.com/topic/149848-kis/)
* [Kerbalism](https://forum.kerbalspaceprogram.com/topic/201171-kerbalism/): the radiation sensor and the microbe cultures use its radiation, and its radiation belts decide the belt contracts and how loud a planet is for the radios
* [Modular Fuel Tanks](https://forum.kerbalspaceprogram.com/topic/58235-mft/) / [Real Fuels](https://forum.kerbalspaceprogram.com/topic/58236-rf/): the L-Tech resources in their tanks
* Planet packs ([Kopernicus](https://forum.kerbalspaceprogram.com/topic/200143-kopernicus/)): radiation for their planets, moons and stars; a pack can set its own values with a patch
* [ResearchBodies](https://github.com/JPLRepo/ResearchBodies): the telescopes discover hidden planets and moons, and contracts do not give them away
* [ReStock](https://forum.kerbalspaceprogram.com/topic/182679-restock/): the science container and sample bin keep their texture
* [TweakScale](https://forum.kerbalspaceprogram.com/topic/223692-tweakscale/): science container and sample bin

### Downloads
* [GitHub][release:github]
* [SpaceDock][release:spacedock]
* [CKAN][thread:ckan]

### Building
`build.ps1` builds the plugin against your KSP install (`-KSPDIR` or the `KSPDIR` environment variable). Use `-Deploy` to copy the mod into that install and `-Package` to make a release zip in `Releases/`.

### License
This work is licensed under the MIT License.



[site:ksp]: https://kerbalspaceprogram.com/
[thread:ckan]: https://forum.kerbalspaceprogram.com/topic/197082-ckan/
[file:license]: https://github.com/Olympic1/L-Tech/blob/master/LICENSE.txt

[shield:ksp]: https://img.shields.io/badge/KSP-v1.12.x-green.svg
[shield:ckan]: https://img.shields.io/badge/CKAN-Indexed-brightgreen.svg
[shield:mit]: https://img.shields.io/badge/License-MIT-blue.svg

[logo:ltech]: https://github.com/Olympic1/L-Tech/blob/master/GameData/LTech/Flags/LTechScience.png
[thread:ltech]: https://forum.kerbalspaceprogram.com/topic/195666-ltech/

[release:github]: https://github.com/Olympic1/L-Tech/releases/latest
[release:spacedock]: https://spacedock.info/mod/227
