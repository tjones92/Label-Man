using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>STAFF · LEGAL: the open folders, what's being paid off, and the paper on other people's songs
/// (Systems/PlayerDesk.Legal.cs, PlayerDesk.LegalSongs.cs).</summary>
public partial class PlayerDeskPanel {
	private void OpenLegal() {
		staffView = StaffView.Legal;
		GoToTab(StaffTab, PageStaff);
		RestoreScroll(0);
	}

	private static string MatterStageText(LegalMatter m) => m.Stage switch {
		MatterStage.Letter => m.Denied ? "You've told them no" : "Their letter",
		MatterStage.SecondLetter => m.Denied ? "You've told them no" : "Their second letter",
		MatterStage.Filed => m.HearingDay > 0 ? $"Heard {LocalSceneRoomService.Date(m.HearingDay).ToHeadlineString()}" : "SUIT FILED",
		_ => m.Outcome switch {
			MatterOutcome.Paid => "Paid", MatterOutcome.Settled => "Settled", MatterOutcome.Dropped => "Dropped", MatterOutcome.Won => "Won",
			MatterOutcome.Lost => "Lost", MatterOutcome.Default => "Lost by default", _ => "Withdrawn"
		}
	};

	private void DrawLegal(PlayerDesk desk) {
		DrawCreditors(desk);
		DrawTaxes(desk);
		DrawMobVisits(desk);
		DrawLifecycleEvents(desk);
		DrawBans(desk);
		Heading("OPEN FOLDERS");
		var open = desk.OpenMatters.ToList();
		if (open.Count == 0) Body("Nobody is asking you for anything.");
		foreach (var m in open) {
			var folder = m;
			string when = m.HearingDay > 0 ? "" : $" · answer by {LocalSceneRoomService.Date(m.DeadlineDay).ToHeadlineString()}";
			var button = Btn($"{m.Other} · {PlayerDesk.RulesFor(m.Kind).Title}\n{MatterStageText(m)}{when}{(m.Demand > 0f && !m.Yours ? $" · ${m.Demand:N2}" : "")}");
			button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			button.Alignment = HorizontalAlignment.Left;
			button.Pressed += () => OpenFolder(desk, folder.Number);
			content.AddChild(button);
		}
		DrawLegalDebts(desk);
		DrawYourSuits(desk);
		DrawTradeSuits(desk);
		DrawBooks(desk);
		DrawSongPaper(desk);
		DrawCounsel(desk);
		if (desk.Legal.Schemes.Count > 0) {
			Heading("OFF THE RECORD", "What was done, and who knows.");
			foreach (var scheme in desk.Legal.Schemes.OrderByDescending(s => s.Day).Take(12))
				Body($"{LocalSceneRoomService.Date(scheme.Day).ToShortString()} · {scheme.What}{(scheme.Amount > 0f ? $" ${scheme.Amount:N2}." : "")}\nWho knows: {string.Join(", ", scheme.Knew.Prepend("you"))}{(scheme.Loose != null ? $". {scheme.Loose} doesn't work here any more" : "")}.");
		}
		var closed = desk.ClosedMatters.Take(12).ToList();
		if (closed.Count == 0) return;
		Heading("CLOSED FOLDERS");
		foreach (var m in closed)
			Body($"{LocalSceneRoomService.Date(m.ClosedDay).ToShortString()} · {m.Other} · {PlayerDesk.RulesFor(m.Kind).Title} · {MatterStageText(m)}{(m.Paid > 0f ? $" · ${m.Paid:N2}" : "")}\n{m.Cause}");
	}

	private void DrawLegalDebts(PlayerDesk desk) {
		if (desk.Legal.Debts.Count == 0) return;
		Heading("PAYING OFF", "Each payment goes out on its day if the money is there.");
		foreach (var debt in desk.Legal.Debts) {
			int number = debt.Matter;
			Body($"{desk.LegalDebtText(debt)}{(debt.Missed > 0 ? $" · {Plural.Of(debt.Missed, "payment")} missed" : "")}\n{debt.What}{(debt.StopsRecordId != null && debt.PaidSoFar <= 0f ? $". “{desk.TitleForRecord(debt.StopsRecordId)}” stays stopped until the first payment." : "")}");
			Do(desk, $"PAY ${Math.Min(debt.Remaining, debt.Instalment):N2} NOW", () => (desk.PayLegalDebt(number, false, out string m), m));
			if (desk.SwapText(debt) is { } swap) Do(desk, $"{swap} INSTEAD", () => (desk.TakeSwap(number, out string m), m));
			if (debt.Remaining > debt.Instalment) Do(desk, $"PAY IT OFF · ${debt.Remaining:N2}", () => (desk.PayLegalDebt(number, true, out string m), m));
		}
	}

	/// <summary>Suits you could bring.</summary>
	private void DrawYourSuits(PlayerDesk desk) {
		var gone = desk.WalkOutsToSue.ToList();
		if (gone.Count == 0) return;
		Heading("THEY WALKED OUT");
		foreach (var w in gone) {
			string id = w.ArtistId;
			Body($"{w.Act} went to {w.Rival} on {LocalSceneRoomService.Date(w.Day).ToHeadlineString()} with {Plural.Of(w.WeeksLeft, "week")} left. {desk.SuitPrimer(w)}");
			OfficeButton(desk, $"SUE {w.Rival.ToUpperInvariant()} · ${PlayerDesk.SuitFilingFee:F0} (1h)", () => Act(() => { bool ok = desk.SueWalkOut(id, out string m); Say(m, ok); return ok; }));
		}
	}

	/// <summary>Only there once the Fixer has thought of it: this quarter's statements, before they go out.</summary>
	private void DrawBooks(PlayerDesk desk) {
		var reads = desk.ShadeReads().ToList();
		var shaded = desk.Label.roster.Where(a => a != null && desk.ShadedFrom(a.artistId) > 0f).ToList();
		if (reads.Count == 0 && shaded.Count == 0) return;
		Heading("STATEMENTS NOT YET SENT");
		foreach (var read in reads) {
			var r = read;
			Body($"{r.Act} · Q{r.Quarter % 4 + 1} {r.Quarter / 4} · ${r.Owed:N2}");
			OfficeButton(desk, "THE FIXER HAS AN IDEA", () => OpenScheme(desk, desk.ShadeOffer(r), () => (desk.ShadeStatement(r.Quarter, r.ArtistId, out string m), m)));
		}
		foreach (var act in shaded) {
			string id = act.artistId;
			Body($"{act.stageName}'s statements are ${desk.ShadedFrom(id):N2} low.");
			Do(desk, "PUT IT RIGHT ON THE NEXT ONE (20m)", () => (desk.MakeStatementGood(id, out string m), m));
		}
	}

	private static string LicenceState(LicensedSide side) => side.Licence switch {
		null => "No licence on file",
		{ Kind: LicenceKind.Asked } l => $"Written for; answer about {LocalSceneRoomService.Date(l.AnswerDay).ToHeadlineString()}",
		{ Kind: LicenceKind.Refused } => "They said no. No licence on file",
		{ Kind: LicenceKind.Notice } => "Notice served · 2¢ on every copy pressed",
		{ Kind: LicenceKind.Settled } => "Licensed since you settled · 2¢ a copy sold",
		var l => $"Licensed · {(l.Rate < PlayerDesk.StatutoryRate ? "1½¢" : "2¢")} on copies made and sold"
	};

	private void DrawSongPaper(PlayerDesk desk) {
		Heading("OTHER PEOPLE'S SONGS", "A song you didn't publish belongs to somebody.");
		var sides = desk.PressableSingles().SelectMany(p => desk.OutsideSides(p.RecordId)).GroupBy(s => s.SongId).Select(g => g.First())
			.OrderBy(s => s.Licensed).ThenBy(s => s.Title, StringComparer.Ordinal).ToList();
		if (sides.Count == 0) Body("None of your singles use one.");
		foreach (var side in sides) {
			Body($"“{side.Title}”{(side.BSide ? $" · back of “{desk.TitleForRecord(side.RecordId)}”" : "")} · {side.Publisher}\n{LicenceState(side)}.");
			if (side.Licensed) continue;
			string id = side.RecordId;
			OfficeButton(desk, $"THE PAPER FOR “{side.Title.ToUpperInvariant()}”", () => OpenLicenceSheet(desk, id));
		}
	}

	/// <summary>On the plant's order form: whose songs are on the disc, and whether there's paper for them.</summary>
	private void DrawPressLicences(PlayerDesk desk, string recordId) {
		var sides = desk.OutsideSides(recordId);
		if (sides.Count == 0) return;
		foreach (var side in sides) Body($"“{side.Title}” ({(side.BSide ? "B" : "A")}) · {side.Publisher}. {LicenceState(side)}.");
		if (sides.All(s => s.Licensed)) return;
		OfficeButton(desk, "THE SONG PAPER", () => OpenLicenceSheet(desk, recordId));
	}

	private void OpenLicenceSheet(PlayerDesk desk, string recordId) {
		var sides = desk.OutsideSides(recordId).Where(s => !s.Licensed).ToList();
		if (sides.Count == 0) return;
		var sheet = PaperModal.Open(this, "THE SONG PAPER", 700);
		int copies = desk.StockFor(recordId)?.TotalPressed ?? 0;
		foreach (var side in sides) {
			string song = side.SongId, name = sides.Count > 1 ? $" · {side.Title.ToUpperInvariant()}" : "";
			sheet.AddText($"“{side.Title}” is the property of {side.Publisher}. {LicenceState(side)}." + (copies > 0 ? $" {copies:N0} copies are already pressed." : ""));
			if (desk.LicenceBlock(side) is { } block && side.Licence?.Kind != LicenceKind.Asked) { sheet.AddText(block); continue; }
			if (side.Licence?.Kind != LicenceKind.Asked) {
				sheet.AddButton($"WRITE FOR A LICENCE AT 2¢ ({PlayerDesk.LicenceLetterMinutes}m){name}", () => ActSay(() => (desk.AskForLicence(recordId, song, false, out string m), m)), PaperModal.ButtonKind.Primary);
				sheet.AddButton($"ASK FOR 1½¢ ({PlayerDesk.LicenceLetterMinutes}m){name}", () => ActSay(() => (desk.AskForLicence(recordId, song, true, out string m), m)));
			}
			if (desk.SkipOffer(side) is { } skip) sheet.AddButton($"THE FIXER HAS AN IDEA{name}", () => OpenScheme(desk, skip, () => (desk.SkipLicence(recordId, song, out string m), m)));
			sheet.AddButton($"SERVE THE STATUTORY NOTICE ({PlayerDesk.NoticeMinutes}m){name}", () => ActSay(() => (desk.ServeNotice(recordId, song, out string m), m)));
		}
		sheet.AddText("A licence is paid on copies made and sold, and comes by mail in a week or so. A notice needs nobody's leave and counts from today, but it's paid on every copy pressed.");
		sheet.AddKey(Key.L, "LEAVE IT", null);
	}

	private void ActSay(Func<(bool, string)> act) => Act(() => {
		var (ok, message) = act();
		Say(message, ok);
		return ok;
	});

	/// <summary>The folder: their letter, what the books show, the money, and what you can do about it.</summary>
	private void OpenFolder(PlayerDesk desk, int number) {
		if (desk.Matter(number) is not { } m) return;
		var rules = PlayerDesk.RulesFor(m.Kind);
		var sheet = PaperModal.Open(this, $"FOLDER {m.Number} · {m.Other.ToUpperInvariant()}", 760);
		if (!string.IsNullOrEmpty(m.Claim)) sheet.AddText($"“{m.Claim}”");
		sheet.AddText($"WHAT THE BOOKS SHOW\n{m.Cause}");
		if (m.Log.Count > 1) sheet.AddText(string.Join("\n", m.Log.Skip(1).TakeLast(4)));
		foreach (var reading in desk.MatterReadings(m)) sheet.AddText($"{reading.Who.ToUpperInvariant()}\n“{reading.Text}”");
		string money = m.Yours || m.Demand <= 0f ? "" : $"They want ${m.Demand:N2}. ";
		sheet.AddText(m.Stage == MatterStage.Closed ? MatterStageText(m) + "." : money + (m.HearingDay > 0 ? $"It's heard on {LocalSceneRoomService.Date(m.HearingDay).ToHeadlineString()}."
			: m.Denied ? $"You should know by {LocalSceneRoomService.Date(m.DeadlineDay).ToHeadlineString()}."
			: $"Answer by {LocalSceneRoomService.Date(m.DeadlineDay).ToHeadlineString()}." + (m.Stage == MatterStage.Filed ? " No answer loses it." : "")));
		if (m.Stage != MatterStage.Closed) {
			if (!desk.AtOfficeDesk) sheet.AddText("You'd have to answer it from your own desk.");
			else FolderAnswers(desk, m, sheet);
		}
		sheet.AddKey(Key.L, m.Stage == MatterStage.Closed ? "CLOSE THE FOLDER" : "LEAVE IT IN THE BASKET", null);
	}

	/// <summary>The Fixer's idea and the Suit's answer, side by side, before you decide.</summary>
	private void OpenScheme(PlayerDesk desk, SchemeOffer offer, Func<(bool, string)> act) {
		if (offer == null) return;
		var sheet = PaperModal.Open(this, "OFF THE RECORD", 640);
		sheet.AddText($"THE FIXER\n“{offer.Fixer}”");
		if (offer.Suit != null) sheet.AddText($"THE SUIT\n“{offer.Suit}”");
		Answer(sheet, Key.D, offer.Title, act, PaperModal.ButtonKind.Danger);
		sheet.AddKey(Key.L, "LEAVE IT ALONE", null);
	}

	private void FolderAnswers(PlayerDesk desk, LegalMatter m, PaperModal sheet) {
		int number = m.Number;
		if (desk.ReviewBlock(m) == null) Answer(sheet, Key.R, $"HAVE AN ATTORNEY READ IT · ${desk.ReviewFee(m.LetterItem):F0} (45m)", () => (desk.HaveMatterRead(number, out string s), s));
		if (desk.CounselBlock(m) == null) Answer(sheet, Key.C, $"PUT AN ATTORNEY ON IT · ${PlayerDesk.CounselFee(m):F0} (45m)", () => (desk.HireCounsel(number, out string s), s));
		if (desk.LoseLetterOffer(m) is { } lose) sheet.AddButton("THE FIXER HAS AN IDEA", () => OpenScheme(desk, lose, () => (desk.LoseTheLetter(number, out string s), s)));
		if (!m.Yours && m.Demand > 0f) {
			if (desk.PayBlock(m, false) == null) Answer(sheet, Key.P, $"PAY THEM ${m.Demand:N2} (10m)", () => (desk.PayMatter(number, false, out string s), s));
			else sheet.AddText(desk.PayBlock(m, false));
			if (desk.PayBlock(m, true) == null) {
				int months = desk.InstalmentsFor(m.Demand);
				Answer(sheet, Key.M, $"PAY OVER ABOUT {months} MONTHS (10m)", () => (desk.PayMatter(number, true, out string s), s));
			}
		}
		if (m.Bargained == null && !m.Yours)
			foreach (var offer in PlayerDesk.RulesFor(m.Kind).Offers) {
				if (desk.BargainBlock(m, offer) != null) continue;
				float cash = desk.OfferCash(m, offer);
				var give = offer;
				var key = sheet.AddButton($"{PlayerDesk.OfferText(offer).ToUpperInvariant()}{(desk.OfferDetail(m, offer) is { Length: > 0 } detail ? $" · {detail}" : "")}{(cash > 0f ? $" · ${cash:N2}" : "")} (20m)", () => ActSay(() => (desk.BargainMatter(number, give, out string s), s)));
				// The odds give away how good their case is, so they're only shown once somebody has read it for you.
				key.TooltipText = m.Explained || m.Counsel ? PlayerDesk.CheckSummary(desk.BargainRead(m, offer)) : "You can't tell how this will go down.";
			}
		if (desk.WordOffer(m) is { } word) sheet.AddButton("THE FIXER KNOWS SOMEBODY", () => OpenScheme(desk, word, () => (desk.HaveAWord(number, out string s), s)));
		if (desk.NeverSignedOffer(m) is { } forged) sheet.AddButton("THE FIXER HAS A PAPER", () => OpenScheme(desk, forged, () => (desk.SayItWasNeverSigned(number, out string s), s)));
		if (m.Yours && m.Bargained == null) Answer(sheet, Key.O, $"OFFER TO SETTLE FOR ${m.Demand * .5f:N0} (20m)", () => (desk.SettleYourSuit(number, out string s), s));
		if (m.Kind == MatterKind.Payola && m.Demand <= 0f) Answer(sheet, Key.G, "SIGN THE ORDER AND PROMISE TO STOP (10m)", () => (desk.SignOrder(number, out string s), s));
		if (m.Kind == MatterKind.IrsTax && desk.PayTaxesBlock() == null) Answer(sheet, Key.T, $"PAY IRS IN FULL · ${desk.TaxesTotalOwed:N2} (10m)", () => (desk.PayTaxes(out string s), s));
		if (m.Kind == MatterKind.IrsTax && desk.Taxes.OfficerPenalty >= 1f && !desk.Taxes.PenaltyContested) Answer(sheet, Key.K, $"CONTEST § 6672 (STEELE SUIT) · ${Math.Min(PlayerDesk.SteeleMinPrepay, desk.Taxes.OfficerPenalty):N2} (45m)", () => (desk.ContestTaxPenalty(out string s), s));
		if (m.Kind == MatterKind.Libel) Answer(sheet, Key.W, $"CHANGE THE WORDS · ${PlayerDesk.CleanVersionCost:F0} (1h)", () => (desk.ChangeWords(number, out string s), s));
		if (m.HearingDay == 0 && !m.Denied)
			Answer(sheet, Key.F, m.Stage == MatterStage.Filed ? "ANSWER THE SUIT AND FIGHT IT (30m)" : "TELL THEM YOU OWE NOTHING (30m)", () => (desk.FightMatter(number, out string s), s));
		if (desk.StallBlock(m) == null) Answer(sheet, Key.S, $"ASK FOR TIME · {PlayerDesk.StallDays / 7} WEEKS (10m)", () => (desk.StallMatter(number, out string s), s));
		if (desk.LiftBlock(m, true) == null) Answer(sheet, Key.B, $"PUT UP ${m.Demand:N2} TO LIFT THE ORDER (30m)", () => (desk.LiftOrder(number, true, out string s), s));
		if (desk.LiftBlock(m, false) == null) Answer(sheet, Key.J, "ASK THE JUDGE TO LIFT THE ORDER (30m)", () => (desk.LiftOrder(number, false, out string s), s));
	}
}
