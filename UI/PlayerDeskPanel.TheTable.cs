using Godot;

/// <summary>
/// The Table (SimTools/SigningExperienceAudit.md §3.4): somebody sits across from the carbon sheet. Who it is, their ask
/// in their own words, what the Suit and the Fixer make of it, and everything said across the table since, in the same
/// transcript a call uses. Built on <see cref="PlayerDesk.BuildTableScene(ContractTalk)"/>; nothing here is saved.
/// </summary>
public partial class PlayerDeskPanel {
	private void RenderTable(TableScene scene) {
		if (scene == null) return;
		var rubric = new Label { Name = "TableSpeaker", Text = "ACROSS THE TABLE: " + scene.Speaker.ToUpperInvariant(), AutowrapMode = TextServer.AutowrapMode.WordSmart };
		rubric.AddThemeFontOverride("font", PaperTheme.SansSemiBold);
		rubric.AddThemeFontSizeOverride("font_size", 14);
		rubric.AddThemeColorOverride("font_color", Rust);
		content.AddChild(rubric);
		content.AddChild(TheSetNarration(scene.Setting));
		var call = new RolodexCall();
		call.transcript.AddRange(scene.Lines);
		call.transcript.AddRange(FirstWeekReads(PlayerDesk.Instance, FirstWeekPlace.TheTable));
		RenderTranscript(call);
	}

	private static Control ManagerSpeakerPortrait(ManagerKind kind) {
		var (asset, color) = kind switch {
			ManagerKind.Family => ("parent", "7b929d"),
			ManagerKind.ClubBooker => ("clubbooker", "b28658"),
			ManagerKind.Deejay => ("deejay", "719b94"),
			ManagerKind.Songwriter => ("songwriter", "ab826f"),
			ManagerKind.Agency => ("agencyrep", "8a9a78"),
			ManagerKind.JukeboxOperator => ("jukeboxop", "9a829a"),
			ManagerKind.PersonalManager => ("personalmanager", "bd9960"),
			ManagerKind.Hustler => ("neighborhoodhustler", "7c939e"),
			_ => (null, null)
		};
		if (asset == null) return null;
		return SpeakerPortrait("ManagerSpeakerPortrait", $"res://Art/Characters/Managers/{asset}.png", new Color(color));
	}

	private static Control SpeakerPortrait(string name, string path, Color matColor) {
		if (!ResourceLoader.Exists(path) || GD.Load<Texture2D>(path) is not { } texture) return null;

		var plate = new PanelContainer {
			Name = name, CustomMinimumSize = new Vector2(96, 126),
			SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore
		};
		plate.AddThemeStyleboxOverride("panel", new StyleBoxFlat {
			BgColor = matColor, BorderColor = new Color("584737"),
			BorderWidthLeft = 2, BorderWidthTop = 2, BorderWidthRight = 2, BorderWidthBottom = 2,
			ContentMarginLeft = 3, ContentMarginTop = 3, ContentMarginRight = 3, ContentMarginBottom = 3
		});
		plate.AddChild(new TextureRect {
			Texture = texture, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
		});
		return plate;
	}
}
