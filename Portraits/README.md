# Portrait Studio

Generates 1960s gouache portraits from a seed. Run `./Portraits/RunPortraitStudio.ps1` in PowerShell from the repository root. For a custom Godot 4.7 installation pass its console executable with `-Godot`. The launcher imports a small independent project under `tmp/portrait-studio`. You can also run `PortraitCreator.tscn` from the Label Man editor.

Pick a sample or roll a face. **Apply seed** restores the face sliders. **Cast** switches between man and woman; about a third of seeds are women. **Candid** uses a slight seeded turn and tilt. **Front** and **Turned** give consistent views. **Vintage finish** adds brush marks, board grain and a dry edge. **Save PNG** exports the displayed finish at 560 × 640 with transparency.

**Hair** (23 styles for men, 15 for women) and **Outfit** (8 and 6) default to **From seed**, which stays within the cast. Manual choices persist across faces and can cross it. Hair, brows and moustache share one pigment that grays with the age slider. Hats, bands and bows keep their own color.

## How a portrait is made

The studio does not light a 3D model. It re-mixes real gouache paintings from the project's own artist sheets, and the paint carries the light.

1. `Tools/bake_paint.py` registers thirteen painted faces, six men and seven women, to one neutral head. Each becomes a chart of light and dark, with its skin tone divided out, plus a map of how that sitter's proportions differ from the neutral head.
2. The seed picks which painting of the same sex lends the head, its outline, the eyes, nose and mouth, and how far each keeps its own proportions. Borrowed features are scaled to the width of the head they land on. Shape sliders follow a bell curve, so extreme features are rare.
3. `portrait_skin.gdshader` puts color back through ramps sampled from the same paintings, then paints on age. Two paintings of older sitters, about 65, supply what time does: brows and lids settle, lips thin, folds deepen. The baker stores the difference from the young faces, so aging changes a person without changing who they are.
4. Hair and shoulders are painted cutouts on curved shells. Clothes are stored as a ratio to their dye, so they can be re-dyed.
5. `portrait_finish.gdshader` averages the double-size capture and adds the surface texture.

Everything is placed in neutral millimeters from the eye line (UV2), shared by the baker and the shaders. The paintings are frontal, so `MAX_TURN` limits the head to 4 degrees either way. Past that the face slides across the skull like a mask.

## Adding paint

Source sheets live in `Paint/Source`, which Godot ignores. `Tools/plates.py` lists where everything sits in them.

- **A face** needs its landmarks in `FACES`, the counts raised in `portrait_space.gdshaderinc`, and its sex, tone and weights in `portrait_dna.gd`.
- **A hairstyle or outfit** needs a row in `HAIRS` or `OUTFITS`, and a matching row in `portrait_dna.gd` with its name, cast and how often it comes up.

Then run the baker, which needs Python with numpy, scipy and Pillow. Everything takes about a minute. Add `faces`, `hair` or `outfits` to bake one part. Run one bake at a time, because two can run out of memory.

```powershell
python Portraits/Tools/bake_paint.py
```

The neutral head itself is `Paint/head.res`. `Tools/bake_head.gd` cuts it from `Art/Characters/defaultmale.glb`; rerun that only if the model, its weights or the cut change.

```powershell
godot --headless --path . --script res://Portraits/Tools/bake_head.gd
```

It also saves `tmp/portrait-registration.png`, the average of each cast. Blurred eyes or lips there mean a misplaced landmark.

New charts must import with **Fix Alpha Border** off, because alpha holds data. Copy the `.import` settings of a neighboring chart. Adding a face or hairstyle changes which one existing seeds pick.

## Rendering outside the studio

Reuse one renderer in a graphical Godot scene. Supply a persistent character ID and optionally an age in years. The default age comes from the seed. The renderer coalesces rapid changes, so await each result before requesting another character in a batch. All passes draw in one frame. Copy the live finished texture to keep multiple portraits on screen.

```gdscript
var renderer := preload("res://Portraits/portrait_renderer.gd").new()
add_child(renderer)
renderer.request_character("artist/104", 28)
var portrait: Texture2D = await renderer.portrait_ready
var icon := ImageTexture.create_from_image(portrait.get_image())
```

The optional third and fourth arguments select hair and outfit. Use -1 for seeded choices, 0 for bald or undressed, and positive indices for specific styles. The fifth picks the cast: 0 for a man, 1 for a woman, -1 for the seed's choice.

## In the game

`UI/Portraits.cs` casts people: who they are, their age on today's date, and hair and clothes for their music or job. `UI/PortraitStudio.cs` paints them one at a time through `portrait_renderer.gd` and keeps the last 256 prints. `PortraitPhoto` shows up to four sitters through `portrait_print.gdshader` in one of three finishes:

- `Glossy`: black and white, for files, sleeves, Rolodex cards and anyone on the phone.
- `Color`: people in the room with the player.
- `Newsprint`: the glossy through a dot screen, for the morning paper.

A person's ID carries the face, so use the same ID everywhere that person appears. Complexion follows the background the naming lexicon gives their first name. Nothing is saved and no random stream is used. Headless runs show the backdrop only.

A new face takes about 50 ms and holds up no frame:

- `portrait_shelf.gd` loads paint files in the background. It is GDScript because the C# garbage collector can collide with refetching a resource it is letting go.
- `portrait_shrink.gdshader` scales the finish to print size in the same frame. The game reads the print back a frame later, when that no longer stalls.
- `UI/PortraitPacker.cs` packs each print as DXT5, 0.27 MB instead of 1.07. Godot's own `Image.compress` only works in the editor, not in an exported game.
- With nobody waiting, the studio paints the people the player is likely to meet (`Portraits.Likely`): the roster and its managers, shops in town, the Rolodex and the scouting pad.

`SimTools/PortraitUiChecks.tscn` checks the casting and saves contact sheets and page screenshots to `SimLogs/portraits-*.png`.

## Visual checks

Run `./Portraits/RunPortraitStudio.ps1 -GodotArguments @('--script', 'res://Portraits/portrait_checks.gd')` with a graphical display. It exits with an error if a check fails. It checks that casts never mix, that bones do not depend on age, framing for every hairstyle and outfit, that a seed repaints identically, that faces change steadily with age, and that the finish toggle works. It saves six sheets in `tmp`:

- `portrait-cast.png`: the eight sample seeds
- `portrait-crowd.png`: sixteen men and sixteen women straight from seeds
- `portrait-styles.png`: every hairstyle, front and turned
- `portrait-outfits.png`: every outfit
- `portrait-ages.png`: three men and two women at 18, 34, 50, 65 and 78
- `portrait-reference.png`: six sitters bald and styled, to lay beside the painted sheets
