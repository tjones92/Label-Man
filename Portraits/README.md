# Portrait Studio

From the repository root in PowerShell, run `./Portraits/RunPortraitStudio.ps1`. If Godot 4.7 is installed in a custom location, pass its console executable with `-Godot`. The launcher imports a small project under `tmp/portrait-studio` that runs independently of the game. You can also run `PortraitCreator.tscn` directly from the Label Man editor.

Pick a sample or roll a face. **Apply seed** restores the slider values and the face's underlying details. The booth opens at **Portrait (12°)**. **Vintage finish** applies gouache brushwork and illustration-board grain to the portrait. **Save PNG** exports the displayed finish at 560 × 640 with a transparent background.

Use **Hair** and **Outfit** below the preview to try the four hairstyles and two jackets. The selections carry over when you switch faces and appear in the saved PNG. Choose **Bald** and **None** for the original portrait framing.

The seed selects a head silhouette, nose profile, brow shape, closed-mouth expression, and a bounded set of cheek, chin, ear, and temple details. The skin material samples one Blender-baked neutral-head UV map containing short-range occlusion, cheek and ear blush, and forehead-to-jaw color zones. The face sliders still drive their mapped keys with positive weights and use a matching decrease key when available. Editing a slider keeps the other seeded details. The age slider blends the exported under-eye, smile-line, and neck shapes and fades in the optional aged skin atlases from `Art/Characters/old_*_male/`. The booth caches the 24 most recently viewed combinations of seed, slider values, and camera angle.
