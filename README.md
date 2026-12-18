# Debra MIDI Player — MIDI player for Final Fantasy XIV, Where Winds Meet and Neverness to Everness

**Debra MIDI Player** is a free Windows app that plays `.mid` / `.midi` files on the in-game instruments of **Final Fantasy XIV** (bard performance), **Where Winds Meet** and **Neverness to Everness**. It comes with an online catalogue of more than 1,100 ready-to-play songs arranged by Debra.

### [⬇ Download the latest version](../../releases/latest)

Download `DebraMidiPlayer-x.y.z-portable.zip`, extract the whole folder and run `DebraMidiPlayer.exe`. Nothing to install, and from version 2.0 on the app updates itself.

<img width="520" height="348" alt="Debra MIDI Player main window" src="https://github.com/user-attachments/assets/60829a48-54e5-487a-94b2-6188835eb328" />

## Supported games

| Game | What Debra does |
|------|-----------------|
| **Final Fantasy XIV** | Plays MIDI in Performance mode. With the [Hypnotoad plugin](https://github.com/GiR-Zippo/Hypnotoad-Plugin) it opens the right instrument by itself and sends notes directly. |
| **Where Winds Meet** (燕云十六声) | Plays MIDI on the 36-key instrument, with QWERTY, QWERTZ and AZERTY layouts. |
| **Neverness to Everness** | Piano and guitar profiles. |

## Features

- **Song catalogue**: more than 1,100 songs sorted by style (anime, games, Final Fantasy, pop, rock, classical, wuxia…), one click to play. No account and nothing to configure.
- **Your own library**: import MIDI files and folders, build playlists, keep favorites, browse the community songs of bardmusicplayer.com.
- **Faithful playback**: smart transpose into the playable range, per-song octave and track mixer, chord handling tuned for each game.
- **Automatic FFXIV instruments**: the instrument named in the MIDI track (Harp, Piano, Lute, electric guitars…) is equipped when you press Play.
- **Global hotkeys**: play / pause, stop, previous, next and octave shift from inside the game.
- **Practice mode**: learn songs on screen with a built-in piano sound; USB and Bluetooth MIDI keyboards are supported.
- **Self-updating**: Debra checks for a new release at startup and installs it in one click.
- **10 languages**: English, French, Spanish, Portuguese, German, Italian, Japanese, Chinese, Arabic and Vietnamese.

## How to use

1. Start your game and open its instrument / performance mode.
2. Start Debra and pick your game in the app.
3. Choose a song from the **Catalogue** or your **Library** and press **Play**.

Keys not reaching the game? Debra asks for administrator rights at launch because most games ignore input from non-elevated apps. Wrong notes? Check that the key layout in Debra matches the one in the game.

## Songs

The catalogue lives in its own repository: [Debra-Midi-Catalogue](https://github.com/delkimo-svg/Debra-Midi-Catalogue). All arrangements are made by Debra for in-game instruments.

## Community and support

- Discord: [Debra's Workshop](https://discord.gg/uVyXZ3QFpd)
- Support the project: [Ko-fi](https://ko-fi.com/debramusic)

## Build from source

Requires the .NET 8 SDK on Windows.

```
dotnet build src/WhereWindsMeetMidiPlayer/WhereWindsMeetMidiPlayer.csproj -c Release
```

## License

MIT, see [LICENSE](LICENSE). Use at your own risk and respect each game's terms of service.
