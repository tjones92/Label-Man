using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>What one label still owes an act that has signed elsewhere, on the records it made while it was there.</summary>
public sealed class FormerRoyaltyAccount {
	public float Rate { get; set; }
	public float Unrecouped { get; set; }
}

/// <summary>
/// One royalty account per label and act (LegalDepartmentDesign.md §9, gap 1). The act carries the account of the label it
/// is signed to in <see cref="SimulatedArtist.royaltyRate"/> and <see cref="SimulatedArtist.unrecoupedAdvance"/>. When it
/// signs elsewhere, that account stays behind with the old label, so old records go on paying the old rate against the old
/// balance and a new label's advance is never recouped from them.
///
/// Always on where the player's label is on either side. Between two AI labels it waits on <see cref="Switch"/>: off, the
/// account follows the act as it always has.
/// </summary>
public static class RoyaltyAccounts {
	public const string Switch = "--royalty-accounts";
	private static bool configured, enabled;
	public static bool Enabled => enabled;

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		enabled = (arguments ?? Array.Empty<string>()).Contains(Switch);
		configured = true;
	}
	internal static void SetForChecks(bool value) { configured = true; enabled = value; }

	private static bool IsPlayer(string labelId) => !string.IsNullOrEmpty(labelId) && PlayerDesk.Instance?.Label?.labelId == labelId;
	private static bool Separate(string a, string b) => enabled || IsPlayer(a) || IsPlayer(b);

	/// <summary>The label whose account the act's own two fields hold. An older save has no note of it, and then it is
	/// whoever the act is signed to.</summary>
	private static string Holder(SimulatedArtist artist) =>
		string.IsNullOrEmpty(artist.royaltyAccountLabelId) ? artist.labelId : artist.royaltyAccountLabelId;

	private static bool Follows(SimulatedArtist artist, string labelId) {
		string holder = Holder(artist);
		return string.IsNullOrEmpty(holder) || string.IsNullOrEmpty(labelId) || holder == labelId || !Separate(holder, labelId);
	}

	private static FormerRoyaltyAccount Former(SimulatedArtist artist, string labelId) =>
		artist.formerRoyaltyAccounts != null && artist.formerRoyaltyAccounts.TryGetValue(labelId, out var account) ? account : null;

	/// <summary>The rate this label pays the act on records it issues.</summary>
	public static float Rate(SimulatedArtist artist, string labelId, float unknown = .05f) => artist == null ? unknown
		: Follows(artist, labelId) ? artist.royaltyRate : Former(artist, labelId)?.Rate ?? artist.royaltyRate;

	/// <summary>What the act has still to earn back with this label.</summary>
	public static float Unrecouped(SimulatedArtist artist, string labelId) => artist == null ? 0f
		: Math.Max(0f, Follows(artist, labelId) ? artist.unrecoupedAdvance : Former(artist, labelId)?.Unrecouped ?? 0f);

	/// <summary>Moves this label's balance: down as records earn, up when a sale is undone. Never below nothing.</summary>
	public static void Adjust(SimulatedArtist artist, string labelId, float change) {
		if (artist == null) return;
		if (Follows(artist, labelId)) artist.unrecoupedAdvance = Math.Max(0f, artist.unrecoupedAdvance + change);
		else if (Former(artist, labelId) is { } account) account.Unrecouped = Math.Max(0f, account.Unrecouped + change);
	}

	/// <summary>Called before a signing writes the new terms. Leaves the old label its account, and returns what the act
	/// still owes the label it is signing with from an earlier stay.</summary>
	public static float OpenAccount(SimulatedArtist artist, string labelId) {
		string holder = Holder(artist);
		float carried = 0f;
		if (holder == labelId) { if (Separate(holder, labelId)) carried = Math.Max(0f, artist.unrecoupedAdvance); }
		else if (!string.IsNullOrEmpty(holder) && Separate(holder, labelId))
			(artist.formerRoyaltyAccounts ??= new())[holder] = new() { Rate = artist.royaltyRate, Unrecouped = Math.Max(0f, artist.unrecoupedAdvance) };
		if (Former(artist, labelId) is { } old) {
			carried = old.Unrecouped;
			artist.formerRoyaltyAccounts.Remove(labelId);
			if (artist.formerRoyaltyAccounts.Count == 0) artist.formerRoyaltyAccounts = null;
		}
		artist.royaltyAccountLabelId = labelId;
		return carried;
	}

	/// <summary>Whether a release by this label counts toward the contract the act is under (gap 2). A master the player
	/// leased out was still made under the player's contract.</summary>
	public static bool CountsTowardContract(SimulatedArtist artist, string labelId, bool playerMaster = false) =>
		string.IsNullOrEmpty(labelId) || artist.labelId == labelId || playerMaster && IsPlayer(artist.labelId) || !Separate(artist.labelId, playerMaster ? PlayerDesk.Instance?.Label?.labelId : labelId);
}
