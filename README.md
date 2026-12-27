# LyricRide

Lyrics mod for [Beat For Speed](https://store.steampowered.com/app/4430260/Beat_For_Speed/). Works with Spotify in Live Audio mode. The lyrics show up over the road and match the colour of the notes.

Tested on game version 1.0.2.

## Install

1. Get BepInEx 6 (Unity IL2CPP, Windows x64) from [builds.bepinex.dev](https://builds.bepinex.dev/projects/bepinex_be), build 788 or newer.
2. Extract it next to `beatforspeed.exe`.
3. Download `LyricRide.zip` from [Releases](https://github.com/SleepyE5/LyricRide/releases) and extract it to the same place.
4. Start the game. First launch takes a few minutes.

## Keys

- `Ctrl+L` lyrics on/off
- `Ctrl+K` change style
- `Ctrl+J` change colours
- `Ctrl+O` change placement (in the world, in front of everything, flat on screen)
- `Ctrl+Left/Right` adjust timing by 100 ms

Everything else is in `BepInEx/config/sleepye5.lyricride.cfg`. You can edit it while the game is running.

## Notes

- If the timing is off, use `Ctrl+Left/Right`. Bluetooth headphones need a different offset to wired ones.
- Lyrics come from Unison, LastWave and lrclib. Only the title, artist and song length get sent. Set `SearchOnline = false` to turn it off.
- Some songs only have timing per line, so the whole line lights up at once.
- Non-English lyrics are skipped unless you set `EnglishOnly = false`.
- You can add your own lyrics as `Artist - Title.lrc` in `BepInEx/plugins/LyricRide/lyrics`.

## Building

Run the game once with BepInEx installed, then:

    dotnet build -c Release -p:GameDir="path to the game"

## Credits

Lyrics from [Unison](https://unison.betterlyrics.org), [LastWave](https://clashgram.org) (AMLL TTML DB) and [lrclib](https://lrclib.net). The font is a renamed subset of [Inter](https://github.com/rsms/inter) (OFL).

MIT licensed, the font has its own licence in `assets`.
