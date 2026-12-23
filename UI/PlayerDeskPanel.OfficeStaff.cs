using System;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
	private enum StaffView { Roster, Recruiting, Baskets, BackRoom, Field, Files, Legal, Vault, Office }
	private StaffView staffView;
	private enum StaffSlot { Desk, Runner, Promotion }
	private StaffSlot staffSlot;

	private void DrawStaffSlots(PlayerDesk desk) {
		var slots = new HFlowContainer();
		content.AddChild(slots);
		void Slot(StaffSlot slot, string role, string status) {
			var tab = FileChoice($"{role}\n{status}", staffSlot == slot, () => {
				staffSlot = slot;
				OpenStaffView(StaffView.Roster);
			});
			tab.CustomMinimumSize = new Vector2(205, 58);
			slots.AddChild(tab);
		}
		Slot(StaffSlot.Desk, "FRONT DESK", desk.OfficeEmployee is { } hire ? $"1 / 1   ·   ${hire.Guarantee:F2} per week" : "0 / 1   ·   Vacant");
		Slot(StaffSlot.Runner, "RUNNER", desk.HasRunner ? "On commission" : "Vacant");
		Slot(StaffSlot.Promotion, "PLUGGER", "By assignment");
		content.AddChild(new HSeparator());
		if (staffSlot == StaffSlot.Desk) DrawOfficeRoster(desk);
		else StaffSection(desk);
	}

	private static Label PersonnelLine(Container parent, string text, Font font, int size, Color ink) {
		var line = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart,
			SizeFlagsHorizontal = SizeFlags.ExpandFill };
		line.AddThemeFontOverride("font", font);
		line.AddThemeFontSizeOverride("font_size", size);
		line.AddThemeColorOverride("font_color", ink);
		parent.AddChild(line);
		return line;
	}

	private static HBoxContainer PersonnelCard(Container parent, OfficeApplicant person, string caption, string detail) {
		var card = new PanelContainer();
		card.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(PaperTheme.PaperLight, 16, 12, 3, PaperTheme.Edge));
		var stock = new VBoxContainer();
		stock.AddThemeConstantOverride("separation", 0);
		parent.AddChild(stock);
		stock.AddChild(new ColorRect { Color = new Color("b73724"), CustomMinimumSize = new Vector2(0, 6) });
		stock.AddChild(card);
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 20);
		card.AddChild(row);
		string key = $"staff:{person.Id}:{person.Name}";
		var figure = Portraits.Businessman(key, person.Female);
		row.AddChild(new PortraitPhoto().Set(Portraits.ForFigures(key, new() { figure }), new Vector2(88, 110), key));
		var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddChild(info);
		PersonnelLine(info, caption, PaperTheme.SansBold, 13, PaperTheme.Oxblood);
		PersonnelLine(info, person.Name, PaperTheme.TypedBold, 21, PaperTheme.Ink);
		info.AddChild(new HSeparator());
		PersonnelLine(info, detail, PaperTheme.Sans, 16, PaperTheme.Ink);
		return row;
	}

	private void PageStaff() {
		var desk = PlayerDesk.Instance;
		var row = new HBoxContainer();
		foreach (var (view, title) in new[] { (StaffView.Roster, "ON STAFF"), (StaffView.Recruiting, "RECRUITING"), (StaffView.Baskets, "BASKETS"), (StaffView.BackRoom, "BACK ROOM"), (StaffView.Field, "FIELD"), (StaffView.Files, "FILES"), (StaffView.Legal, "LEGAL"), (StaffView.Vault, "VAULT"), (StaffView.Office, "OFFICE") })
			row.AddChild(FileChoice(title, staffView == view, () => OpenStaffView(view)));
		fileLinks.Show();
		fileLinks.AddChild(row);
		switch (staffView) {
			case StaffView.Recruiting: DrawOfficeRecruiting(desk); break;
			case StaffView.Office: DrawOfficePremises(desk); break;
			case StaffView.Baskets: DrawBaskets(desk); break;
			case StaffView.BackRoom: DrawOfficeBackRoom(desk); break;
			case StaffView.Field: DrawOfficeField(desk); break;
			case StaffView.Files: DrawOfficeFiles(desk); break;
			case StaffView.Legal: DrawLegal(desk); break;
			case StaffView.Vault: DrawVault(desk); break;
			default:
				var staff = HouseForm(desk.Label, "Personnel & payroll", WorkOrder.Serial("staff:" + desk.Label.labelId),
					staffSlot == StaffSlot.Desk && desk.OfficeEmployee == null ? "VACANT" : null);
				// Personnel records live on buff file cards. The shipping department keeps the carbon sets.
				var card = PaperStyleBox.Sheet(new Color("f0dfb9"), 26, 18, 6, new Color("94724a"));
				card.InnerRule = new Color("9c66478c");
				card.Stack = true;
				card.Burn = .65f;
				staff.Sheet.AddThemeStyleboxOverride("panel", card);
				WithForm(staff, () => DrawStaffSlots(desk));
				break;
		}
	}

	private void OpenStaffView(StaffView view) {
		staffView = view;
		Refresh();
		RestoreScroll(0);
	}

	private void DrawOfficeRecruiting(PlayerDesk desk) {
		Heading("RECRUITING");
		if (desk.OfficeEmployee != null) { Body("The front desk position is filled."); return; }
		if (desk.OfficeRecruitment is { } search) {
			if (desk.SceneDay < search.ReadyDay) {
				Body($"Applications are due {LocalSceneRoomService.Date(search.ReadyDay).ToHeadlineString()}.");
				return;
			}
			Body($"Applications close {LocalSceneRoomService.Date(search.ReadyDay + 6).ToHeadlineString()}.");
			foreach (var candidate in search.Applicants) {
				Heading(candidate.Name);
				float quote = desk.OfficeApplicantGuarantee(candidate);
				Body($"{desk.ApplicantTitle(candidate)}  ·  {candidate.LastJob}  ·  {candidate.Trait}\n{PlayerDesk.OfficeShiftText(candidate.Shift)}  ·  ${quote:F2} per week");
				var letter = Btn("READ APPLICATION & TERMS");
				letter.Pressed += () => ReadOfficeApplication(desk, candidate);
				content.AddChild(letter);
			}
			return;
		}
		if (!desk.TypistSearchUnlocked && !desk.SecretaryUnlocked) {
			Body("Typist after the first pressing arrives. Secretary after repeat orders from two shops.");
			return;
		}
		var schedule = Option();
		if (desk.TypistSearchUnlocked) schedule.AddItem("Part-time typist", 0);
		if (desk.SecretaryUnlocked) schedule.AddItem("Full-time secretary", 1);
		content.AddChild(schedule);
		var channels = new[] {
			(OfficeRecruitingSource.Neighborhood, "Neighborhood referral", "Free"),
			(OfficeRecruitingSource.Classified, "Newspaper classified", "$15"),
			(OfficeRecruitingSource.Agency, "Secretarial agency", "$60"),
			(OfficeRecruitingSource.Trade, "Trade introduction", desk.OfficeTradeSearchUnlocked ? "$75 on signing" : "Needs a known radio contact and repeat business")
		};
		var sourcePick = Option();
		foreach (var (_, title, cost) in channels) sourcePick.AddItem($"{title}   ·   {cost}");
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
		sourcePick.ItemSelected += _ => UpdateChannel();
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
		PersonnelCard(paper.Body, candidate, "FRONT DESK   /   APPLICATION", $"{candidate.LastJob}\nReference · {candidate.Reference}\n{candidate.Trait}");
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
			if (ok) { staffView = StaffView.Roster; staffSlot = StaffSlot.Desk; }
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

	private void DrawOfficeRoster(PlayerDesk desk) {
		var employee = desk.OfficeEmployee;
		if (employee == null) {
			var vacant = new HBoxContainer();
			content.AddChild(vacant);
			PersonnelLine(vacant, "You’re running the front desk.", PaperTheme.TypedBold, 21, PaperTheme.Ink);
			vacant.AddChild(new RubberStamp().Set("HELP WANTED", RubberStamp.Red));
			content.AddChild(new LedgerTable().Set("WHO’S MINDING THE OFFICE?", new[] { "Assignment", "While you’re out" }, new[] {
				LedgerTable.Entry("Calls & reorders", "Ring out"),
				LedgerTable.Entry("Walk-ins", "Nobody at the desk"),
				LedgerTable.Entry("Promo mail & packing", "Wait for you")
			}));
			var recruit = Btn("FIND OFFICE HELP");
			recruit.Pressed += () => OpenStaffView(StaffView.Recruiting);
			content.AddChild(recruit);
		} else {
			string status = employee.Paused ? "PAYROLL ON HOLD" : desk.SceneDay < employee.StartDay ? "STARTS " + LocalSceneRoomService.Date(employee.StartDay).ToHeadlineString()
				: desk.OfficeStaffOnDuty ? "ON DUTY" : "OFF SHIFT";
			var person = employee.Person;
			string role = desk.OfficeJobTitle(employee).ToUpperInvariant();
			var header = PersonnelCard(content, person, $"{role}   •   FRONT DESK   /   ${employee.Guarantee:F2} PER WEEK",
				$"{person.Trait}\n{PlayerDesk.OfficeShiftText(person.Shift)}\n{desk.OfficeCoverageToday}");
			header.AddChild(new RubberStamp().Set(status, desk.OfficeStaffOnDuty ? new Color("23603d") : RubberStamp.Red, -.08f, 13));
			var fileButton = Btn("PERSONNEL FILE");
			fileButton.SizeFlagsVertical = SizeFlags.ShrinkCenter;
			header.AddChild(fileButton);
			fileButton.Pressed += () => {
				var file = PaperModal.Open(this, "PERSONNEL FILE");
				PersonnelCard(file.Body, person, role, $"{person.Trait}\n{person.LastJob} · {person.Reference}");
				file.Body.AddChild(new LedgerTable().Set("QUALIFICATIONS", new[] { "Skill", "Rating" }, new[] {
					LedgerTable.Entry("Switchboard", $"{person.Switchboard} / 10"),
					LedgerTable.Entry("Bookkeeping", $"{person.Bookkeeping} / 10"),
					LedgerTable.Entry("Admin speed", $"{person.AdminSpeed} / 10"),
					LedgerTable.Entry("Backroom grit", $"{person.BackroomGrit} / 10"),
					LedgerTable.Entry("Loyalty & discretion", $"{person.Loyalty} / 10")
				}));
				file.AddText($"{PlayerDesk.OfficeShiftText(person.Shift)}   ·   ${employee.Guarantee:F2} weekly");
				if (desk.AtHome) file.AddButton("END EMPLOYMENT", () => {
					var paper = PaperModal.Open(this, "END EMPLOYMENT");
					paper.AddText("The desk will be empty while you're out. Earned wages and overtime are due on release. Unfinished work remains in the office.");
					paper.AddButton("CONFIRM RELEASE", desk.DismissSecretary, PaperModal.ButtonKind.Danger);
					paper.AddButton("KEEP EMPLOYEE", null);
				}, PaperModal.ButtonKind.Danger);
				file.AddButton("CLOSE FILE", null);
			};
			if (employee.Paused) DrawOfficeRenewal(desk, employee);
			else {
				if (person.Shift != OfficeShift.Legacy) DrawOfficeInstructions(desk, employee);
				string pay = person.Shift == OfficeShift.Legacy ? "New agreement required" :
					desk.NextOfficeCheck > 0 ? $"${desk.NextOfficeCheck:F2} projected" : "Already paid";
				PersonnelLine(content, $"Next payday   {desk.SecretaryPayday}   ·   {pay}", PaperTheme.TypedBold, 16, PaperTheme.Ink);
				DrawStaffPapers(desk, employee);
			}
			if (employee.LastCheck is { } check)
				PersonnelLine(content, $"Last check   ${check.Guarantee + check.Extras:F2}   ·   Week of {LocalSceneRoomService.Date(check.CoversFrom).ToHeadlineString()}", PaperTheme.Typed, 15, PaperTheme.Fade);
		}
		if (employee != null) DrawPromotionOffers(desk, null);
		if (desk.OfficeFinalWagesOwed > 0) Body($"Final wages owed ${desk.OfficeFinalWagesOwed:F2}.");
		DrawOutsideAdvice(desk);
		if (desk.Office.Relief is { } relief)
			Body($"{relief.Name} · Relief on No. 1 · {LocalSceneRoomService.Date(relief.Day).ToHeadlineString()} · {PlayerDesk.ClockText(relief.Start)}–{PlayerDesk.ClockText(relief.End)} · Paid ${relief.Pay:F2}");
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
			Body($"Signed mailing · {desk.TitleForRecord(mailing.RecordId)} · {mailing.Stations.Count} promo copies reserved · {mailing.MinutesLeft}m left");
			OfficeButton(desk, "CANCEL MAILING", desk.CancelOfficeMailing);
		}
		SecretaryMessages(desk);
		DrawOfficeProofs(desk);
	}

	/// <summary>Notice, the authority card, the manager's appointment and the one review that can be bought.</summary>
	private void DrawStaffPapers(PlayerDesk desk, OfficeEmployment employee) {
		if (employee.NoticeDay > 0)
			Body($"{employee.Person.Name} has given notice. The last day is {LocalSceneRoomService.Date(employee.NoticeDay - 1).ToHeadlineString()}.");
		string card = employee.Authority == null ? "Not countersigned: everything comes to you." : employee.Authority.Count == 0 ? "Everything comes to you."
			: string.Join(" · ", employee.Authority.Select(PlayerDesk.AuthorityTitle)) + (employee.ExpenseLimit > 0 ? $" · ${employee.ExpenseLimit:F0} a week" : "");
		Body($"Authority card · {card}");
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
		void Assignment(string number, string task, string needed, string covered, string risk, OfficeDuty? movable = null, int place = 0) {
			var row = new HBoxContainer();
			rows.AddChild(row);
			bool heading = number == "NO.";
			void Cell(string value, int width, Color ink) {
				var label = PersonnelLine(row, value, heading ? PaperTheme.SansBold : PaperTheme.Typed, heading ? 12 : 15, ink);
				label.CustomMinimumSize = new Vector2(width, 0);
				label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
				if (width != 0) label.SizeFlagsHorizontal = SizeFlags.Fill;
			}
			Cell(number, 34, PaperTheme.Rust);
			Cell(task, 0, PaperTheme.Ink);
			Cell(needed, 98, PaperTheme.Ink);
			Cell(covered, 119, PaperTheme.Ink);
			Cell(risk, 135, heading || risk == "—" ? PaperTheme.Fade : PaperTheme.Oxblood);
			if (movable is OfficeDuty duty) {
				foreach (bool up in new[] { true, false }) {
					var move = Btn(up ? "↑" : "↓");
					move.CustomMinimumSize = new Vector2(36, 30);
					move.Disabled = !desk.AtHome || (up ? place == 0 : place == 3);
					move.TooltipText = up ? "Move up" : "Move down";
					move.Pressed += () => Act(() => {
						bool ok = desk.MoveOfficeDuty(duty, up ? -1 : 1, out string message);
						if (!ok) Say(message, false);
						return ok;
					});
					row.AddChild(move);
				}
			} else Cell(heading ? "MOVE" : "—", 76, PaperTheme.Rust);
			rows.AddChild(new HSeparator());
		}
		Assignment("NO.", "ASSIGNMENT", "NEEDED", "COVERED", "AT RISK");
		int mail = desk.OfficeMailingInTray?.MinutesLeft ?? 0;
		int tickets = desk.Office.PickTickets.Count;
		var duties = desk.OfficeDuties;
		bool mailAhead = mail > 0 && duties.ToList().IndexOf(OfficeDuty.Mail) < duties.ToList().IndexOf(OfficeDuty.Phones);
		for (int i = 0; i < duties.Count; i++) {
			var duty = duties[i];
			var (needed, covered, risk) = duty switch {
				OfficeDuty.Phones => ("As needed", mailAhead ? "After mail" : "On shift", mailAhead ? "Lost orders" : "—"),
				OfficeDuty.Accounts => ("As due", desk.OfficeCrew(OfficeRole.Distribution)?.Name ?? (employee.Authority is { Count: > 0 } ? "By the card" : "Owner"), "—"),
				OfficeDuty.Mail => ($"{mail} min", mail == 0 ? "Tray empty" : mailAhead ? "First" : "Between calls", mail > 0 && !mailAhead ? "Late mailing" : "—"),
				_ => (tickets > 0 ? Plural.Of(tickets, "ticket") : "Per order", desk.OfficeCrew(OfficeRole.ShippingClerk)?.Name ?? "When free", "—")
			};
			Assignment((i + 1).ToString(), PlayerDesk.DutyTitle(duty), needed, covered, risk, duty, i);
		}
		PersonnelLine(content, $"{desk.OfficeScheduledHours} h scheduled   ·   {employee.ProductiveMinutes} min worked   ·   {employee.ExtraMinutes} min overtime   ·   Strain {employee.Strain}", PaperTheme.Typed, 15, PaperTheme.Fade);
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
			OfficeButton(desk, desk.Office.PlantOnSecondLine ? "GIVE THE PLANT NO. 1" : "GIVE THE PLANT NO. 2", () =>
				desk.SetOfficeLineInstructions(!desk.Office.PlantOnSecondLine, desk.Office.KeepOrderLineClear));
			OfficeButton(desk, desk.Office.KeepOrderLineClear ? "ALLOW OUTGOING CALLS ON NO. 1" : "KEEP NO. 1 CLEAR FOR ORDERS", () =>
				desk.SetOfficeLineInstructions(desk.Office.PlantOnSecondLine, !desk.Office.KeepOrderLineClear));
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

	private void OfficeButton(PlayerDesk desk, string title, Action pressed, bool atHome = true) {
		var button = Btn(title);
		button.Disabled = atHome && !desk.AtHome;
		button.Pressed += pressed;
		content.AddChild(button);
	}
}
