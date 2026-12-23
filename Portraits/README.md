# Portrait Studio

Generates 1960s gouache portraits from a seed. Run `./Portraits/RunPortraitStudio.ps1` in PowerShell from the repository root. For a custom Godot 4.7 installation pass its console executable with `-Godot`. The launcher imports a small independent project under `tmp/portrait-studio`. You can also run `PortraitCreator.tscn` from the Label Man editor.

Pick a sample or roll a face. **Apply seed** restores the face sliders. **Candid** uses a seeded turn and tilt. **Front** and **Turned** give consistent views. **Vintage finish** adds brush marks, board grain and a dry edge. **Save PNG** exports the displayed finish at 560 × 640 with transparency.

**Hair** (14 styles) and **Outfit** (6) default to **From seed**. Manual choices persist across faces. Hair, brows and moustache share one pigment that grays with the age slider. The current cast is male.

## How a portrait is made

The studio does not light a 3D model. It re-mixes real gouache paintings from the project's own artist sheets, and the paint carries the light.

1. `Tools/bake_paint.py` registers six painted bald men to one neutral head. Each becomes a chart of light and dark, with its skin tone divided out, plus a map of how that man's proportions differ from the neutral head.
2. The seed picks which painting lends the head, eyes, nose and mouth, and how far each keeps its own proportions. The sliders reshape the result.
3. `portrait_skin.gdshader` puts color back through ramps sampled from the same paintings, then paints on age: creases first, then hollows and duller skin.
4. Hair and shoulders are painted cutouts on curved shells. Clothes are stored as a ratio to their dye, so they can be re-dyed.
5. `portrait_finish.gdshader` averages the double-size capture and adds the surface texture.

Everything is placed in neutral millimeters from the eye line (UV2), shared by the baker and the shaders. The paintings are frontal, so `MAX_TURN` limits the head to 9 degrees either way. There is no paint for the side of a head.

## Adding paint

Source sheets live in `Paint/Source`, which Godot ignores. To add a face, append its landmarks to `FACES` in the baker and its chart to `FACES` in `portrait_head.gd`, then raise the plate count in `portrait_space.gdshaderinc` and the weights in `portrait_dna.gd`. A new hairstyle needs a row in `HAIRS` in the baker, plus a texture and a name in `portrait_head.gd`. Then run the baker, which needs Python with numpy, scipy and Pillow and takes about half a minute:

```powershell
python Portraits/Tools/bake_paint.py
```

New charts must import with **Fix Alpha Border** off, because alpha holds data. Copy the `.import` settings of a neighboring chart. Adding a face or hairstyle changes which one existing seeds pick.

## Rendering outside the studio

Reuse one renderer in a graphical Godot scene. Supply a persistent character ID and optionally an age in years. The default age comes from the seed. The renderer coalesces rapid changes, so await each result before requesting another character in a batch. The booth caches 24 raw captures. Copy the live finished texture to keep multiple portraits on screen.

```gdscript
var renderer := preload("res://Portraits/portrait_renderer.gd").new()
add_child(renderer)
renderer.request_character("artist/104", 28)
var portrait: Texture2D = await renderer.portrait_ready
var icon := ImageTexture.create_from_image(portrait.get_image())
```

The optional third and fourth arguments select hair and outfit. Use -1 for seeded choices, 0 for bald or undressed, and positive indices for specific styles. The game UI still uses its existing portraits.

## Visual checks

Run `./Portraits/RunPortraitStudio.ps1 -GodotArguments @('--script', 'res://Portraits/portrait_checks.gd')` with a graphical display. It exits with an error if a check fails. It checks framing for every hairstyle front and turned, that a seed repaints identically, that faces change steadily with age, and that the finish toggle works. It saves four sheets in `tmp`:

- `portrait-cast.png`: the eight sample seeds
- `portrait-styles.png`: every hairstyle, front and turned
- `portrait-ages.png`: three men at 22, 50 and 76
- `portrait-reference.png`: three men bald and styled, to lay beside the painted sheets
