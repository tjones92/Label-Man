# Portrait Studio

Run `./Portraits/RunPortraitStudio.ps1` in PowerShell from the repository root. For a custom Godot 4.7 installation pass its console executable with `-Godot`. The launcher imports a small independent project under `tmp/portrait-studio`. You can also run `PortraitCreator.tscn` from the Label Man editor.

Pick a sample or roll a face. **Apply seed** restores the face sliders. **Candid** uses a seeded camera angle and tilt. **Front** and **Three-quarter** give consistent views for inspecting the model. **Vintage finish** adds overlapping brush marks, board grain and a rounded shoulder crop. **Save PNG** exports the displayed finish at 560 × 640 with transparency.

**Hair** and **Outfit** default to **From seed**. Manual choices persist across faces. The four hairstyles and two jackets use seeded paint colors. Hair, loose locks and eyebrows share one pigment that grays with the age slider. The brows use a darker shade of that pigment even when the head is bald. The current model and wardrobe cover male rock and roll portraits.

The seed also sets the head profile, nose, brows, expression and fine details. The face sliders use paired morphs where available and a reduced reverse weight for one-sided shapes. Age gradually reduces cheek and lip volume. Painted lid creases, crow’s feet, brow furrows and smile lines follow the neutral mesh coordinates stored in UV2. The skin shader blends in optional aged atlases from `Art/Characters/old_*_male/`. The skin mask stores short-range occlusion, blush and forehead-to-jaw color zones.

## Paint and lighting

The dressed view uses a 20.3° vertical field of view. The directional key stays above and to the left of the camera as the view turns. A warm bounce lifts the shadow side. The skin shader computes local relief, brush direction and gloss from neutral mesh coordinates. This preserves the same brush placement as the character turns.

A second camera renders a mask using the same transforms and blend shapes. Red protects the facial features and garment details, green marks hair, and blue marks skin for contact shading along the hairline. The finish uses the local image gradient to align the Kuwahara filter and brush marks to value contours. The source silhouette is preserved above the rounded shoulder crop.

## Rendering outside the studio

Reuse one renderer in a graphical Godot scene. Supply a persistent character ID and optionally an age in years. The default age comes from the seed. The renderer coalesces rapid changes, so await each result before requesting another character in a batch. The booth caches 24 raw captures with their feature masks. Copy the live finished texture to keep multiple portraits on screen.

```gdscript
var renderer := preload("res://Portraits/portrait_renderer.gd").new()
add_child(renderer)
renderer.request_character("artist/104", 28)
var portrait: Texture2D = await renderer.portrait_ready
var icon := ImageTexture.create_from_image(portrait.get_image())
```

The optional third and fourth arguments select hair and outfit. Use -1 for seeded choices, 0 for bald or undressed, and positive indices for specific assets. The game UI still uses its existing portraits.

## Visual checks

Run `./Portraits/RunPortraitStudio.ps1 -GodotArguments @('--script', 'res://Portraits/portrait_checks.gd')` with a graphical display. This checks wardrobe framing in both inspection views, repeats a character render and checks the finish toggle. It saves the cast in `tmp/portrait-cast.png` and a controlled age comparison in `tmp/portrait-ages.png`. Each row shows one character at 22, 50 and 76 with the pose, clothing and hairstyle held fixed. The checks also compare the brow and hair pigment, check feature mask coverage and save paired bald and styled views in `tmp/portrait-reference.png`.
