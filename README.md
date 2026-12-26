# Gareth

[![Tests and coverage](https://github.com/celophi/gareth/actions/workflows/coverage.yml/badge.svg?branch=master)](https://github.com/celophi/gareth/actions/workflows/coverage.yml?query=branch%3Amaster)
[![Line coverage](https://github.com/celophi/gareth/raw/badges/line-coverage.svg)](https://github.com/celophi/gareth/actions/workflows/coverage.yml?query=branch%3Amaster)
[![Branch coverage](https://github.com/celophi/gareth/raw/badges/branch-coverage.svg)](https://github.com/celophi/gareth/actions/workflows/coverage.yml?query=branch%3Amaster)

Gareth is an open source server implementation for the mobile game *Echoes of Mana*, whose official servers have shut
down. The project is in the early stages of development and is experimental.

<p align="center">
  <img src="docs/images/banner.png" alt="Gareth: open source Echoes of Mana server project" width="100%">
</p>

**Gareth is a work in progress.** A new player can play the whole first season of the story and on into the second, with summons,
character growth, gear, missions, the tower, the abyss, old events, ranked events and friends along the way. Co-op works
with your own Photon app. Buying spirit crystals doesn't work yet. Expect rough edges.

The project includes:

- **a game server**, which answers the client and hosts the game's assets;
- **a dashboard**, which shows the server's status and traffic, the accounts and recent requests, sets the date the
  game shows, and lets an administrator edit a player's Gil, free Spirit Crystal, per-harvest trader point, and selected
  upgrade item balances;
- **command line tools**, which prepare the server's data and patch the client, using your own copy of the game.

> Gareth is a fan project. It is not affiliated with or endorsed by Square Enix or Wright Flyer Studios. It does not
> include any of the game's files, and you need your own copy of the game to use it. See
> [Legal](#legal).

**Fun fact:** Gareth is the internal name the game's developers gave *Echoes of Mana*. It shows up as a prefix throughout
the game's own code, in libraries such as `Gareth.Master.dll` and `Gareth.Sound.dll`.

## What is supported

| | Today | Planned |
| --- | --- | --- |
| **Client** | Android, version 1.13.1 (7542) | iOS |
| **Language** | English | |
| **Hosting** | Your own computer or a rented server, with Docker, on a domain of your own with HTTPS, or over plain HTTP | |

## Project status

[Status](docs/status.md) lists what's been played on a phone, and what doesn't work yet.

## Running a server

You need the game's APK and the asset files from a phone that still has the game's last update, and a computer with
Docker and about 20 GB free. **[Back up the game](docs/getting-started.md#3-back-up-the-game) first, and keep the copy
somewhere safe.** The game can't be downloaded anymore.

With the [.NET 10 SDK](https://dotnet.microsoft.com/download) and
[adb](https://developer.android.com/tools/releases/platform-tools), it's four commands:

```bash
git clone https://github.com/celophi/gareth.git
cd gareth

./gareth backup
./gareth start --address http://203.0.113.7:8900
./gareth patch
./gareth deploy
```

Each [release](https://github.com/celophi/gareth/releases) also has these commands as a program for Windows, macOS and
Linux, if you'd rather not build anything. The [getting started guide](docs/getting-started.md) walks through every
step, including playing over the internet.

## Documentation

For running a server:

- [Getting started](docs/getting-started.md): from your own copy of the game to a phone playing on your server.
- [Tools](docs/tools.md): every command and its options.
- [Configuration](docs/configuration.md): the settings, and what protects the server.
- [Notices](docs/notices.md): add, schedule, edit, and delete the game's notice-board messages.
- [Setting up co-op](docs/coop.md): the free Photon app co-op battles need.
- [Status](docs/status.md): what works and what doesn't.
- [Accuracy compared with the original game](docs/original-game-accuracy.md): which server rules are confirmed, which
  aren't, and how to report evidence.

For changing the code: [CONTRIBUTING.md](CONTRIBUTING.md), and the [design docs](docs/design/README.md) on how Gareth
works inside.

## Contributing

Help is welcome, whether that's a bug report, a fix or a missing feature. [CONTRIBUTING.md](CONTRIBUTING.md) has how to
run Gareth from source and what a pull request needs.

## Legal

**This project does not host or distribute any copyrighted content from *Echoes of Mana*.** The game, its characters,
artwork, music, text and trademarks belong to Square Enix, Wright Flyer Studios (WFS) and their other owners.

This repository, its releases and its Docker images do **not** include:

- the game's app, in its original form or patched;
- its artwork, models, audio, video, text or other assets;
- its data tables;
- anyone's account or save data.

You must provide the required files from your own legally obtained copy of the game. The tools read those files on your
own computer, and everything they build from them stays there. Don't share the results: the server's data folder and the
patched app both contain the game's copyrighted content.

Never add any of these files to an issue, a pull request or the repository. Git ignores the folders they belong in.

The project's owners do not endorse operating a server illegally. Check the laws in your jurisdiction before you run
one, and read the [warnings about opening it to the internet](docs/getting-started.md#playing-over-the-internet).

## License

Copyright (C) 2026 Christopher Harris (celophi).

Gareth is free software under the [GNU Affero General Public License, version 3](LICENSE). You can use, change and
share it under that license. If you run a changed version for other people, you must offer them its source code. It
comes with no warranty.

Some parts come from other projects: see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
