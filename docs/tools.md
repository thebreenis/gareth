# Tools

The tools build everything a server needs from your own copy of the game, start it, and put the game on a phone. They
don't change your originals. [Getting started](getting-started.md) shows the commands in the order you need them.

In a clone of the repository, run them with `./gareth <command>`, or `.\gareth <command>` on Windows. In a release, the
program is named `gareth-tools`.

| Command | |
| --- | --- |
| [`backup`](#backup) | Copies the game off the phone connected to this computer, and checks the copy |
| [`start`](#start) | Builds the server's data if needed, and starts the server |
| [`patch`](#patch) | Makes a copy of the game that connects to your server |
| [`deploy`](#deploy) | Installs it on the phone connected to this computer |
| [`dump`](#dump), [`restore`](#restore) | Back up the players to a file, and put them back |
| [Account export and import](account-transfer.md) | Move one player's save between Gareth servers through the dashboard |
| [`verify`](#verify) | Checks your APK and device data backup |
| [`keygen`](#keygen), [`prepare`](#prepare) | The parts of `start` that make the key and the data, for running them on their own |

Run them in the folder that has `compose.yaml`, because every path is relative to it. In a clone that is the
repository's folder, and git ignores `data/` and `.env`:

| Folder | What goes there |
| --- | --- |
| `data/originals/` | Your APK and device data backup. Copies or symbolic links both work |
| `data/server/keys/` | The private key the server signs its responses with |
| `data/server/master/` | The game's master data tables, as JSON |
| `data/server/cdn/` | The asset bundles the server hosts in place of the game's CDN |
| `data/server/assetpacks/` | The asset packs inside the APK, which the CDN also serves |
| `data/client/` | The key you sign the client with, and the patched APK |
| `backups/` | The players `dump` saves |
| `.env` | What `start` remembers, and the [settings Docker uses](configuration.md) |

## The originals

The tools recognise both files by what is in them, so they can have any name.

**Gareth is built for, and only tested with, version 1.13.1 and its own data.** You can try other files: the tools warn
you and carry on. They may stop with an error, or finish and make a server or a game that doesn't work, and that is not
something Gareth supports.

**The APK** is the Google Play release for arm64-v8a, unchanged. Another one must have a name that ends in `.apk`:

| Version | SHA-256 |
| --- | --- |
| 1.13.1 (7542) | `30be8f83251c99dd7ec6aded634ae1f30c2a2dc2faae6b9ec2f33b7ee627f108` |

**The device data backup** is a zip with the game's `UnityCache/Shared` folder, from a device that has the game's last
update in English. The folder can be at any depth, and other files are ignored, so a zip of the whole
`Android/data/com.square_enix.android_googleplay.EchoesofManaww` folder works too. A backup
from another version or in another language can be tried as well, and so can one with files missing or damaged, which
are left out. If yours also has the game's private
storage (`data/data/...`), it holds that device's original account and key, so don't share it.

## `backup`

Copies the installed game off a phone with USB debugging turned on, using adb, and checks the copy as `verify` does. It
only reads from the phone, which does not need to be rooted. It saves:

- `echoes-of-mana.apk`. A game that was installed in parts gets a file for each part, which the other commands don't
  support;
- `device-data.zip`, with the game's whole `Android/data` folder.

It stops without copying anything when the folder already has files, and deletes what it copied when it can't finish. It
exits with code 1 when the copy is not the complete original game, but keeps the files. That happens when the phone has
a game that Gareth patched.

The game's private data, with the original account's identity and settings, is not in the backup. Only a rooted phone can
copy it, and rooting usually erases the phone. See
[What can't be backed up](getting-started.md#what-cant-be-backed-up).

| Option | Default | |
| --- | --- | --- |
| `--output` | `data/originals` | The folder to save the backup in. It must be empty or new |
| `--device` | the connected phone | Its serial number from `adb devices`, when several are connected |
| `--adb` | `adb` | The adb program, if it is not on your path |

## `start`

Makes the server's key if there is none, builds its data if that was not done before, saves the settings in `.env`, and
starts the server, the dashboard and the database with Docker. In a clone it builds the Docker images from the source.
In a release it downloads them. Then it waits for the server to answer, and warns you if the address for phones does
not.

The first time, it also makes a password for the database, and adds it to a database from an older version of Gareth.

With an `https://` address, it runs a proxy that answers on ports 80 and 443 and gets a certificate for the address's
name, and the server's own port only answers on this computer.
[Hosting on a domain](getting-started.md#hosting-on-a-domain) explains what that needs. Going back to an `http://`
address stops the proxy.

It remembers the address, the APK, the port and the proxy, so `start` without options starts the same server again. Name an APK or
a backup again to rebuild the data. Lines you add to `.env` yourself are kept.

A newer version of Gareth can need master data tables, or columns of a table, that an older one did not build. `start`
records the tables and columns it built in `data/server/master/layouts.txt`. When they differ from what this version
needs, it reads the tables from your APK again and leaves the rest of the data as it is. It needs the APK for this, but
not the device data backup.

| Option | Default | |
| --- | --- | --- |
| `--address` | the last one | The address phones reach the server at: `http://` or `https://`, a host and an optional port, no path. At most 34 characters. Needed the first time. An `https://` address takes no port unless you add `--own-proxy` |
| `--apk` | the last one, or the one in `data/originals` | Your APK |
| `--device-data` | the one in `data/originals` | Your device data backup |
| `--port` | the port in an `http://` address, or else the last one, or 8900 | The port the server uses on this computer. Set it when a router or proxy passes another port on to it |
| `--own-proxy` | the last choice, or no | Your own proxy or tunnel answers the address and passes requests to this computer's port, keeping their `Host` header and path, so Gareth runs no proxy. `--own-proxy false` goes back to Gareth's. For a proxy on another machine, see [configuration](configuration.md) |
| `--game-date` | the date the server keeps | The date the game shows, such as `2022-05-22`, to play an event of that time again. See [old events](#old-events) |
| `--settings` | `.env` | The settings file. `compose.yaml` and `data` must be in the same folder |

### Old events

The game's events ran on fixed dates in 2022 and 2023, so on today's date none of them is open. The server can show the
game an older date. It rounds the date to a whole number of weeks back from today, so the weekday and the daily and
weekly resets stay right. The game's clock then moves on normally from there.

There are two ways to set it. Both work while the server runs, and the server keeps the date when it restarts.

- On the dashboard's **Game date** page. Choose a date and press **Set date**, or press **Open** next to an event to
  show the game a date in its first week. **Back to today** goes back to the real date. An event shorter than a week
  can only be opened on the weekdays it covers.
- With `start`, which prints the date the game will show:

```sh
./gareth start --game-date 2022-05-22
```

This shows the first ranked event, *Bravers Arise I* (open from 20 May 2022 until 31 May 2022). Its rank rewards arrive
in the gift box once its results are out, so set a date after it ends, such as `2022-06-05`, to see them.
`--game-date today` goes back to the real date.

Players who are in the game when the date changes are sent to the title screen at their next step, and come back on the
new date. A battle that has already begun finishes first, on the date it began.

Everything the server stores keeps the real time, so the date can be changed back and forth. The date applies to every
player on the server.

## `deploy`

Installs the patched APK on a phone with USB debugging turned on, using adb. A game from an earlier `deploy` is updated
and keeps its data.

If the phone has the game from somewhere else, such as Google Play, Android refuses yours. `deploy` then stops and
changes nothing. **`--replace` uninstalls that game first, which deletes its assets and progress from the phone**, so
make a complete [`backup`](#backup) first. `--replace` does not check that you have one.

When the server's address is `http://127.0.0.1`, for playing over USB, it also connects that port on the phone to the
server. That lasts until you unplug the phone.

| Option | Default | |
| --- | --- | --- |
| `--apk` | the one in `data/client` next to the settings file | The patched APK |
| `--device` | the connected phone | Its serial number from `adb devices`, when several are connected |
| `--adb` | `adb` | The adb program, if it is not on your path |
| `--replace` | | Uninstall the game that is on the phone first |
| `--settings` | `.env` | The settings file, which has the server's address |

## `dump`

Saves every player in the running server's database to one compressed file, without stopping the server. By default
the file is in `backups/`, named for the time, such as `backups/gareth-20261222-164727.archive.gz`. Copy it to another
computer: it is the only way back if this one fails.

| Option | Default | |
| --- | --- | --- |
| `--output` | `backups/gareth-<time>.archive.gz` | Where to save the file |
| `--settings` | `.env` | The settings file |

## `restore`

Replaces every player in the running server's database with the ones in a file `dump` made. It first saves the players
it replaces, as `backups/gareth-before-restore-<time>.archive.gz`, then stops the server, restores the file, and starts
the server again. Without `--yes`, it only says what it would do.

```sh
./gareth restore backups/gareth-20261222-164727.archive.gz --yes
```

| Option | Default | |
| --- | --- | --- |
| `--yes` | no | Replace the players. Without it, `restore` changes nothing |
| `--settings` | `.env` | The settings file |

## `verify`

Checks that your APK is the one Gareth is built for and that the backup has every asset the game needs. An asset is
damaged when its length is not the length its own header gives. It exits with code 1 when anything differs, even if you
can still try `prepare` and `patch`.

| Option | Default | |
| --- | --- | --- |
| `--originals` | `data/originals` | The folder with your APK and device data backup |

## `keygen`

Makes the key the server signs its responses with. It keeps an existing key unless you pass `--force`. Every client you patch carries the public half of
this key, so a new key means patching every client again.

| Option | Default | |
| --- | --- | --- |
| `--output` | `data/server/keys/response-signing.pem` | Where to write the key |
| `--force` | | Replace an existing key |

## `prepare`

Builds the server's data from your originals. It needs about 7 GB:

- `data/server/assetpacks/`: the APK's 408 asset packs.
- `data/server/master/`: the master data tables Gareth reads, decrypted with the password in your APK, as JSON.
- `data/server/cdn/`: the 9,984 asset bundles in the device data backup, under the names the client downloads
  them by, and the last asset catalog the game's own CDN served, which lists them. English is
  the only language it has text and images for.

Run it again to repair the folder: it writes the asset packs and tables again, and copies only the CDN files
that are missing or have the wrong size. At the end it prints the value `Game:CatalogHash` must have. `start` sets it for
you. Otherwise, put it in `.env` as `GARETH_CATALOG_HASH`.

| Option | Default | |
| --- | --- | --- |
| `--originals` | `data/originals` | Where to find the APK and the device data backup. Use `--apk` and `--device-data` to name the files instead |
| `--output` | `data/server` | The server's data folder |

## `patch`

Builds the client for your server from the original APK. It points the game's server, CDN,
maintenance and GGL addresses at `--server`, swaps in the public half of your response key, turns off the
end-of-service checks and the GGL library's response signature check. For an `http://` address it also allows plain
HTTP, which Android otherwise refuses; an `https://` address needs no change there. It also
changes Unity's `buildDate`: Unity keeps an extracted copy of the addresses and only extracts it again when
that date changes, so without it a phone that updates from an earlier build would keep the old address.
It then signs the APK, checks that it differs from the original only where a patch says it should, and writes
`data/client/com.square_enix.android_googleplay.EchoesofManaww_1.13.1-7542_gareth.apk`. It needs no Java or
Android SDK.

It stops if the code or an address it should change is not where it expects, because a client changed in the wrong
place would only crash. That is what usually happens with another version of the game.

| Option | Default | |
| --- | --- | --- |
| `--server` | the address given to `start` | The address players reach your server at: `http://` or `https://`, a host and an optional port, no path. At most 34 characters, the length of the shortest address it replaces. At 33 or fewer, `patch` adds the player's region to the game's address, so daily rewards change at 4 am in that region |
| `--apk` | the one given to `start`, or the one in `--originals` | Your original APK |
| `--originals` | `data/originals` next to the settings file | The folder to look for the APK in |
| `--response-key` | `keys/response-signing.pem` in the server's data folder | The server's key, from `start` or `keygen`. It must be RSA-1024 |
| `--signing-key` | `data/client/apk-signing.pem` next to the settings file | The key the APK is signed with. Made the first time if it is missing |
| `--output` | `data/client/<original name>_gareth.apk` next to the settings file | Where to write the patched APK |
| `--settings` | `.env` | The settings file, which has what `start` remembers |

Keep `data/client/apk-signing.pem` safe. Android only installs an update signed with the same key, so if you
lose it or change it, every player has to uninstall the game, losing its local data, before they can install
your next build. For the same reason players must uninstall the Google Play release before installing yours
the first time. Getting the APK to your players is up to you.
