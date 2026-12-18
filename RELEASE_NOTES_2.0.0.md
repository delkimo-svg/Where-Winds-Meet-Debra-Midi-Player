# Debra MIDI Player 2.0.0

A new foundation: Debra now updates itself, supports a third game, and no longer depends on Discord to work. 🌸

> **Coming from 1.3.3 or earlier?** Download this version once by hand and extract it over your current folder. Older versions can no longer see new releases. From 2.0 on, updates install themselves.

## 🔄 Updates that install themselves

- Debra checks GitHub for a new version when it starts.
- Click **Update now**: it downloads the release, verifies it, replaces its files and restarts on its own. No more extracting a `.rar` by hand.
- Your settings, library, playlists and keymaps are kept.
- If the automatic install cannot finish, nothing is changed and the archive stays in the folder for a manual extract.

## ☁ Catalogue without Discord setup

- The song catalogue is now read from a public GitHub repository.
- Nothing to configure, and the download no longer ships `discord-catalogue.json`.

## 🎮 Neverness to Everness

- **NTE piano** profile: same three-row layout as Where Winds Meet.
- **NTE guitar** profile: 36 chromatic keys, E3 to D#6, one key per note.
- NTE ignores keys while its window is in the background, so Debra pauses the song when the game loses focus instead of playing into nothing.
- Experimental **Game in background** option for games that only need to be told they are active.

## 🎹 Playback

- **Octave down / up hotkeys** (F7 / F8 by default, rebindable in Settings).
- **Live shuffle**: every "next" is a fresh draw, a song cannot come back before 15 others have played, and "previous" walks back through what you actually heard.

- **First note fixed**: the very first note or chord of a song (or of a resume point) is no longer skipped.
- Changing octave or settings while a song plays no longer jumps back and replays notes.
- Octave shifts and muted tracks set before pressing Play are now applied when the song starts.
- Steadier note timing when Debra sits behind the game window on Windows 11.

## 🎻 Final Fantasy XIV instruments

- The tagged instrument now opens by itself even when another instrument is already open in the game.
- Guitar tags such as `Guitar:Clean` pick the right electric guitar; Guqin, Guzheng, Erhu and Xiao tags are recognized.
- The picker always shows **Auto — instrument** for the automatic choice, so a manual pick is easy to tell apart.

## 🧹 Fixes

- **Next** and auto-play stay in the list of the song that is playing, even while you browse another tab, search or sort.
- F7 / F8 reach the game when no song is loaded.
- Settings, playlists and history can no longer be damaged by a crash during a save.
- A damaged keymap file no longer prevents Debra from starting.
- A new unnamed playlist no longer replaces an existing "New playlist".
- Short lists shuffle in a different order each pass.

## 📁 A folder instead of a single file

- The download is now a regular folder: `DebraMidiPlayer.exe`, its DLLs and `Assets`. Keep them together.
- Updates only replace the files that changed.
