# Christmas Tree Designer

Design a Christmas tree in 3D: the tree, its ornaments, lights, garlands and topper, what lies under it and the place it
stands in. Godot 4.7 (C#). Everything is procedural: there are no models, textures or other assets.

![Classic](Previews/classic.png)

## Quick start

1. **Download**: open the [latest release](../../releases/latest) and click the file that ends in `windows.zip` (under *Assets*).
2. **Unpack**: right-click the downloaded file and choose **Extract All…**. Do not start the program from inside the zip: it needs the
   files next to it.
3. **Start**: open the new folder and double-click **christmas-tree-designer**.

There is nothing to install. The first time, Windows may say that it protected your PC, because it does not know the program: click
**More info**, then **Run anyway**.

**It does not start, or closes at once?** Double-click **Start in compatibility mode** in the same folder instead, and always start it that
way from then on. Windows may warn about it in the same way.

New to it? **Help** at the top has a tutorial with the first steps, and short lessons that show on your own tree what the options do. In a
hurry? Click **Surprise me** until you like one, then **Photo**. Your tree is still there the next time.

<details>
<summary>It still does not start, or nothing happens</summary>

- Check that you extracted the whole zip, with the `data_…` folder next to the program.
- Give it half a minute the first time, on an old computer even longer.
- On an old computer: update the graphics driver, then try both ways again.
- On Linux: take the file that ends in `linux.zip` (x86_64) and make `christmas-tree-designer` and `start-in-compatibility-mode.sh`
  executable if necessary (`chmod +x`).

The compatibility mode draws with OpenGL instead of Vulkan. That works on older computers and with older drivers, but some materials look
a little simpler and the background cannot be blurred.

</details>

To run it from its source, see [Building](#building).

## What can be designed

| Section | Options |
| --- | --- |
| Tree | Fir, spruce, pine, tinsel, paper or wooden slats; height, width, fullness, layers, density, droop, irregularity, needles; colours, snow of any colour, sparkle |
| Ornaments | Up to 12 sets of 12 kinds (balls, teardrops, icicles, stars, hearts, snowflakes, bells, candy canes, pinecones, bows, gifts, gingerbread men), each with count, size, palette, finish, pattern and placement (even, random, spiral, rows, clusters; height range; depth). Or **hang by hand** |
| Lights | Up to 12 strings of 6 kinds of bulbs, with palette, brightness, path (spiral, vertical, zigzag, scattered) and effect (twinkle, blink, chase, fade, wave, sparkle, candlelight). They really light the tree and the room |
| Garlands | Tinsel, beads, ribbon, popcorn, paper chain or stars, wound around or in swags |
| Topper | Star, Moravian star, snowflake, angel, bow or spire, with an inner glow |
| Base | Stand, tree skirt, up to 40 gifts, a toy train |
| Scene | Living room with a fireplace, winter forest or studio; room light, snowfall, glow, exposure, background blur, turntable |

The interface speaks German, English, Spanish, French, Italian, Dutch, Polish, Brazilian Portuguese, Japanese and Simplified
Chinese. It starts in the language of the computer (English if it is none of these); the globe in the toolbar changes it.

**Photo** opens a mode for pictures: the shape and size of the picture, the camera (lens, tilt, position), effects (filters, exposure,
colours, glow, blur, dark corners) and a transparent background, for using only the tree somewhere else. It shows the picture as it will be.

**Export a 3D model** writes the tree with everything on it as a GLB file (glTF 2.0) in metres and with all its colours, for Blender, game
engines and 3D viewers. There are three levels of detail, and the stand and the gifts can be left out. Effects of the lights and the
place around the tree are not in it.

**Presets** has 15 finished trees and a bare one to start from, **Surprise me** makes up a new one. Any design can be undone,
saved, or copied as text (`Ctrl+C`) and pasted by someone else (`Ctrl+V`).

## Keys

| | |
| --- | --- |
| Drag, wheel, right drag | Turn, zoom, look higher or lower |
| Double-click an option's name, click its number | Reset it, type a value |
| `R` | Surprise me |
| `Ctrl+Z` / `Ctrl+Y`, `Ctrl+S` / `Ctrl+O` | Undo / redo, save / open |
| `Ctrl+E` | Export a 3D model |
| `Tab`, `H` | Open or close the panel, show only the tree |
| `L`, `Space`, `Home` | Lights out, turn by itself, back to the front |
| `P`, `Shift+P` | Prepare a picture, save one of the current view at once |
| `F11`, `F1` | Full screen, help |

Designs are kept in `user://designs/` (on Windows under `%APPDATA%\Godot\app_userdata\Christmas Tree Designer\`), as JSON
with a small picture; the design you were working on is there again at the next start. Pictures go to `Christmas trees` in the user's Pictures folder, 3D models to the folder of the same name in Documents. If the picture is choppy, lower the quality
in the toolbar.

## Picture quality

There are four levels: ultra low, low, medium and high. By default the program chooses one of them itself, from the graphics chip and the
number of pixels of the screen. If the picture is choppy in the first half minute nevertheless, it goes down a level and remembers
that. A level chosen in the toolbar stays; then only a hint says that a lower one would be faster.

Milliseconds per frame on the integrated graphics of an Intel Core Ultra 7 265K, 1366 × 768:

| | Ultra low | Low | Medium | High |
| --- | --- | --- | --- | --- |
| Classic | 6 | 15 | 30 | 58 |
| Winter forest | 7 | 16 | 34 | 58 |

## Code

```
Scripts/
  Core/       TreeDesign (the design: plain data, saved as JSON), Options (attributes describing each option), TreeShape
              (branches, twigs, surface, places to hang things), Stage (rebuilds the parts whose section changed),
              MeshKit, OrbitCamera, Quality (the four levels, and ShaderKit), AutoQuality (chooses one), SpeedWatch, Rng, Main, SessionWindow
  Tree/ Ornaments/ Lights/ Scenery/   the parts of the stage, each made from the design and the TreeShape
  App/        Session (undo, redo), DesignFiles, Presets, RandomDesign, Photographer, PhotoOptions, PhotoView, Texts (languages), command line, SelfTest
  Model/      the 3D model: ModelBuilder turns the stage into plain triangles and pictures (it repeats what the shaders do, in C#),
              Glb writes the file
  UI/         the interface; Inspector builds the rows of options from the attributes,
              Tour shows beginners the first steps and explains the options (the texts and what they show: Lessons)
Shaders/
Languages/    the translations, one JSON file for each language
Previews/     the pictures of the presets, rendered by the program itself
```

A new option is a property with an `[Option]` attribute in `TreeDesign.cs`: the panel, saving, undo and range checks
follow from it. A new preset is an entry in `Presets.cs`.

At the lowest quality the shaders are compiled with `LITE` defined: what is inside `#ifdef LITE` is a cheaper version of the same look. For
that, load shaders with `ShaderKit`, not with `GD.Load`.

## Languages

The code holds the texts in English, as `T("Save")`, or `F("Saved {0}", name)` with values; labels and tooltips of options, names of
enum values, presets and palettes are translated without that. `Languages/<code>.json` translates them by their English text:

```
"Save": "Speichern",
"Star|TopperType": "Stern"        only where the word is used in this context; goes before "Star"
```

To correct a word, change it there. After adding a text to the code, add it to every file: until then it shows in English and the
self-tests name it. They also find texts that never went through `T()`, and those that do not fit their place on the screen.
`--texts=list.txt` writes a list of all texts with their contexts. A new language is a line in `Texts.Languages` and its file.
Translate with the full, natural names: those too long for one line are divided between their words (`Skin.InLines`), and
`--test=room` tells what still does not fit.
Saved designs are the same in every language; only the name of a design stays as it was given. Messages on the command line are in English.

## Building

The project needs [Godot 4.7.1 .NET](https://godotengine.org/download) and the .NET 9 SDK. Open `project.godot` in the Godot editor
to run it, or export it with the *Windows Desktop* and *Linux* presets.

Every push to `master` that changes the program builds both versions and publishes them as a GitHub release, see
[release.yml](.github/workflows/release.yml). It does not run the self-tests, so run them before pushing. The version number is the one in [ChristmasTree.csproj](ChristmasTree.csproj).

## Running and testing

Godot console executable below: `C:\Program Files\Godot_v4.7.1-stable_mono_win64\Godot_v4.7.1-stable_mono_win64_console.exe`.

```
dotnet build
"<console exe>" --headless --path . --import          once, and after adding a shader or script
"<console exe>" --path .                              the program
"<console exe>" --headless --path . -- --test         self-tests, exit code 0 or 1
                                                      (--test=room: only the parts with "room" in their names, --test=-room: the others;
                                                      --language=de: of those about languages, only German)
```

Runs that open a window by themselves go through the launcher, which keeps them on the second monitor without taking the
focus or the mouse:

```
python tools/run_in_background.py "<console exe>" --path . -- --preset=classic --screenshot=out.png
python tools/run_in_background.py "<console exe>" --path . -- --preset=classic --photo=out.png --with=Transparent=true,Look=Warm
python tools/run_in_background.py "<console exe>" --path . -- --previews       renders Previews/ (--previews=classic: one)
```

`--model=out.glb --with=Detail=Light` exports a 3D model and needs no window (`--headless`). A change to a shader in `Shaders/` that alters
colours or shapes belongs into `Scripts/Model/` too, unless it is only in the `LITE` version.

`--speed` measures every quality level with some presets (`--speed=classic,gingerbread`: with these) and says which one is chosen
automatically; add `--disable-vsync` before the `--`, and `--gpu-index 1` for another graphics chip.

Other arguments: `--design=file.json`, `--random=seed`, `--camera=yaw,pitch,zoom,target`, `--time=seconds`, `--ui`,
`--tab=Lights`, `--dialog=presets`, `--tour=hang`, `--tour=ornaments --step=3`, `--quality=ultralow` (or `automatic`), `--language=ja`, `--size=1280x720`, `--window=offscreen`; all are listed in
`Scripts/Core/Main.cs`.

## License

Christmas Tree Designer is released under the MIT license, see [License.txt](License.txt). The builds also contain the Godot Engine and
the .NET runtime; their licenses are in the `Third-party notices.txt` that comes with each build.
