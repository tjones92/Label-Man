using System;
using System.Linq;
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
		RenderTranscript(call, line => line.speaker == scene.Speaker ? AcrossTheTable(scene) : null);
	}

	/// <summary>Whoever is across the table, in color: the act's manager, or the member who talks for the act.</summary>
	private static PortraitPhoto AcrossTheTable(TableScene scene) {
		if (ArtistManager.Instance?.GetArtist(scene.ArtistId) is not { } act) return null;
		return ManagerIdentity.Today(act) is { } manager && manager.Name == scene.Speaker ? ManagerSpeakerPortrait(act, manager) : MemberSpeakerPortrait(act, scene.Speaker);
	}

	private static PortraitPhoto ManagerSpeakerPortrait(SimulatedArtist act, ManagerRead manager) {
		var backdrop = new Color(manager.Kind switch {
			ManagerKind.Family => "7b929d", ManagerKind.ClubBooker => "b28658", ManagerKind.Deejay => "719b94", ManagerKind.Songwriter => "ab826f",
			ManagerKind.Agency => "8a9a78", ManagerKind.JukeboxOperator => "9a829a", ManagerKind.PersonalManager => "bd9960", _ => "7c939e"
		});
		return SpeakerPortrait("ManagerSpeakerPortrait", Portraits.Manager(act, manager), backdrop);
	}

	/// <summary>The member of the act with this name, or null when nobody by that name is in it.</summary>
	private static PortraitPhoto MemberSpeakerPortrait(SimulatedArtist act, string name, bool inTheRoom = true) =>
		act?.members.FirstOrDefault(m => m.FullName.Trim() == name) is not { } member ? null
			: SpeakerPortrait("MemberSpeakerPortrait", Portraits.Member(act, member), Portraits.Backdrop(member.personId ?? name), inTheRoom);

	/// <summary>A portrait beside somebody's words: color when they're in the room, the glossy from the file on the phone.</summary>
	private static PortraitPhoto SpeakerPortrait(string name, PortraitSitter sitter, Color backdrop, bool inTheRoom = true) {
		var photo = new PortraitPhoto { Name = name };
		return inTheRoom ? photo.Set(sitter, SpeakerPortraitSize, PhotoFinish.Color, null, backdrop) : photo.Set(sitter, SpeakerPortraitSize, PhotoFinish.Glossy, sitter.Id);
	}

	private static readonly Vector2 SpeakerPortraitSize = new(112, 140);
}
