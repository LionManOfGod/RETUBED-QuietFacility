# Quiet Facility

A mod for the PC VR version of [RETUBED](https://github.com/TimBuckrue/RETUBED).
Facilities stay quiet until something is after you, and the Hub stays quiet until you upset someone.

[Support LionManOfGod on Ko-fi](https://ko-fi.com/lionmanofgod) · [Download](https://github.com/LionManOfGod/RETUBED-QuietFacility/releases/latest) · [More of my RETUBED mods](https://github.com/LionManOfGod?tab=repositories&q=RETUBED)

**Unofficial mod.** It does not include the game or its assets, and it does not use the internet.

## What it changes

- **Silence while you explore** — Facility music fades out when nobody is after you.
- **Music when you are hunted** — It fades in when enemies fight you, or when nearby guards investigate you or your gunshots.
- **Intense when it counts** — An alarm, or four or more attackers, brings in the intense music.
- **A quiet Hub** — Hub music only plays while a character there shows a question mark, an alert or a fleeing icon. It fades out after they calm down.
- **Ignores false alarms** — In facilities, civilians, friendly characters and general noises do not start the music.

It uses the game's own music and your music volume.

## Turn it off

The **Quiet Facility** page of the game's options turns the mod off or on. It works right away.

## Install

1. In the RETUBED launcher, make sure BepInEx mods are turned on.
2. Download the zip from [Releases](https://github.com/LionManOfGod/RETUBED-QuietFacility/releases/latest). Do not extract it.
3. Close the game, add the zip through the launcher's mod list and press **Play**.

To remove the mod, turn it off or delete it in the mod list.

Turn on **Check for updates automatically** in the launcher to get new versions there. They come from this GitHub page.

## Good to know

- Made for game build v200599 and tested with RETUBED 0.2.21.
- The fades and enemy checks could still use more headset feedback.

## Build from source

Place this folder at `ModDev/QuietFacility` inside a RETUBED installation with
BepInEx enabled, then run `./Build.ps1` in PowerShell 7. `./Test.ps1` runs the offline checks.

## License

The code is available under the [MIT License](LICENSE).
