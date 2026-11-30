using Godot;

/// <summary>Shows a tier as that many copies of its record skin.</summary>
internal sealed partial class RecordTierRow : HBoxContainer {
	private const int MaxTier = 6;
	private readonly TextureRect[] records = new TextureRect[MaxTier];

	public RecordTierRow(int discSize) {
		MouseFilter = MouseFilterEnum.Ignore;
		Alignment = AlignmentMode.Center;
		AddThemeConstantOverride("separation", 3);
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://UI/PlayerMenu/instinct_record.gdshader") };
		for (int i = 0; i < records.Length; i++) {
			records[i] = new TextureRect {
				CustomMinimumSize = new Vector2(discSize, discSize), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
				Material = material, TextureFilter = TextureFilterEnum.LinearWithMipmaps, Visible = false
			};
			AddChild(records[i]);
		}
	}

	public void SetTier(int tier) {
		tier = Mathf.Clamp(tier, 0, MaxTier);
		var skin = tier == 0 ? null : GD.Load<Texture2D>($"res://Art/Player Menu/{tier}.png");
		for (int i = 0; i < records.Length; i++) {
			records[i].Visible = i < tier;
			records[i].Texture = i < tier ? skin : null;
		}
	}
}
