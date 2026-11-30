# Portrait Studio

From the repository root in PowerShell, run `./Portraits/RunPortraitStudio.ps1`. If Godot 4.7 is installed in a custom location, pass its console executable with `-Godot`. The launcher imports a small project under `tmp/portrait-studio` that runs independently of the game. You can also run `PortraitCreator.tscn` directly from the Label Man editor.

Pick a sample or roll a face. **Apply seed** restores the slider values and the face's underlying details. The booth opens at **Portrait (12°)**. **Vintage finish** applies gouache brushwork and illustration-board grain to the preview. **Save PNG** exports the underlying 560 × 640 transparent render.

Generation draws from all 106 MPFB2 face keys. The seed selects a head silhouette, a nose shape, and a bounded mix of feature details. The face sliders still drive their mapped keys with positive weights and use a matching decrease key when available. Editing a slider keeps the other seeded details. The age slider blends the exported under-eye, smile-line, and neck shapes and fades in the optional aged skin atlases from `Art/Characters/old_*_male/`. The booth caches the 24 most recently viewed combinations of seed, slider values, and camera angle.
