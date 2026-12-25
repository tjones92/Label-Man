using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Press and television in the office (media directive §14). What wants an answer lies on top of the Promotion page: a standards
/// question, an offered date, a reporter on deadline. Below are the slips that go out (a disc to a producer, a sheet to an
/// editor, an act put up for a series), what's booked, and the clippings. Every audience is an estimate before air.
/// </summary>
public partial class PlayerDeskPanel {
	private static readonly Color WirePrint = new("7a2f26");

	/// <summary>Everybody in press and television who is waiting to hear from you, a letter apiece.</summary>
	private void DrawMediaAnswers(PlayerDesk desk) {
		if (!MediaAtmosphere.Observing || desk?.Label == null) return;
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		var queries = MediaAtmosphereService.OpenPlayerQueries().ToList();
		var offers = MediaAtmosphereService.Pitches.Where(p => p.Kind == PitchKind.Television && p.Status == PitchStatus.Offered).ToList();
		var inquiries = MediaAtmosphereService.Inquiries.Where(i => i.Open).ToList();
		var series = MediaAtmosphereService.ResidencyOffers.Where(o => o.Open).ToList();
		if (queries.Count + offers.Count + inquiries.Count + series.Count == 0) return;
		Section("WAITING FOR YOUR ANSWER");
		foreach (var q in queries) StandardsLetter(desk, q, today);
		foreach (var offer in offers) TelevisionOffer(desk, offer, today);
		foreach (var offer in series) SeriesOffer(desk, offer);
		foreach (var inquiry in inquiries) PressInquiry(desk, inquiry);
	}

	private void AnswerSheet(string print, GameDate by, Action write) => OnPaper(FoldedPaperStyle.Make(new Color("f3ebd3"), new Color("a08a5c"), 24, 16), () => {
		SlipHead(print, WirePrint, $"Answer by {by.ToShortString()}");
		write();
	}, 6);

	private void StandardsLetter(PlayerDesk desk, StandardsQuery q, GameDate today) => AnswerSheet("STANDARDS", q.Deadline, () => {
		Line(q.Authority, 20, PaperTheme.Elite);
		Line($"“{q.Title}”, {q.ArtistName}. {MediaOutletCatalog.DisplayName(MediaOutletCatalog.Get(q.ProgramId), today)}, {q.AirDate.ToShortString()}.");
		Line($"They read {q.Evidence} as {q.Tag.Replace('-', ' ')}{(q.Anxious ? ", though it's a cautious reading" : "")}. They want you to {q.RequestedChange}." +
			(q.ProducerSympathetic ? " The producer is on your side. The network decides." : ""), 16);
		var row = FootButtons();
		foreach (StandardsResponse response in MediaAtmosphereService.StandardsOptions(q))
			Foot(row, Btn(MediaAtmosphereService.ResponseLabel(response).ToUpperInvariant()), () => (desk.AnswerStandardsQuery(q.Id, response, out string m), m));
	});

	private void TelevisionOffer(PlayerDesk desk, MediaPitch offer, GameDate today) => AnswerSheet("TELEVISION DATE", MediaAtmosphereService.FromDayIndex(offer.OfferExpiresDay), () => {
		TvProgram program = MediaOutletCatalog.Get(offer.ProgramId);
		GameDate air = MediaAtmosphereService.FromDayIndex(offer.AirDay);
		string order = program.Kind == TvProgramKind.PrimetimeVariety ? "an early spot on the bill" : offer.Discovery ? "the new-record spot" : "a guest spot";
		Line(MediaOutletCatalog.DisplayName(program, today), 20, PaperTheme.Elite);
		Line($"{MediaAtmosphereService.ProducerName(program)} wants {offer.ArtistName} with “{offer.Title}” for {order}.", 16);
		TermLine("AIRS", $"{air.DayName} {air.ToShortString()}, {MediaText.SlotIn(program, program.VersionOn(air), desk.Label.homeCityId)}");
		TermLine("AUDIENCE", $"Perhaps {MediaText.Audience(offer.ReachLow)} to {MediaText.Audience(offer.ReachHigh)}, about {offer.TeenShare:P0} teenagers");
		TermLine("COSTS", offer.CostNote);
		Line($"They {MediaText.Verb(program.Method)}: {program.MethodNote}", 16, PaperTheme.SerifItalic, Heard);
		var preps = new[] { MediaPreparation.Standard, MediaPreparation.Extra, MediaPreparation.Minimal };
		var prep = Blank("Rehearsal", preps.Select(p => $"{p}: {MediaAtmosphereService.PreparationNote(p)}"));
		var row = FootButtons();
		Foot(row, Primary("CONFIRM THE DATE"), () => (desk.AnswerTelevisionOffer(offer.Id, true, preps[prep.Selected], out string m), m));
		Foot(row, Btn("TURN IT DOWN"), () => (desk.AnswerTelevisionOffer(offer.Id, false, MediaPreparation.Standard, out string m), m));
	});

