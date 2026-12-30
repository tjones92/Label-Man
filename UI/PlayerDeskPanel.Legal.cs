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
		Section("OPEN FOLDERS");
		var open = desk.OpenMatters.ToList();
		if (open.Count == 0) Line("Nobody is asking you for anything.");
		else SideBySide(2, () => { foreach (var m in open) MatterLetter(desk, m); });
		DrawLegalDebts(desk);
		DrawYourSuits(desk);
		DrawTradeSuits(desk);
		DrawBooks(desk);
		DrawSongPaper(desk);
		DrawCounsel(desk);
		if (desk.Legal.Schemes.Count > 0) {
			Section("OFF THE RECORD");
			var leaf = PaperStyleBox.Sheet(new Color("f2e9a9"), 24, 16, 5, new Color("a89a55"));
			OnPaper(leaf, () => {
				foreach (var scheme in desk.Legal.Schemes.OrderByDescending(s => s.Day).Take(12)) {
					Line($"{LocalSceneRoomService.Date(scheme.Day).ToShortString()}. {scheme.What}{(scheme.Amount > 0f ? $" ${scheme.Amount:N2}." : "")}", 18, PaperTheme.SerifItalic, CardPen);
					Line($"Who knows: {string.Join(", ", scheme.Knew.Prepend("you"))}{(scheme.Loose != null ? $". {scheme.Loose} doesn't work here any more" : "")}.", 16, PaperTheme.SerifItalic, scheme.Loose != null ? Rust : CardPen);
				}
			});
		}
		var closed = desk.ClosedMatters.Take(12).ToList();
		if (closed.Count == 0) return;
		Section("CLOSED FOLDERS");
		OnPaper(Slip("e3cc97", "8a6a34", 20, 14), () => {
			foreach (var m in closed) {
				if (content.GetChildCount() > 0) content.AddChild(LedgerRule(new Color("8a6a34", .45f)));
				var row = new HBoxContainer();
				row.AddThemeConstantOverride("separation", 14);
				content.AddChild(row);
				var written = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
				written.AddThemeConstantOverride("separation", 0);
				row.AddChild(written);
				WriteOn(written, () => {
					Line($"{m.Other}: {PlayerDesk.RulesFor(m.Kind).Title}", 16, PaperTheme.TypedBold);
					Line(m.Cause, 14);
				});
				var end = new VBoxContainer { CustomMinimumSize = new Vector2(190, 0) };
				end.AddThemeConstantOverride("separation", 0);
				row.AddChild(end);
				WriteOn(end, () => {
					Line(MatterStageText(m) + (m.Paid > 0f ? $", ${m.Paid:N2}" : ""), 15, PaperTheme.TypedBold, m.Outcome is MatterOutcome.Lost or MatterOutcome.Default ? Rust : Ink);
					Line(LocalSceneRoomService.Date(m.ClosedDay).ToHeadlineString(), 14);
				});
			}
		});
	}

	/// <summary>Whoever wants something: a letter, folded as it came, and once it's filed the blue-backed suit.</summary>
	private void MatterLetter(PlayerDesk desk, LegalMatter m) {
		bool filed = m.Stage == MatterStage.Filed;
		int number = m.Number;
		var letter = OnPaper(FoldedPaperStyle.Make(new Color(filed ? "a9bfcb" : "f3ebd3"), new Color(filed ? "4a6272" : "a08a5c")), () => {
			SlipHead($"FOLDER {m.Number}", filed ? new Color("23364f") : Heard, filed ? "Suit filed" : m.Stage == MatterStage.SecondLetter ? "Second letter" : null);
			Line(m.Other, 20, PaperTheme.Elite);
			Line(PlayerDesk.RulesFor(m.Kind).Title, 17, PaperTheme.SerifItalic);
			if (m.Demand > 0f && !m.Yours) Line($"They want ${m.Demand:N2}.", 16, PaperTheme.TypedBold);
			if (m.Denied) Line("You've told them no.", 15);
			Line(m.HearingDay > 0 ? $"Heard {LocalSceneRoomService.Date(m.HearingDay).ToHeadlineString()}."
				: $"{(m.Denied ? "You should know by" : "Answer by")} {LocalSceneRoomService.Date(m.DeadlineDay).ToHeadlineString()}.", 15, PaperTheme.TypedBold, m.HearingDay > 0 || m.Denied ? Ink : Rust);
		});
		letter.SizeFlagsVertical = SizeFlags.Fill;
		FaceButton(letter, "Folder_" + number, $"Open folder {number}.", () => OpenFolder(desk, number));
	}

	/// <summary>What's being paid by the month, a coupon apiece.</summary>
	private void DrawLegalDebts(PlayerDesk desk) {
		if (desk.Legal.Debts.Count == 0) return;
		Section("PAYING OFF", "Each payment goes out on its day if the money is there.");
		SideBySide(2, () => {
			foreach (var debt in desk.Legal.Debts) {
				int number = debt.Matter;
				OnPaper(Slip("d9e2cb", "6b7f58"), () => {
					SlipHead("PAYMENT COUPON", CardPrint, debt.Missed > 0 ? $"{debt.Missed} missed" : null);
					Line(desk.LegalDebtText(debt), 16, PaperTheme.TypedBold);
					Line(debt.What + (debt.StopsRecordId != null && debt.PaidSoFar <= 0f ? $". “{desk.TitleForRecord(debt.StopsRecordId)}” stays stopped until the first payment." : ""));
					SlipDo(desk, $"PAY ${Math.Min(debt.Remaining, debt.Instalment):N2} NOW", () => (desk.PayLegalDebt(number, false, out string m), m));
					if (desk.SwapText(debt) is { } swap) SlipDo(desk, $"{swap} INSTEAD", () => (desk.TakeSwap(number, out string m), m));
					if (debt.Remaining > debt.Instalment) SlipDo(desk, $"PAY IT OFF · ${debt.Remaining:N2}", () => (desk.PayLegalDebt(number, true, out string m), m));
				}).SizeFlagsVertical = SizeFlags.Fill;
			}
		});
	}

	/// <summary>Suits you could bring.</summary>
	private void DrawYourSuits(PlayerDesk desk) {
		var gone = desk.WalkOutsToSue.ToList();
		if (gone.Count == 0) return;
		Section("THEY WALKED OUT");
		foreach (var w in gone) {
			string id = w.ArtistId;
			OnPaper(FoldedPaperStyle.Make(new Color("91abba"), new Color("4a6272")), () => {
				Line(w.Act, 20, PaperTheme.Elite);
				Line($"Went to {w.Rival} on {LocalSceneRoomService.Date(w.Day).ToHeadlineString()} with {Plural.Of(w.WeeksLeft, "week")} left. {desk.SuitPrimer(w)}", 16);
				Do(desk, $"SUE {w.Rival.ToUpperInvariant()} · ${PlayerDesk.SuitFilingFee:F0} (1h)", () => (desk.SueWalkOut(id, out string m), m));
			});
		}
	}

	/// <summary>Only there once the Fixer has thought of it: this quarter's statements, before they go out.</summary>
	private void DrawBooks(PlayerDesk desk) {
		var reads = desk.ShadeReads().ToList();
		var shaded = desk.Label.roster.Where(a => a != null && desk.ShadedFrom(a.artistId) > 0f).ToList();
		if (reads.Count == 0 && shaded.Count == 0) return;
		Section("STATEMENTS NOT YET SENT");
		SideBySide(2, () => {
			foreach (var read in reads) {
				var r = read;
				OnPaper(Slip("f4efda"), () => {
					SlipHead($"ROYALTY STATEMENT, QUARTER {r.Quarter % 4 + 1} OF {r.Quarter / 4}", CardPrint);
					Line(r.Act, 18, PaperTheme.Elite);
					Line($"${r.Owed:N2} owed", 16, PaperTheme.TypedBold);
					SlipButton(desk, "THE FIXER HAS AN IDEA", () => OpenScheme(desk, desk.ShadeOffer(r), () => (desk.ShadeStatement(r.Quarter, r.ArtistId, out string m), m)));
				}).SizeFlagsVertical = SizeFlags.Fill;
			}
			foreach (var act in shaded) {
				string id = act.artistId;
				OnPaper(Slip("f4efda"), () => {
					Line(act.stageName, 18, PaperTheme.Elite);
					Line($"The statements are ${desk.ShadedFrom(id):N2} low.", 16);
					SlipDo(desk, "PUT IT RIGHT ON THE NEXT ONE (20m)", () => (desk.MakeStatementGood(id, out string m), m));
				}).SizeFlagsVertical = SizeFlags.Fill;
			}
		});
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
		Section("OTHER PEOPLE'S SONGS", "A song you didn't publish belongs to somebody.");
		var sides = desk.PressableSingles().SelectMany(p => desk.OutsideSides(p.RecordId)).GroupBy(s => s.SongId).Select(g => g.First())
			.OrderBy(s => s.Licensed).ThenBy(s => s.Title, StringComparer.Ordinal).ToList();
		if (sides.Count == 0) { Line("None of your singles use one."); return; }
		SideBySide(2, () => {
			foreach (var side in sides) {
				string id = side.RecordId;
				OnPaper(Slip(side.Licensed ? "dfe6d2" : "f4efda", side.Licensed ? "6b7f58" : "a08a5c"), () => {
					SlipHead("MECHANICAL LICENCE", CardPrint, side.Licensed ? null : "No licence");
					Line($"“{side.Title}”", 18, PaperTheme.Elite);
					Line(side.Publisher + (side.BSide ? $", back of “{desk.TitleForRecord(side.RecordId)}”" : ""));
					Line(LicenceState(side) + ".", 14, null, side.Licensed ? Ink : Rust);
					if (!side.Licensed) SlipButton(desk, $"THE PAPER FOR “{side.Title.ToUpperInvariant()}”", () => OpenLicenceSheet(desk, id));
				}).SizeFlagsVertical = SizeFlags.Fill;
			}
		});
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
