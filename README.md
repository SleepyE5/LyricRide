# LyricRide

Synced lyrics for [Beat For Speed](https://store.steampowered.com/app/4430260/Beat_For_Speed/). Put Spotify on, start Live Audio, and the words hang over the road like neon signs, light up as they're sung and pass overhead.

Early version, tested on game version 1.0.2.

## Install

1. Download the **Unity IL2CPP Windows x64** build of BepInEx 6 from [builds.bepinex.dev](https://builds.bepinex.dev/projects/bepinex_be) (build 788 or newer).
2. Extract it next to `beatforspeed.exe`.
3. Download `LyricRide.zip` from [Releases](https://github.com/SleepyE5/LyricRide/releases) and copy its `BepInEx` folder into the same place.
4. Start the game. The first launch takes a few minutes while BepInEx sets itself up.

## Keys

| Key | Does |
| --- | --- |
| Ctrl+L | Lyrics on or off |
| Ctrl+K | Switch style: Ride, Slam, Karaoke |
| Ctrl+J | Colours: Scene (matches the notes), Gold, Neon |
| Ctrl+O | Lyrics in the scene, over the road but always in front, or flat on the screen |
| Ctrl+Left / Right | Lyrics later or earlier by 100 ms |

Size, height, glow, opacity and font are in `BepInEx/config/sleepye5.lyricride.cfg`, and changes apply while the game runs.

## How it works

Windows shares what Spotify is playing, so there's no login. `media-watcher.ps1` reads the title and position, and looks for timed lyrics on [Unison](https://unison.betterlyrics.org), then [LastWave](https://clashgram.org), then [lrclib](https://lrclib.net). Only the title, artist and length are sent. Turn that off with `SearchOnline = false`.

Found lyrics are kept in `BepInEx/plugins/LyricRide/cache`. Only English lyrics are used unless you set `EnglishOnly = false`. To use your own, open the `lyrics` folder next to it and drop in a file named `Artist - Title.lrc`. Your own files always win.

Songs with word timing light up exactly as sung. The rest only have timing per line, so the whole line lights up together.

If no media player is active, the mod follows the song the game itself is playing, as long as the audio clip has a usable name.

Live Audio plays Spotify back about 10 seconds late so it can build the road. The mod reads that delay from the game's audio router and follows what you hear.

## Build

    dotnet build -c Release -p:GameDir="path to the game"

Run the game once with BepInEx first so the interop files exist.

## Credits

Word-timed lyrics from Unison and LastWave (AMLL TTML DB), line-timed lyrics from lrclib.

LyricRide Sans is a renamed subset of [Inter](https://github.com/rsms/inter), under the SIL Open Font License.

## License

MIT, see [LICENSE](LICENSE). The font keeps its own license in `assets/LyricRideSans-LICENSE.txt`.