	private void PressInquiry(PlayerDesk desk, MediaInquiry inquiry) {
		string outlet = MediaOutletCatalog.GetPress(inquiry.OutletId)?.Name;
		GameDate by = MediaAtmosphereService.FromDayIndex(inquiry.DeadlineDay);
		if (inquiry.Kind == InquiryKind.OrdersQuestion) {
			AnswerSheet("REPORTER ON DEADLINE", by, () => {
				Line(outlet, 20, PaperTheme.Elite);
				ContactLine(inquiry.ContactKey);
				Line($"How many has “{inquiry.Title}” sold? Your books say about {inquiry.ActualUnits:N0}.", 16);
				var row = FootButtons();
				foreach (var (answer, label) in new[] { ("facts", "GIVE THE REAL FIGURE"), ("inflate", "MAKE IT SOUND BIGGER"), ("decline", "NO COMMENT") })
					Foot(row, Btn(label), () => (desk.AnswerMediaInquiry(inquiry.Id, answer, null, out string m), m));
			});
			return;
		}
		AnswerSheet("PICTURES WANTED", by, () => {
			Line(outlet, 20, PaperTheme.Elite);
			ContactLine(inquiry.ContactKey);
			Line($"They want pictures of {inquiry.ArtistName} for a feature. An exclusive session is theirs first for four weeks. Otherwise you send the photos you have.", 16);
			var policies = new[] { ("private", "Private lives stay private"), ("dreamy", "A dreamy interview that says nothing"), ("plant", "Plant a romance rumor") };
			var romance = Blank("Romance", policies.Select(p => p.Item2));
			var row = FootButtons();
			foreach (var (answer, label) in new[] { ("exclusive", "EXCLUSIVE SESSION"), ("supplied", "SEND PHOTOS"), ("decline", "DECLINE") })
				Foot(row, Btn(label), () => (desk.AnswerMediaInquiry(inquiry.Id, answer, policies[romance.Selected].Item1, out string m), m));
		});
	}

	/// <summary>
	/// A producer's or network's residency offer (CelebrityFanbaseDesign.md §3.3.2): the series, its dates and audience, and
	/// the four terms. Take the producer's terms, counter once, or say no.
	/// </summary>
	private void SeriesOffer(PlayerDesk desk, MediaResidencyOffer o) => AnswerSheet("SERIES OFFER", MediaAtmosphereService.FromDayIndex(o.ExpiresDay), () => {
		bool vehicle = o.Kind == ResidencyKind.Vehicle;
		Line(o.ShowName, 20, PaperTheme.Elite);
		Line(vehicle
			? $"{o.Network} wants a half-hour series built around {o.ArtistName}, {o.Night}s at 7:30 from {MediaResidencies.VehiclePremiere(o.SeasonYear, o.Night).ToShortString()} to the end of next August, reruns from May."
			: $"They want {o.ArtistName} as a regular on every original episode to {MediaAtmosphereService.FromDayIndex(o.SeasonEndDay).ToShortString()}{(o.Daily ? ", five afternoons a week" : "")}.", 16);
		TermLine("AUDIENCE", $"Perhaps {MediaText.Audience(o.ReachLow)} to {MediaText.Audience(o.ReachHigh)} an episode, about {o.TeenShare:P0} teenagers");
		TermLine("THEIR FEE", $"Scale: ${MediaResidencies.ScalePerEpisode(o.Daily):N0} a performer an episode, paid to the band");
		TermLine("THEIR SONGS", vehicle ? "The show's" : "The act's own records");
		TermLine("THEIR CALL", $"Full, {MediaAtmosphereService.DiaryNote(o, false)}. Weeks the act can't spend on the road");
		OptionButton length = null, fee = null, material = null, diary = null;
		if (o.Countered) Line("They've refused one counter. Only these terms stand.", 16, PaperTheme.SerifItalic, Rust);
		else {
			SlipRule();
			SmallPrint("You can counter once.");
			if (!vehicle) length = Blank("Length", new[] { "The season", $"{MediaResidencies.TrialWeeks} weeks, then talk" });
			fee = Blank("Fee", MediaResidencies.FeeMultiples.Select(f => f == 1f ? "Scale" : $"{f:0.#}× scale"));
			material = Blank("Songs", vehicle ? new[] { "The show's songs", "Their own records" } : new[] { "Their own records", "The show's songs" });
			diary = Blank("Call", new[] { $"Full call ({MediaAtmosphereService.DiaryNote(o, false)})", $"Tape in blocks ({MediaAtmosphereService.DiaryNote(o, true)})" });
		}
		ResidencyTerms Terms() => new() {
			Trial = length?.Selected == 1, FeeMultiple = MediaResidencies.FeeMultiples[fee.Selected],
			ShowSongs = vehicle ? material.Selected == 0 : material.Selected == 1, Blocks = diary.Selected == 1,
		};
		var row = FootButtons();
		Foot(row, Primary("TAKE THEIR TERMS"), () => (desk.AnswerResidencyOffer(o.Id, true, ResidencyTerms.Producer(o.Kind), out string m), m));
		if (!o.Countered) Foot(row, Btn("PROPOSE THESE TERMS"), () => (desk.AnswerResidencyOffer(o.Id, true, Terms(), out string m), m));
		Foot(row, Btn("TURN IT DOWN"), () => (desk.AnswerResidencyOffer(o.Id, false, default, out string m), m));
	});

