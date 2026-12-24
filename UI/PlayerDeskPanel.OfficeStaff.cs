using System;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
	private enum StaffView { Roster, Recruiting, Baskets, BackRoom, Field, Files, Legal, Vault, Office }
	private StaffView staffView;
	// The application form keeps its picks when the page rebuilds.
	private int recruitSchedule, recruitSource;
	// So does the promo man's briefing: changing the size of the push rebuilds it.
	private string promoManRecord, promoManTown;

	private static Label PersonnelLine(Container parent, string text, Font font, int size, Color ink) {
		var line = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart,
			SizeFlagsHorizontal = SizeFlags.ExpandFill };
		line.AddThemeFontOverride("font", font);
		line.AddThemeFontSizeOverride("font_size", size);
		line.AddThemeColorOverride("font_color", ink);
		parent.AddChild(line);
		return line;
	}

	private static VBoxContainer PersonnelCard(Container parent, OfficeApplicant person, string caption, string detail) =>
		PersonnelCard(parent, Portraits.Staff(person), person.Name, caption, detail);

	/// <summary>A photo card from the personnel file. Returns the written side, where stamps and buttons go.</summary>
	private static VBoxContainer PersonnelCard(Container parent, PortraitSitter sitter, string name, string caption, string detail, bool clipped = false) {
		var card = new PanelContainer();
		card.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(PaperTheme.PaperLight, 16, 12, 3, PaperTheme.Edge));
		var stock = new VBoxContainer();
		stock.AddThemeConstantOverride("separation", 0);
		parent.AddChild(stock);
		// Staff files carry the red edge; an application is only clipped on.
		stock.AddChild(clipped ? PaperClip() : new ColorRect { Color = new Color("b73724"), CustomMinimumSize = new Vector2(0, 6) });
		stock.AddChild(card);
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 20);
		card.AddChild(row);
		row.AddChild(new PortraitPhoto().Set(sitter, new Vector2(88, 110), PhotoFinish.Glossy, sitter.Id));
		var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddChild(info);
		PersonnelLine(info, caption, PaperTheme.SansBold, 13, PaperTheme.Oxblood);
		PersonnelLine(info, name, PaperTheme.TypedBold, 21, PaperTheme.Ink);
		info.AddChild(new HSeparator());
		PersonnelLine(info, detail, PaperTheme.Sans, 16, PaperTheme.Ink);
		return info;
	}

	private static Control PaperClip() {
		var clip = new Control { CustomMinimumSize = new Vector2(0, 12), MouseFilter = MouseFilterEnum.Ignore, ZIndex = 1 };
		clip.Draw += () => clip.DrawPolyline(new Vector2[] { new(30, 22), new(30, 3), new(44, 3), new(44, 30), new(34, 30), new(34, 9), new(40, 9), new(40, 22) },
			new Color("5d6266"), 2f, true);
		return clip;
	}

	/// <summary>A row under a card's writing for its stamp and buttons.</summary>
	private static HFlowContainer CardRow(Container info) {
		var row = new HFlowContainer();
		row.AddThemeConstantOverride("h_separation", 10);
		info.AddChild(row);
		return row;
	}

	private void PageStaff() {
		var desk = PlayerDesk.Instance;
		// Recruiting is part of the roster now; older routes to it land there.
		if (staffView == StaffView.Recruiting) staffView = StaffView.Roster;
		var row = new HBoxContainer();
		foreach (var (view, title) in new[] { (StaffView.Roster, "ON STAFF"), (StaffView.Baskets, "BASKETS"), (StaffView.BackRoom, "BACK ROOM"), (StaffView.Field, "FIELD"), (StaffView.Files, "FILES"), (StaffView.Legal, "LEGAL"), (StaffView.Vault, "VAULT"), (StaffView.Office, "OFFICE") })
			row.AddChild(FileChoice(title, staffView == view, () => OpenStaffView(view)));
		fileLinks.Show();
		fileLinks.AddChild(row);
		switch (staffView) {
			case StaffView.Office: DrawOfficePremises(desk); break;
			case StaffView.Baskets: DrawBaskets(desk); break;
			case StaffView.BackRoom: DrawOfficeBackRoom(desk); break;
			case StaffView.Field: DrawOfficeField(desk); break;
			case StaffView.Files: DrawOfficeFiles(desk); break;
			case StaffView.Legal: DrawLegal(desk); break;
			case StaffView.Vault: DrawVault(desk); break;
			default:
				var staff = HouseForm(desk.Label, "Personnel & payroll", WorkOrder.Serial("staff:" + desk.Label.labelId),
					desk.OfficeEmployee == null ? "VACANT" : null);
				// Personnel records live on buff file cards. The shipping department keeps the carbon sets.
				var card = PaperStyleBox.Sheet(new Color("f0dfb9"), 26, 18, 6, new Color("94724a"));
				card.InnerRule = new Color("9c66478c");
				card.Stack = true;
				card.Burn = .65f;
				staff.Sheet.AddThemeStyleboxOverride("panel", card);
				WithForm(staff, () => DrawStaffRoster(desk));
				break;
		}
	}

	private void OpenStaffView(StaffView view) {
		staffView = view;
		Refresh();
		RestoreScroll(0);
	}

	/// <summary>Everybody on the books, then the chairs still empty.</summary>
	private void DrawStaffRoster(PlayerDesk desk) {
		var employee = desk.OfficeEmployee;
		if (employee != null) DrawDeskCard(desk, employee);
		if (desk.OfficeFinalWagesOwed > 0) Body($"Final wages owed ${desk.OfficeFinalWagesOwed:F2}.");
		DrawDeskBusiness(desk);
		foreach (var role in Enum.GetValues<OfficeRole>())
			if (desk.OfficeCrew(role) != null) DrawCrewSlot(desk, role);
		if (desk.HasRunner) DrawRunnerCard(desk);
		// A contract books a fresh week at a time, so one man may hold several.
		foreach (var work in desk.Field.ProjectWeeks.Where(p => p.UntilDay >= desk.SceneDay).GroupBy(p => (p.RecordId, p.CityId)))
			PersonnelCard(content, Portraits.PromoMan($"{work.Key.RecordId}:{work.Key.CityId}"), "Promo man", CityLabel(work.Key.CityId).ToUpperInvariant(),
				$"Working “{desk.TitleForRecord(work.Key.RecordId)}” until {LocalSceneRoomService.Date(work.Max(p => p.UntilDay)).ToHeadlineString()}.");
		DrawEmptyChairs(desk);
	}

	private void DrawDeskCard(PlayerDesk desk, OfficeEmployment employee) {
		var person = employee.Person;
		string status = employee.Paused ? "PAYROLL ON HOLD" : desk.SceneDay < employee.StartDay ? "STARTS " + LocalSceneRoomService.Date(employee.StartDay).ToHeadlineString()
			: desk.OfficeStaffOnDuty ? "ON DUTY" : "OFF SHIFT";
		string role = desk.OfficeJobTitle(employee);
		string detail = $"{person.Trait}\n{PlayerDesk.OfficeShiftText(person.Shift)}\n{desk.OfficeCoverageToday}";
		if (!employee.Paused)
			detail += person.Shift == OfficeShift.Legacy ? "\nA new agreement is required."
				: $"\nNext payday {desk.SecretaryPayday}. " + (desk.NextOfficeCheck > 0 ? $"${desk.NextOfficeCheck:F2} due." : "Already paid.");
		if (employee.NoticeDay > 0) detail += $"\nHas given notice. The last day is {LocalSceneRoomService.Date(employee.NoticeDay - 1).ToHeadlineString()}.";
		var info = PersonnelCard(content, person, $"{role.ToUpperInvariant()}, ${employee.Guarantee:F2} A WEEK", detail);
		var actions = CardRow(info);
		actions.AddChild(new RubberStamp().Set(status, desk.OfficeStaffOnDuty ? new Color("23603d") : RubberStamp.Red, -.08f, 13));
		var fileButton = Btn("PERSONNEL FILE");
		actions.AddChild(fileButton);
		fileButton.Pressed += () => OpenPersonnelFile(desk, employee);
		DrawPromotionOffers(desk, null, ready: true);
		if (employee.Paused) { DrawOfficeRenewal(desk, employee); return; }
		if (!ExpandFile("frontdesk", $"{person.Name.Split(' ')[0]}’s desk")) return;
		if (person.Shift != OfficeShift.Legacy) DrawOfficeInstructions(desk, employee);
		if (employee.LastCheck is { } check)
			PersonnelLine(content, $"Last check ${check.Guarantee + check.Extras:F2}, for the week of {LocalSceneRoomService.Date(check.CoversFrom).ToHeadlineString()}.", PaperTheme.Typed, 15, PaperTheme.Fade);
		DrawStaffPapers(desk, employee);
		DrawPromotionOffers(desk, null, ready: false);
	}

	private void OpenPersonnelFile(PlayerDesk desk, OfficeEmployment employee) {
		var person = employee.Person;
		var file = PaperModal.Open(this, "PERSONNEL FILE");
		PersonnelCard(file.Body, person, desk.OfficeJobTitle(employee).ToUpperInvariant(), $"{person.Trait}\n{person.LastJob}. Reference: {person.Reference}");
		file.AddText(Remark(new[] { ("the switchboard", person.Switchboard), ("bookkeeping", person.Bookkeeping), ("paperwork", person.AdminSpeed),
			("back room work", person.BackroomGrit), ("keeping quiet and staying loyal", person.Loyalty) },
			score => score >= 8 ? "very good" : score >= 6 ? "sound" : score >= 4 ? "fair" : "poor"));
		file.AddText($"{PlayerDesk.OfficeShiftText(person.Shift)}, ${employee.Guarantee:F2} a week.");
		if (desk.AtHome) file.AddButton("END EMPLOYMENT", () => {
			var paper = PaperModal.Open(this, "END EMPLOYMENT");
			paper.AddText("The desk will be empty while you're out. Earned wages and overtime are due on release. Unfinished work remains in the office.");
			paper.AddButton("CONFIRM RELEASE", () => ActSay(() => (desk.DismissSecretary(out string m), m)), PaperModal.ButtonKind.Danger);
			paper.AddButton("KEEP EMPLOYEE", null);
		}, PaperModal.ButtonKind.Danger);
		file.AddButton("CLOSE FILE", null);
	}

	/// <summary>A reference in a line: the best thing and the weakest, and nothing the figures don't say.</summary>
	private static string Remark((string At, int Score)[] skills, Func<int, string> grade) {
		var best = skills.MaxBy(s => s.Score);
		var worst = skills.MinBy(s => s.Score);
		string high = grade(best.Score), low = grade(worst.Score);
		return high == low ? $"{char.ToUpperInvariant(high[0])}{high[1..]} all round."
			: $"Best at {best.At} ({high}), weakest at {worst.At} ({low}).";
	}

	/// <summary>What is waiting at the front desk today, whoever is sitting there.</summary>
	private void DrawDeskBusiness(PlayerDesk desk) {
		DrawOutsideAdvice(desk);
		if (desk.Office.Relief is { } relief)
			Body($"{relief.Name} covers No. 1 on {LocalSceneRoomService.Date(relief.Day).ToHeadlineString()}, {PlayerDesk.ClockText(relief.Start)} to {PlayerDesk.ClockText(relief.End)}. Paid ${relief.Pay:F2}.");
		else if (desk.OfficeCanBookRelief) {
			OfficeButton(desk, "BOOK FOUR HOURS OF PHONE RELIEF", () => {
				var slip = PaperModal.Open(this, "RELIEF SHIFT");
				slip.AddText("Irene Cobb can answer No. 1 and log orders or messages while your secretary works another line.");
				foreach (bool afternoon in new[] { false, true }) {
					var quote = desk.OfficeReliefQuote(afternoon);
					slip.AddText($"{LocalSceneRoomService.Date(quote.Day).ToHeadlineString()} · {PlayerDesk.ClockText(quote.Start)}–{PlayerDesk.ClockText(quote.End)} · ${quote.Pay:F2} at signing");
					slip.AddButton(afternoon ? "SIGN AFTERNOON SHIFT" : "SIGN MORNING SHIFT", () => Act(() => {
						bool ok = desk.SignOfficeRelief(afternoon, out string message);
						Say(message, ok);
						return ok;
					}));
				}
				slip.AddButton("CLOSE", null);
			});
		}
		if (desk.OfficeMailingInTray is { } mailing) {
			Body($"Signed mailing of “{desk.TitleForRecord(mailing.RecordId)}”: {mailing.Stations.Count} promo copies set aside, {mailing.MinutesLeft} minutes of work left.");
			Do(desk, "CANCEL MAILING", () => {
				desk.CancelOfficeMailing();
				return desk.OfficeMailingInTray == null ? (true, "The mailing is cancelled.") : (false, "The mailing couldn't be cancelled from here.");
			});
		}
		SecretaryMessages(desk);
		DrawOfficeProofs(desk);
	}

	private void DrawRunnerCard(PlayerDesk desk) {
		string carton = desk.RunnerCartonRemaining > 0
			? $"Carrying {desk.RunnerCartonRemaining:N0} of “{desk.TitleForRecord(desk.RunnerCartonRecordId)}”."
			: "His carton is empty. Hand him stock or he sits idle.";
		int accounts = desk.RunnerEligibleStops().Count(s => desk.IsOnRunnerRoute(s.StopId));
		PersonnelCard(content, Portraits.Runner(desk.Label.labelId), "Commission runner", "ON COMMISSION",
			$"{PlayerDesk.RunnerCommission:P0} of what he collects, no salary.\n{carton}\n{(accounts == 0 ? "No accounts on his route yet." : Plural.Of(accounts, "account") + " on his weekly route.")}");
		if (ExpandFile("runner", "His carton and route")) StaffSection(desk);
	}

	private void DrawEmptyChairs(PlayerDesk desk) {
		int cap = PlayerDesk.PremisesStaffCap(desk.OfficePremisesLevel);
		bool full = desk.OfficeStaffCount >= cap;
		if (full) Body($"This office holds {cap} on the payroll. Move somewhere larger or release somebody.");
		if (desk.OfficeEmployee == null) DrawDeskOpening(desk, full);
		DrawCrewOpenings(desk);
		if (!desk.HasRunner) {
			if (desk.RunnerUnlocked) HelpWanted("Commission runner", () => {
				Body("He takes his cut when the shop pays.");
				var hire = Btn("HIRE A COMMISSION RUNNER");
				hire.Pressed += () => Act(() => { bool ok = desk.HireRunner(out string message); Say(message, ok); return ok; });
				content.AddChild(hire);
			});
			else PersonnelLine(content, $"A commission runner will come looking after {PlayerDesk.RunnerUnlockReorders} reorders in one town, or inquiries from {PlayerDesk.RunnerUnlockCities} towns in a week.",
				PaperTheme.Typed, 15, PaperTheme.Fade);
		}
		if (desk.ReleasedRecords.Any(r => r.baseRecord != null) && desk.WorkedCities.Any() && ExpandFile("promoman", "Hire a promo man"))
			DrawPromotionSlot(desk);
	}

	/// <summary>An empty chair: a plain card with whatever fills it written inside.</summary>
	private void HelpWanted(string post, Action body) {
		var card = new PanelContainer();
		card.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(PaperTheme.PaperLight, 16, 12, 3, PaperTheme.Edge));
		content.AddChild(card);
		var inside = new VBoxContainer();
		card.AddChild(inside);
		var outer = content;
		content = inside;
		try {
			var head = new HBoxContainer();
			inside.AddChild(head);
			PersonnelLine(head, post, PaperTheme.TypedBold, 21, PaperTheme.Ink);
			head.AddChild(new RubberStamp().Set("HELP WANTED", RubberStamp.Red));
			body();
		} finally { content = outer; }
	}

	private void DrawDeskOpening(PlayerDesk desk, bool full) {
		var search = desk.OfficeRecruitment;
		if (search != null && desk.SceneDay >= search.ReadyDay) {
			Body($"Applications for the front desk close {LocalSceneRoomService.Date(search.ReadyDay + 6).ToHeadlineString()}.");
			foreach (var candidate in search.Applicants) {
				var info = PersonnelCard(content, Portraits.Staff(candidate), candidate.Name, "APPLICATION",
					$"{desk.ApplicantTitle(candidate)}. {candidate.LastJob}. {candidate.Trait}.\n{PlayerDesk.OfficeShiftText(candidate.Shift)}, ${desk.OfficeApplicantGuarantee(candidate):F2} a week.", clipped: true);
				var letter = Btn("READ APPLICATION & TERMS");
				letter.Pressed += () => ReadOfficeApplication(desk, candidate);
				CardRow(info).AddChild(letter);
			}
			return;
		}
		if (full) return;
		HelpWanted("Front desk", () => {
			Body("You’re running the front desk. While you’re out, calls ring out, nobody meets walk-ins, and promo mail and packing wait for you.");
			if (search != null) Body($"Applications are due {LocalSceneRoomService.Date(search.ReadyDay).ToHeadlineString()}.");
			else if (!desk.TypistSearchUnlocked && !desk.SecretaryUnlocked) Body("Typist after the first pressing arrives. Secretary after repeat orders from two shops.");
			else DrawRecruitingForm(desk);
		});
	}

	private void DrawRecruitingForm(PlayerDesk desk) {
		var schedule = Option();
		if (desk.TypistSearchUnlocked) schedule.AddItem("Part-time typist", 0);
		if (desk.SecretaryUnlocked) schedule.AddItem("Full-time secretary", 1);
		schedule.Selected = Math.Clamp(recruitSchedule, 0, schedule.ItemCount - 1);
		schedule.ItemSelected += index => recruitSchedule = (int)index;
		content.AddChild(schedule);
		var channels = new[] {
			(OfficeRecruitingSource.Neighborhood, "Neighborhood referral", "free"),
			(OfficeRecruitingSource.Classified, "Newspaper classified", "$15"),
			(OfficeRecruitingSource.Agency, "Secretarial agency", "$60"),
			(OfficeRecruitingSource.Trade, "Trade introduction", desk.OfficeTradeSearchUnlocked ? "$75 on signing" : "needs a known radio contact and repeat business")
		};
		var sourcePick = Option();
		foreach (var (_, title, cost) in channels) sourcePick.AddItem($"{title}, {cost}");
		sourcePick.Selected = Math.Clamp(recruitSource, 0, channels.Length - 1);
		content.AddChild(sourcePick);
		var hint = FileText("", PaperTheme.Typed, 16, Ink);
		hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		content.AddChild(hint);
		var post = Btn("PUT THE WORD OUT");
		void UpdateChannel() {
			var source = channels[sourcePick.Selected].Item1;
			hint.Text = source switch {
				OfficeRecruitingSource.Agency => "Fast typists from the business school pool. Expect higher wage requests.",
				OfficeRecruitingSource.Trade => "Experienced trade office applicants with a radio reference.",
				OfficeRecruitingSource.Classified => "Applicants from department store offices.",
				_ => "Local shop hands. No advertising fee."
			};
			hint.Text += desk.AtHome ? " Applications arrive in one week." : " Start the search from home.";
			post.Disabled = !desk.AtHome || source == OfficeRecruitingSource.Trade && !desk.OfficeTradeSearchUnlocked;
		}
		sourcePick.ItemSelected += index => { recruitSource = (int)index; UpdateChannel(); };
		UpdateChannel();
		post.Pressed += () => Act(() => {
			bool ok = desk.StartOfficeSearch(channels[sourcePick.Selected].Item1, schedule.GetSelectedId() == 0, out string message);
			Say(message, ok);
			return ok;
		});
		content.AddChild(post);
	}

	private void ReadOfficeApplication(PlayerDesk desk, OfficeApplicant candidate) {
		var paper = PaperModal.Open(this, "LETTER OF EMPLOYMENT", 715);
		var start = desk.OfficeApplicantStart(candidate);
		PersonnelCard(paper.Body, candidate, "FRONT DESK APPLICATION", $"{candidate.LastJob}\nReference: {candidate.Reference}\n{candidate.Trait}");
		PersonnelLine(paper.Body, "Duties & references", PaperTheme.SerifItalic, 20, PaperTheme.Rust);
		paper.AddText("Answer the telephone, record orders and prepare signed mailings. Refer purchases and contracts to the owner.");
		PersonnelLine(paper.Body, candidate.AdminSpeed >= 8
			? "Typing test   Caught a transposed catalog number."
			: "Typing test   Check the carbon against the original.", PaperTheme.Typed, 15, PaperTheme.Ink);
		PersonnelLine(paper.Body, candidate.ReferenceChecked
			? candidate.Switchboard >= 7 ? "Confirmed     Experienced on a two-line set." : "Confirmed     Rotary set only. Needs practice with hold."
			: "Unconfirmed   Ask about switchboard experience.", PaperTheme.Typed, 15, PaperTheme.Rust);
		paper.Body.AddChild(new HSeparator());
		PersonnelLine(paper.Body, "Terms of appointment", PaperTheme.SerifItalic, 20, PaperTheme.Rust);
		PersonnelLine(paper.Body, $"{PlayerDesk.OfficeShiftText(candidate.Shift)}   ·   Starts {LocalSceneRoomService.Date(start).ToHeadlineString()}\nWeekly pay   ${desk.OfficeApplicantGuarantee(candidate):F2}   ·   First payday {LocalSceneRoomService.Date(start + 7).ToHeadlineString()}", PaperTheme.TypedBold, 16, PaperTheme.Ink);
		PersonnelLine(paper.Body, candidate.SigningBonus > 0 ? $"Signing bonus due today   ${candidate.SigningBonus:F2}" : "Nothing due at signing", PaperTheme.SansBold, 14, PaperTheme.Oxblood);
		var sign = paper.AddButton("SIGN LETTER", () => Act(() => {
			bool ok = desk.SignOfficeEmployment(candidate.Id, out string message);
			Say(message, ok);
			if (ok) staffView = StaffView.Roster;
			return ok;
		}), PaperModal.ButtonKind.Primary);
		sign.Disabled = !desk.AtHome || desk.Label.cashReserves < desk.OfficeApplicantSigningCost(candidate);
		if (!candidate.ReferenceChecked) paper.AddButton("CALL REFERENCE (15m)", () => Act(() => {
			bool ok = desk.CheckOfficeReference(candidate.Id, out string message);
			Say(message, ok);
			return ok;
		}));
		paper.AddButton("BACK TO APPLICATIONS", null);
	}

	/// <summary>Notice is on the card; this is the authority card, the manager's appointment.</summary>
	private void DrawStaffPapers(PlayerDesk desk, OfficeEmployment employee) {
		string card = employee.Authority == null ? "Not countersigned: everything comes to you." : employee.Authority.Count == 0 ? "Everything comes to you."
			: string.Join(", ", employee.Authority.Select(PlayerDesk.AuthorityTitle)) + (employee.ExpenseLimit > 0 ? $". Up to ${employee.ExpenseLimit:F0} a week in expenses." : ".");
		Body($"Authority card: {card}");
		OfficeButton(desk, "AUTHORITY CARD", () => OpenAuthorityCard(desk), atHome: false);
		if (desk.ManagerBlock() == null)
			OfficeButton(desk, $"APPOINT OFFICE MANAGER · ${desk.ManagerPromotionWage:F2} A WEEK", () => Act(() => {
				bool ok = desk.AppointOfficeManager(out string message);
				Say(message, ok);
				return ok;
			}));
	}

	private void DrawOutsideAdvice(PlayerDesk desk) {
		var open = new[] { OfficeReviewKind.Books, OfficeReviewKind.Agreement }.Where(k => desk.ReviewBlock(k) == null).ToList();
		if (desk.ReviewOut is { } review) {
			Body($"{(review.Kind == OfficeReviewKind.Books ? "The accountant" : "The attorney")} has it. An answer by {LocalSceneRoomService.Date(review.ReadyDay).ToHeadlineString()}.");
			return;
		}
		foreach (var kind in open) {
			var wanted = kind;
			OfficeButton(desk, kind == OfficeReviewKind.Books ? $"HAVE AN ACCOUNTANT CHECK THE DEDUCTIONS · ${desk.ReviewFee(kind):F0}"
				: $"HAVE AN ATTORNEY READ THE NEW PAPER · ${desk.ReviewFee(kind):F0}", () => Act(() => {
				bool ok = desk.OrderReview(wanted, out string message);
				Say(message, ok);
				return ok;
			}));
		}
	}

	private void DrawOfficeRenewal(PlayerDesk desk, OfficeEmployment employee) {
		Body(employee.Arrears > 0 ? $"Earned wages due ${employee.Arrears:F2}." : "Sign a new schedule to resume coverage.");
		var shift = employee.Person.Shift;
		if (shift != OfficeShift.Legacy && employee.Strain < 8)
			OfficeButton(desk, "RENEW CURRENT SHIFT", () => RenewOffice(desk, shift));
		if (shift is not (OfficeShift.Morning or OfficeShift.Afternoon) || employee.Strain < 8) {
			OfficeButton(desk, "SIGN MORNING COVERAGE", () => RenewOffice(desk, OfficeShift.Morning));
			OfficeButton(desk, "SIGN AFTERNOON COVERAGE", () => RenewOffice(desk, OfficeShift.Afternoon));
		}
	}

	private void RenewOffice(PlayerDesk desk, OfficeShift shift) => Act(() => {
		bool ok = desk.ResumeOfficeEmployment(shift, out string message);
		Say(message, ok);
		return ok;
	});

	private void DrawOfficeInstructions(PlayerDesk desk, OfficeEmployment employee) {
		Heading("THIS WEEK’S PRIORITIES");
		var sheet = new PanelContainer();
		sheet.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(new Color("fff6dd"), 14, 9, 3, PaperTheme.Edge));
		content.AddChild(sheet);
		var rows = new VBoxContainer();
		sheet.AddChild(rows);
		int mail = desk.OfficeMailingInTray?.MinutesLeft ?? 0;
		var duties = desk.OfficeDuties;
		bool mailAhead = mail > 0 && duties.ToList().IndexOf(OfficeDuty.Mail) < duties.ToList().IndexOf(OfficeDuty.Phones);
		for (int i = 0; i < duties.Count; i++) {
			var duty = duties[i];
			int place = i;
			var row = new HBoxContainer();
			rows.AddChild(row);
			PersonnelLine(row, $"{i + 1}.  {PlayerDesk.DutyTitle(duty)}", PaperTheme.Typed, 16, PaperTheme.Ink).SizeFlagsVertical = SizeFlags.ShrinkCenter;
			foreach (bool up in new[] { true, false }) {
				var move = Btn(up ? "↑" : "↓");
				move.CustomMinimumSize = new Vector2(36, 30);
				move.Disabled = !desk.AtHome || (up ? place == 0 : place == duties.Count - 1);
				move.TooltipText = up ? "Move up" : "Move down";
				move.Pressed += () => Act(() => {
					bool ok = desk.MoveOfficeDuty(duty, up ? -1 : 1, out string message);
					if (!ok) Say(message, false);
					return ok;
				});
				row.AddChild(move);
			}
			// Only a duty actually at risk says so.
			string risk = duty == OfficeDuty.Phones && mailAhead ? "Orders may be lost while the mail goes first."
				: duty == OfficeDuty.Mail && mail > 0 && !mailAhead ? "This mailing may go out late." : null;
			if (risk != null) PersonnelLine(rows, risk, PaperTheme.Typed, 14, PaperTheme.Oxblood);
		}
		PersonnelLine(content, WeekSoFar(desk, employee), PaperTheme.Typed, 15, PaperTheme.Fade);
		if (desk.OfficeLunchMinute is int lunchAt) {
			PersonnelLine(content, "Lunch hour. Move it to keep the telephone covered when you're out.", PaperTheme.Typed, 15, PaperTheme.Fade);
			var hours = new HFlowContainer();
			content.AddChild(hours);
			foreach (int minute in PlayerDesk.LunchChoices) {
				var choice = FileChoice(PlayerDesk.ClockText(minute), lunchAt == minute, () => Act(() => {
					bool ok = desk.SetOfficeLunch(minute, out string message);
					Say(message, ok);
					return ok;
				}));
				choice.Disabled = !desk.AtHome;
				hours.AddChild(choice);
			}
		}
		if (employee.Strain < 6)
			OfficeButton(desk, employee.AllowExtra ? "CANCEL OVERTIME" : $"+15 H OVERTIME   ·   UP TO ${employee.Guarantee * 1.5f * 15 / desk.OfficeScheduledHours:F2}", () =>
				ChangeOfficeInstructions(desk, employee.MailingFirst, !employee.AllowExtra));
		if (desk.OfficeKeySet && !desk.OfficeStaffKnowsHold) {
			OfficeButton(desk, "PRACTICE HOLD AND LINE SELECTION · 15m", () => Act(() => {
				bool ok = desk.TrainOfficeKeySet(out string message);
				Say(message, ok);
				return ok;
			}));
		}
	}

	/// <summary>The week's hours in a sentence. Strain is only mentioned once there is some.</summary>
	private static string WeekSoFar(PlayerDesk desk, OfficeEmployment employee) {
		static string Span(int minutes) => minutes < 60 ? Plural.Of(minutes, "minute")
			: Plural.Of(minutes / 60, "hour") + (minutes % 60 > 0 ? " " + Plural.Of(minutes % 60, "minute") : "");
		string line = $"{employee.Person.Name.Split(' ')[0]} is down for {desk.OfficeScheduledHours} hours this week";
		if (employee.ProductiveMinutes > 0) line += $" and has worked {Span(employee.ProductiveMinutes)}";
		if (employee.ExtraMinutes > 0) line += $", {Span(employee.ExtraMinutes)} of it overtime";
		return line + (employee.Strain >= 6 ? ", and is worn out." : employee.Strain >= 4 ? ", and is asking for a lighter week."
			: employee.Strain > 0 ? ", and is showing a little strain." : ".");
	}

	private void ChangeOfficeInstructions(PlayerDesk desk, bool mailFirst, bool extra, bool announceSuccess = true) => Act(() => {
		bool ok = desk.SetOfficeInstructions(mailFirst, extra, out string message);
		if (!ok || announceSuccess) Say(message, ok);
		return ok;
	});

	private void DrawOfficePremises(PlayerDesk desk) {
		Heading(PlayerDesk.PremisesName(desk.OfficePremisesLevel).ToUpperInvariant());
		Body($"{DistanceModel.GetCityById(desk.Label.homeCityId)?.name ?? desk.Label.homeCityId}  ·  ${desk.OfficeRent:N0} monthly rent");
		Body($"${desk.OfficeMonthlyOverhead:F2} monthly overhead · ${desk.UnbilledOfficeTolls:F2} unbilled tolls");
		if (desk.Office.RentDeposit > 0) Body($"${desk.Office.RentDeposit:F2} refundable deposit held by the landlord.");
		content.AddChild(new LedgerTable().Set("CURRENT PREMISES", new[] { "Fixture", "Capacity" }, new[] {
			LedgerTable.Entry("Telephone", desk.OfficeLines == 1 ? "1 outside line" : $"{desk.OfficeLines} outside lines"),
			LedgerTable.Entry("Working service", PlayerDesk.ServiceNames(desk.Office.Services)),
			LedgerTable.Entry("Packing", desk.Office.Storefront ? "Back room" : "Front room")
		}));
		if (desk.Office.MoveDay is int move) {
			int to = desk.Office.MoveTo >= 2 ? desk.Office.MoveTo : 1;
			Body($"Moving to the {PlayerDesk.PremisesName(to).ToLowerInvariant()} · {PlayerDesk.OfficeAppointmentText(move)}\n${desk.PremisesMoveQuote(to):N0} due at handover · New rent ${desk.PremisesRent(to):N0} a month.");
		}
		else if (!desk.Office.Storefront) OfficeButton(desk, $"MOVE TO STOREFRONT · ${desk.StorefrontRent:N0} / MONTH", () => {
			var lease = PaperModal.Open(this, "STOREFRONT LEASE");
			lease.AddText($"Move into a street-level office with a packing room and space for a second line. Your current lease ends at handover.");
			lease.AddText($"Monthly rent changes from ${desk.OfficeRent:N0} to ${desk.StorefrontRent:N0}. Starting on the next first, monthly overhead with current phone service will be ${desk.OfficeMonthlyOverhead - desk.OfficeRent + desk.StorefrontRent:N0} before tolls.");
			lease.AddText($"${desk.StorefrontMoveQuote:N0} due at handover · ${desk.StorefrontRent:N0} refundable deposit and ${PlayerDesk.OfficeMoveCost:N0} for movers.");
			lease.AddText($"{PlayerDesk.OfficeAppointmentText(desk.EarliestOfficeMove)}. Desk closed until 2 PM on moving day. Existing number transfers.");
			lease.AddButton("SIGN LEASE", () => Act(() => {
				bool ok = desk.SignStorefrontLease(out string message);
				Say(message, ok);
				return ok;
			}), PaperModal.ButtonKind.Primary);
			lease.AddButton("CLOSE", null);
		});
		if (desk.Office.ServiceOrder is { } order)
			Body($"Ordered · {PlayerDesk.ServiceNames(order.Services)}\n{PlayerDesk.OfficeAppointmentText(order.Day)} · ${PlayerDesk.ServiceConnection(order.Services):F2} due on connection.");
		else DrawPhoneServiceOrder(desk);
		if (desk.OfficeSecondLine) {
			Do(desk, desk.Office.PlantOnSecondLine ? "GIVE THE PLANT NO. 1" : "GIVE THE PLANT NO. 2", () => {
				bool second = !desk.Office.PlantOnSecondLine;
				desk.SetOfficeLineInstructions(second, desk.Office.KeepOrderLineClear);
				return desk.Office.PlantOnSecondLine == second ? (true, $"The plant has No. {(second ? 2 : 1)}.") : (false, "The lines couldn't be changed.");
			});
			Do(desk, desk.Office.KeepOrderLineClear ? "ALLOW OUTGOING CALLS ON NO. 1" : "KEEP NO. 1 CLEAR FOR ORDERS", () => {
				bool keep = !desk.Office.KeepOrderLineClear;
				desk.SetOfficeLineInstructions(desk.Office.PlantOnSecondLine, keep);
				return desk.Office.KeepOrderLineClear == keep ? (true, keep ? "No. 1 is kept clear for orders." : "Outgoing calls may use No. 1.")
					: (false, "The lines couldn't be changed.");
			});
		}
		foreach (var toll in desk.Office.Tolls)
			Body($"{LocalSceneRoomService.Date(toll.Day).ToShortString()} · {toll.Caller} called {toll.Destination}{(toll.RecordId == null ? "" : $" about {desk.TitleForRecord(toll.RecordId)}")} · {toll.Minutes}m · ${toll.Cost:F2}{(toll.Billed ? " · billed" : "")}");
		if (desk.Office.LastTollBill > 0f) Body($"Last monthly toll bill ${desk.Office.LastTollBill:F2}.");
		Body(PlayerDesk.TollRateCard);
		DrawPremisesAdditions(desk);
	}

	private void DrawPhoneServiceOrder(PlayerDesk desk) {
		void Quote(string title, OfficePhoneService options) => OfficeButton(desk, title, () => {
			var form = PaperModal.Open(this, "TELEPHONE SERVICE ORDER");
			string names = PlayerDesk.ServiceNames(options);
			form.AddText($"{char.ToUpperInvariant(names[0])}{names[1..]}\n${PlayerDesk.ServiceConnection(options):F2} on connection · ${PlayerDesk.ServiceMonthly(options):F2} added to the next monthly bill.");
			form.AddText($"Installer earliest {PlayerDesk.OfficeAppointmentText(desk.OfficeServiceDate(options))}. Someone must let the installer in.");
			if (options.HasFlag(OfficePhoneService.ExtraLine))
				form.AddText($"Line {desk.OfficeLines + 1} of the {desk.OfficeLineLimit} this building takes. Your listed number is still No. 1; a new line helps callers only with busy-line hunting, and leaves a line free to call out on.");
			if (options.HasFlag(OfficePhoneService.Board))
				form.AddText("With your front-desk person on duty, a call they can't take rings through to a free colleague at their desk. It adds no outside lines.");
			form.AddButton("SIGN SERVICE ORDER", () => Act(() => {
				bool ok = desk.SignPhoneServiceOrder(options, out string message);
				Say(message, ok);
				return ok;
			}), PaperModal.ButtonKind.Primary);
			form.AddButton("CLOSE", null);
		});
		if (!desk.Office.Services.HasFlag(OfficePhoneService.Extension)) Quote("ADD BACK-ROOM EXTENSION · SAME LINE", OfficePhoneService.Extension);
		if (!desk.Office.Storefront) return;
		if (!desk.OfficeSecondLine) {
			Quote("ADD A SECOND NUMBER", OfficePhoneService.SecondLine);
			Quote("ADD SECOND NUMBER AND KEY SET", OfficePhoneService.SecondLine | OfficePhoneService.KeySet);
			return;
		}
		if (!desk.OfficeKeySet) Quote("ADD HOLD AND LINE SELECTION", OfficePhoneService.KeySet);
		if (!desk.OfficeCanHunt) Quote("ADD BUSY-LINE HUNTING", OfficePhoneService.Hunting);
		if (desk.OfficeLines < desk.OfficeLineLimit)
			Quote($"ADD ANOTHER BUSINESS LINE · {desk.OfficeLines} OF {desk.OfficeLineLimit} IN", OfficePhoneService.ExtraLine);
		if (desk.OfficePremisesLevel >= 3 && !desk.OfficeBoard) Quote("ADD AN ATTENDANT'S BOARD", OfficePhoneService.Board);
	}

	private void DrawOfficePhone(PlayerDesk desk) {
		if (!desk.HasSecretary && !desk.Office.Storefront) return;
		Body(string.Join("   ", Enumerable.Range(1, desk.OfficeLines).Select(n => $"No. {n} · {(desk.OfficeLineBusy(n) ? "In use" : "Free")}")));
		if (desk.OfficeBoard) Body("Board: a call the front desk can't take goes to a free extension.");
		if (desk.Office.PlantCall is { } call)
			Body($"{call.Caller} · Plant on No. {call.Line} · {(desk.OfficePlantCallerOnHold ? "On hold" : "Connected")}");
		else if (desk.OfficeStaffOnDuty && desk.OfficePlantCallTitle is string title)
			OfficeButton(desk, $"ASK THE PLANT ABOUT {title.ToUpperInvariant()} · 5m · ${PlayerDesk.OfficeFarToll(5):F2}", () => Act(() => {
				bool ok = desk.AssignOfficePlantCall(out string message);
				Say(message, ok);
				return ok;
			}));
		foreach (var callback in desk.OfficeCallbacks.Where(callback => !desk.SecretarySlips.Any(slip => slip.Id == callback.Id)))
			DrawOrderCallback(desk, callback);
	}

	private void DrawOrderCallback(PlayerDesk desk, OfficeOrderMessage callback) {
		var shop = desk.GetOfficeCallbackShop(callback);
		float toll = desk.OfficeCallbackToll(callback);
		OfficeButton(desk, $"CALL {shop.ToUpperInvariant()} TO CONFIRM · 5m{(toll > 0f ? $" · ${toll:F2} long distance" : "")}", () => Act(() => {
			bool ok = desk.ReturnOfficeOrderCall(callback.Id, out string message);
			Say(message, ok);
			return ok;
		}));
	}

	private void DrawOfficeProofs(PlayerDesk desk) {
		foreach (var proof in desk.OfficeProofs.OrderBy(p => p.Day).ThenBy(p => p.Cutoff)) {
			string tray = proof.Returned ? "RETURNED" : proof.ReceivedMinute.HasValue ? "ACKNOWLEDGED" :
				proof.CourierArrives.HasValue ? "WITH THE MESSENGER" : proof.SignedMinute.HasValue ? "OUT" : "FOR SIGNATURE";
			var sheetProof = proof;
			OfficeButton(desk, $"{tray} · PROOF FOR {proof.ATitle.ToUpperInvariant()}", () => OpenProofSheet(desk, sheetProof), atHome: false);
		}
	}

	private void OfficeButton(PlayerDesk desk, string title, Action pressed, bool atHome = true, Container into = null) {
		var button = Btn(title);
		button.Disabled = atHome && !desk.AtHome;
		button.Pressed += pressed;
		(into ?? content).AddChild(button);
	}
}
