# ClassicUO, for shards with rules of their own

A fork of [ClassicUO](https://github.com/ClassicUO/ClassicUO), the open source Ultima Online client. It lets a shard tell the client about its own rules, art, sounds and music, where the stock client assumes the official ones. On a shard that sends nothing, it plays like the stock client.

* [Install it on Windows 11](#install-on-windows-11)
* [The original 1997 music](#the-original-music)
* [If something goes wrong](#if-something-goes-wrong)
* [What is different](#what-is-different)

# Install on Windows 11

**1. Install Ultima Online.** Download the *Classic Client* from [uo.com](https://uo.com/client-download/), install it, and open it once so that it patches. You do not need to log in. Close it when it has finished.

**2. Install this client.** Right-click the Start button, choose **Terminal**, paste this line and press Enter:

```powershell
irm https://raw.githubusercontent.com/zscheilitz/ClassicUO/main/scripts/install-windows.ps1 | iex
```

It asks for one thing, the server you play on, as `host` or `host,port`. Your shard's website will say. Everything else it does by itself:

* finds your Ultima Online folder
* installs [Git](https://git-scm.com) and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) if you do not have them (Windows will ask you to allow it)
* downloads and builds the client, which takes a few minutes the first time
* puts **ClassicUO fork** on your desktop
* fetches the [original music](#the-original-music)

**3. Play.** Double-click **ClassicUO fork** as soon as it says *Installed*. The music can finish while you play. A black log window opens beside the game; closing it closes the game.

The client goes in `ClassicUO` in your user folder. **To update it**, close the game and run the same line again: your settings are kept.

> [!TIP]
> You can [read the script](scripts/install-windows.ps1) before running it. To change servers later, edit `ip` and `port` in `ClassicUO\client\settings.json`.

<details>
<summary>Installing it by hand</summary>

With Git and the .NET 10 SDK installed, in a terminal:

```powershell
git clone --recursive https://github.com/zscheilitz/ClassicUO.git
cd ClassicUO
dotnet publish src/ClassicUO.Client -c Release -r win-x64 --self-contained false -p:PublishAot=false -o client
.\client\cuo.exe -uopath "C:\Program Files (x86)\Electronic Arts\Ultima Online Classic" -ip your.shard.com -port 2593 -force_driver 3
```

GitHub's *Download ZIP* will not do: it leaves out the libraries the client is built on.

</details>

# The original music

The game's 1997 soundtrack was MIDI, and today's official client plays newer arrangements in its place. The [Dor Lomin Digital Music Archive](https://dor-lomin.com/archive/ultima/musicarchive/uo/) has the original score, recorded from a Roland SCC-1, the kind of synthesizer it was most likely written on. This client can play those recordings instead.

**The installer above has already done this.** To do it on its own, or to finish a download that was interrupted, paste this into Terminal:

```powershell
irm https://raw.githubusercontent.com/zscheilitz/ClassicUO/main/scripts/get-music.ps1 | iex
```

It takes about eight minutes, because the archive asks programs to wait ten seconds between files. Then restart the client. You should hear *Stones* at the login screen.

<details>
<summary>Doing it by hand, or if your client is somewhere else</summary>

For a client in another folder:

```powershell
& ([scriptblock]::Create((irm https://raw.githubusercontent.com/zscheilitz/ClassicUO/main/scripts/get-music.ps1))) -Client "D:\Games\ClassicUO"
```

By hand:

1. Make a folder named `DorLomin` beside `cuo.exe`.
2. On [the archive's page](https://dor-lomin.com/archive/ultima/musicarchive/uo/), right-click each track, choose **Save link as**, and save it there. Keep the names as they are.
3. Save [Music.txt](https://raw.githubusercontent.com/zscheilitz/ClassicUO/main/music/Music.txt) beside `cuo.exe` too.

```
client\
    cuo.exe
    Music.txt         which track plays where
    DorLomin\
        britain.mp3
        cove.mp3
        ...
```

There is nothing to switch on: the client looks for `Music.txt` beside itself.

</details>

To change what plays where, edit [Music.txt](music/Music.txt); it explains itself. **To go back to the client's own music**, delete it. The recordings belong to their makers. They come from the archive's own site and are not in this repository.

# If something goes wrong

| What you see | What to do |
| --- | --- |
| *Your Ultima Online directory seems to be invalid* | Set `ultimaonlinedirectory` in `client\settings.json` to the folder with `client.exe` in it, writing each `\` twice. |
| The window freezes or never appears | Set `force_driver` in `client\settings.json` to `3` (Direct3D 11). The installer does this for you. If it is `3` already, try `1` (OpenGL). |
| It cannot connect | Check `ip` and `port` in `client\settings.json`. |
| No music | In the game, check that music is on in **Options**, under **Sound**. Then look in the log window: it names any track in `Music.txt` that it cannot find (`deliberately-silent` is meant to be missing). |
| The installer stops at Git or .NET | Close Terminal, open it again and paste the line again. It carries on from there. |

# What is different

* **Rules from the shard.** Movement speeds, name length, ground clutter by season, which races, professions and skills character creation offers, and whether a player can sit on a bed.
* **A shard's own files.** Item art, ground, gumps, sounds, text and music are read from plain folders and text files, so nothing has to be patched into the official archives.
* **The pack lifts off the paperdoll** on a shard that lets you take it off.
* **Fast login.** `-shard <name>` and `-character <name>` go straight into the game.
* **Direct3D 11.** `-force_driver 3` picks it.
* **For staff:** a wider camera, notes on mobiles and a minimap that scales.

# About ClassicUO

Everything below is about the original project, whose authors wrote nearly all of this client. Please support them.

Individuals/hobbyists: support continued maintenance and development via the monthly Patreon:
<br>&nbsp;&nbsp;[![Patreon](https://raw.githubusercontent.com/wiki/ocornut/imgui/web/patreon_02.png)](http://www.patreon.com/classicuo)

Individuals/hobbyists: support continued maintenance and development via PayPal:
<br>&nbsp;&nbsp;[![PayPal](https://www.paypalobjects.com/en_US/i/btn/btn_donate_LG.gif)](https://www.paypal.com/cgi-bin/webscr?cmd=_s-xclick&hosted_button_id=9ZWJBY6MS99D8)

<a href="https://discord.gg/VdyCpjQ">
<img src="https://img.shields.io/discord/458277173208547350.svg?logo=discord"
alt="chat on Discord"></a>

[![GitHub Actions Status](https://github.com/ClassicUO/ClassicUO/workflows/Build-Test/badge.svg)](https://github.com/ClassicUO/ClassicUO/actions)
[![GitHub Actions Status](https://github.com/ClassicUO/ClassicUO/workflows/Deploy/badge.svg)](https://github.com/ClassicUO/ClassicUO/actions)

## Introduction
ClassicUO is an open source implementation of the Ultima Online Classic Client. This client is intended to emulate all standard client versions and is primarily tested against Ultima Online free shards.

The client is currently under heavy development but is functional. The code is based on the [FNA-XNA](https://fna-xna.github.io/) framework. C# is chosen because there is a large community of developers working on Ultima Online server emulators in C#, because FNA-XNA exists and seems reasonably suitable for creating this type of game.

![screenshot_2020-07-06_12-29-02](https://user-images.githubusercontent.com/20810422/208747312-04f6782f-3dc8-4951-b0a0-73d2305bbfca.png)


ClassicUO is natively cross platform and supports:
* Browser [Chrome]
* Windows [DirectX 11, OpenGL, Vulkan]
* Linux   [OpenGL, Vulkan]
* macOS   [Metal, OpenGL, MoltenVK]

For the stock client, which runs in a browser and on Windows, Linux and macOS, visit the [ClassicUO website](https://www.classicuo.eu/).

## How to generate a release build
```
git clone --recursive https://github.com/zscheilitz/ClassicUO.git
cd ClassicUO/scripts
bash build-naot.sh
```
Binaries available in `bin/dist` folder
> [!WARNING] 
> To execute .sh scripts on Windows, use Git Bash which can be installed with Git itself: https://git-scm.com/download/win
> This is the ahead-of-time build, which also needs the C++ build tools of Visual Studio.

## Contribute
Everyone is welcome to contribute! The GitHub issues and project tracker are kept up to date with tasks that need work.

## Legal
The code itself has been written using the following projects as a reference:

* [OrionUO](https://github.com/hotride/orionuo)
* [Razor](https://github.com/msturgill/razor)
* [UltimaXNA](https://github.com/ZaneDubya/UltimaXNA)
* [ServUO](https://github.com/servuo/servuo)

Backend:
* [FNA](https://github.com/FNA-XNA/FNA)

This work is released under the BSD 4 license. This project does not distribute any copyrighted game assets. In order to run this client you'll need to legally obtain a copy of the Ultima Online Classic Client.
Using a custom client to connect to official UO servers is strictly forbidden. We do not assume any responsibility of the usage of this client.

Ultima Online(R) © 2024 Electronic Arts Inc. All Rights Reserved.

## Code Signing Policy
Free code signing provided by [SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

People with direct push access:
* [andreakarasho](https://github.com/andreakarasho)