	private void DrawMediaDesk(PlayerDesk desk) {
		if (!MediaAtmosphere.Observing || desk?.Label == null) return;
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		int day = BroadcastExposure.DayIndex(today);
		var singles = desk.PitchableSingles().ToList();
		var clippings = MediaAtmosphereService.PlayerClippings(day).Take(6).ToList();
		var acts = MediaResidencies.Active ? desk.Roster.Where(a => a != null && a.isActive).ToList() : new();
		var series = new List<(string Id, string Label)>();
		if (acts.Count > 0) {
			series.AddRange(MediaAtmosphereService.ResidencyPrograms(today).Select(p => (p.Id, $"A regular spot on {MediaOutletCatalog.DisplayName(p, today)}")));
			if (today.year >= MediaResidencies.FirstVehicleYear) series.Add((MediaResidencies.VehiclePitch, "A series of their own"));
		}
		var booked = MediaBookings(desk, today, day);
		var fans = desk.FanLines();
		if (singles.Count == 0 && series.Count == 0 && booked.Count == 0 && clippings.Count == 0 && fans.Count == 0) return;

		Section("PRESS & TELEVISION");
		if (singles.Count > 0 || series.Count > 0) {
			if (!desk.AtHome) Line("You send discs and press sheets from the office. Answers reach you anywhere.");
			else SideBySide(2, () => {
				if (singles.Count > 0) { DiscSlip(desk, singles, today); PressSlip(desk, singles, today); }
				if (series.Count > 0) SeriesSlip(desk, acts, series);
			});
		}
		if (booked.Count > 0) OnPaper(Slip("e3cc97", "8a6a34", 20, 14), () => {
			SlipHead("BOOKED AND WAITING", new Color("6b3a1c"));
			foreach (string line in booked) { SlipRule(); Line(line); }
		});
		if (fans.Count > 0) OnPaper(Slip("efc4b8", "a86a5c", 20, 14), () => {
			SlipHead("FAN MAIL", WirePrint);
			foreach (string line in fans) Line(line, 17, PaperTheme.SerifItalic, CardPen);
		});
		if (clippings.Count == 0) return;
		Section("CLIPPINGS");
		SideBySide(2, () => { foreach (var story in clippings) Clipping(desk, story); });
	}

	private void DiscSlip(PlayerDesk desk, List<RecordRuntimeData> singles, GameDate today) => OnPaper(Slip("d5dfe4", "4a6272"), () => {
		SlipHead("DISC TO A PRODUCER", new Color("23364f"));
		var programs = MediaAtmosphereService.PitchablePrograms(desk.Label.homeCityId, desk.CurrentCityId, today);
		var record = Blank("Record", singles.Select(r => $"“{r.baseRecord.title}”, {r.baseRecord.artistName}"));
		var show = Blank("Show", programs.Select(p => MediaOutletCatalog.DisplayName(p, today)));
		var slot = Line("", 14);
		void Read() {
			var program = programs.ElementAtOrDefault(show.Selected);
			if (program == null) return;
			var version = program.VersionOn(today) ?? program.Schedule.FirstOrDefault(x => today >= x.First && today <= x.Last) ?? program.Schedule.First();
			var single = singles[record.Selected];
			slot.Text = CompositionCatalogService.Billed($"{MediaText.NetworkName(program)}, {MediaText.SlotIn(program, version, desk.Label.homeCityId)}." +
				(program.Kind != TvProgramKind.NationalTeen ? "" : $" It usually books national chart records. “{single.baseRecord.title}” " +
					(single.currentPosition > 0 ? $"is #{single.currentPosition} nationally." : "is outside the Hot 100.")));
		}
		record.ItemSelected += _ => Read();
		show.ItemSelected += _ => Read();
		Read();
		if (programs.Count > 0) SlipDo(desk, "SEND THE DISC (1h)", () => (desk.PitchTelevision(singles[record.Selected].baseRecord.recordId, programs[show.Selected].Id, out string m), m));
		Line($"One promo copy and $0.15 postage{(MediaAtmosphere.Causal ? "" : ", not charged yet")}.", 14);
	}).SizeFlagsVertical = SizeFlags.Fill;

	private void PressSlip(PlayerDesk desk, List<RecordRuntimeData> singles, GameDate today) => OnPaper(Slip("f4efda"), () => {
		SlipHead("PRESS SHEET TO AN EDITOR", CardPrint);
		var editors = MediaAtmosphereService.PitchableDesks(desk.Label.homeCityId, today);
		var angles = new[] { StoryAngle.LabelPitch, StoryAngle.Hometown, StoryAngle.Breakout, StoryAngle.CommunityNews };
		var record = Blank("Record", singles.Select(r => $"“{r.baseRecord.title}”, {r.baseRecord.artistName}"));
		var editor = Blank("Paper", editors.Select(o => $"{o.Name}, {MediaPress.RoleTitle(o, MediaPress.RoleFor(o, StoryAngle.LabelPitch)).ToLowerInvariant()}"));
		var angle = Blank("Story", angles.Select(MediaAtmosphereService.AngleLabel));
		if (editors.Count > 0) SlipDo(desk, "SEND THE SHEET (1h)", () => (desk.PitchPress(singles[record.Selected].baseRecord.recordId, editors[editor.Selected].Id, angles[angle.Selected], out string m), m));
		Line($"One promo copy, a $1 photo and $0.15 postage{(MediaAtmosphere.Causal ? "" : ", not charged yet")}.", 14);
	}).SizeFlagsVertical = SizeFlags.Fill;

	/// <summary>An act put up for a chair on a show, or a series of its own.</summary>
	private void SeriesSlip(PlayerDesk desk, List<SimulatedArtist> acts, List<(string Id, string Label)> series) => OnPaper(Slip("d9e2cb", "6b7f58"), () => {
		SlipHead("ACT FOR A SERIES", CardPrint);
		var act = Blank("Act", acts.Select(a => a.stageName));
		var part = Blank("Part", series.Select(s => s.Label));
		SlipDo(desk, "PUT THEM UP (1h)", () => (desk.PitchResidency(acts[act.Selected].artistId, series[part.Selected].Id, out string m), m));
		Line("Producers cast on fit and on what the act has done. It counts at the next casting.", 14);
	}).SizeFlagsVertical = SizeFlags.Fill;

	/// <summary>Confirmed dates, series in hand, and approaches still waiting on an answer.</summary>
	private static List<string> MediaBookings(PlayerDesk desk, GameDate today, int day) {
		var lines = new List<string>();
		foreach (MediaPitch p in MediaAtmosphereService.Pitches.Where(p => p.Status is PitchStatus.Confirmed or PitchStatus.Sent).OrderBy(p => p.AirDay)) {
			if (p.Kind != PitchKind.Television) { lines.Add($"With {MediaOutletCatalog.GetPress(p.OutletId)?.Name}: your sheet on “{p.Title}”. They decide at the next issue."); continue; }
			TvProgram program = MediaOutletCatalog.Get(p.ProgramId);
			lines.Add(p.Status == PitchStatus.Confirmed
				? $"Booked: {p.ArtistName} on {MediaOutletCatalog.DisplayName(program, today)}, {MediaAtmosphereService.FromDayIndex(p.AirDay).ToShortString()}. {p.Preparation} rehearsal. {DateBillLine(desk, p)}"
				: $"With {MediaAtmosphereService.ProducerName(program)} at {program.Name}: “{p.Title}”. An answer in a few days.");
		}
		if (MediaResidencies.Active) {
			foreach (MediaResidency r in MediaAtmosphereService.PlayerResidencies.Where(r => r.ToDay >= day).OrderBy(r => r.FromDay))
				lines.Add($"Series: {r.ArtistName} on {r.ShowName ?? MediaOutletCatalog.Get(r.ProgramId)?.Name}, {MediaAtmosphereService.FromDayIndex(r.FromDay).ToShortString()} to " +
					$"{MediaAtmosphereService.FromDayIndex(r.ToDay).ToShortString()}. {Plural.Of(r.Episodes, "episode")} so far, {(r.ShowSongs ? "the show's songs" : "their own records")}, " +
					$"{r.FeeMultiple:0.#}× scale, {r.DiaryShare:P0} of each week taping.");
			foreach (MediaResidencyPitch p in MediaAtmosphereService.ResidencyPitches.Where(p => p.Status is ResidencyPitchStatus.Sent or ResidencyPitchStatus.Listed && day <= p.ExpiresDay)) {
				string to = p.ProgramId == MediaResidencies.VehiclePitch ? "the networks, for a series of their own" : MediaOutletCatalog.Get(p.ProgramId)?.Name;
				lines.Add(p.Status == ResidencyPitchStatus.Sent ? $"With {to}: {p.ArtistName}. An answer in a few days."
					: $"On the list at {to}: {p.ArtistName}, until {MediaAtmosphereService.FromDayIndex(p.ExpiresDay).ToShortString()}.");
			}
		}
		if (MediaAtmosphere.Causal) {
			var (spent, scale) = MediaAtmosphereService.PlayerMediaYear(desk, today.year);
			if (spent > 0f || scale > 0f)
				lines.Add($"This year: ${spent:N2} on media from the label's cash." + (scale > 0f ? $" Productions have paid your acts' members ${scale:N0} in scale." : ""));
		}
		return lines;
	}

	private void Clipping(PlayerDesk desk, MediaStory story) => OnPaper(Slip("e6e1d3", "8d8778"), () => {
		SlipHead($"{MediaOutletCatalog.GetPress(story.OutletId)?.Name}, {MediaAtmosphereService.FromDayIndex(story.IssueDay).ToShortString()}".ToUpperInvariant(), Heard,
			story.Corrected ? "Corrected" : story.Inaccurate ? "Wrong" : null, story.Corrected ? RubberStamp.Blue : null);
		Line(MediaPress.Sentence(MediaPress.Headline(story)), 19, PaperTheme.SerifBold);
		if (MediaPress.Body(story) is { Length: > 0 } body) Line(body, 15, PaperTheme.Serif);
		if (!story.Inaccurate || story.Corrected) return;
		Line($"What's wrong: {story.InaccurateClaim}.", 15, PaperTheme.SerifItalic, Rust);
		if (story.Angle != StoryAngle.Correction) SlipDo(desk, "ASK FOR A CORRECTION", () => (desk.RequestPressCorrection(story.Id, out string m), m));
	}).SizeFlagsVertical = SizeFlags.Fill;

	/// <summary>A booked date's money (§5.4): what the label pays when it is produced, and the scale the production pays the
	/// members. A date confirmed in observe mode stays free, so it says so.</summary>
	private static string DateBillLine(PlayerDesk desk, MediaPitch p) {
		var (prep, travel, scale, performers) = MediaAtmosphereService.DateBill(desk, p);
		string fee = scale > 0f ? $" The production pays the band ${scale:N0} in scale (${MediaAtmosphereService.NetworkScaleFee:N0} each, {performers} on the date)." : "";
		if (!p.CausalTerms) return $"Agreed before costs were real: nothing is billed.{(scale > 0f ? $" Scale would be about ${scale:N0}." : "")}";
		float bill = prep + travel;
		string parts = travel > 0f ? $" (rehearsal ${prep:N0}, travel ${travel:N2})" : prep > 0f ? " (rehearsal)" : "";
		return (bill > 0f ? $"Bill when it is produced: ${bill:N2}{parts}." : "No bill to the label.") + fee;
	}

	/// <summary>The contact's own recent memory of the label, so a call reads as a person with a history (§14).</summary>
	private void ContactLine(string key) {
		MediaContactMemory c = MediaAtmosphereService.ContactFor(key);
		if (c == null || c.Lines.Count == 0) return;
		SmallPrint($"{c.Name} ({c.Role}, {c.OutletName}) remembers: {c.Lines[0].Substring(Math.Min(c.Lines[0].Length, 12)).Trim()}");
	}
}
