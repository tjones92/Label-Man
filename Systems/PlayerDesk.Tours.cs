using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Where an offer or tour stands. Saved by number: add at the end.</summary>
public enum TourStatus { Offered, Booked, Refused, Finished, CutShort }
/// <summary>What the label said about an offer (§4.2). Saved by number: add at the end.</summary>
public enum TourWish { LeaveIt, Shorter, Longer, HoldForStudio, Object, Route, FreeDate, IntegratedClause, UseCircuit, BackRefusal, RefusePromoter }
/// <summary>How the label is helping with a tour's costs (§4.6). Saved by number: add at the end.</summary>
public enum RoadHelp { None, Gift, Loan }

public sealed class TourDate {
	public int Day { get; set; }
	public string PlaceId { get; set; }
	public float Fee { get; set; }
	public bool Played { get; set; }
	public int Crowd { get; set; }
	public float Paid { get; set; }
	/// <summary>--work-the-tour: what was arranged for the night, and what came of it.</summary>
	public List<DateLever> Levers { get; set; } = new();
	public List<string> Notes { get; set; } = new();
	public string RecordId { get; set; }
	public int Buyers { get; set; }
	public int Copies { get; set; }
	public int Sold { get; set; }
	public bool Settled { get; set; }
	public string Ledger { get; set; }
	/// <summary>--hard-road: factual state of the night, kept plain and sober.</summary>
	public bool Refused { get; set; }
	public bool CircuitNight { get; set; }
	public bool RoomingHouse { get; set; }
	public bool LateDrive { get; set; }
	public bool Pressured { get; set; }
	public bool IntegratedClause { get; set; }
	public bool Shorted { get; set; }
	public bool Defaulted { get; set; }
}

public sealed class Tour {
	public string Id { get; set; }
	public string ArtistId { get; set; }
	public TourKind Kind { get; set; }
	public TourStatus Status { get; set; }
	public string Agent { get; set; }
	public string Promoter { get; set; }
	public float Honesty { get; set; }
	public int Heat { get; set; }
	public int Shows { get; set; } = 1;
	public int SetMinutes { get; set; } = 30;
	public int OfferDay { get; set; }
	public int AnswerDay { get; set; }
	public TourWish Wish { get; set; }
	public bool Asked { get; set; }
	public string Answer { get; set; }
	public string LastPlace { get; set; }
	public string AskPlaceId { get; set; }
	public int AskDay { get; set; }
	/// <summary>A date they were allowed to leave open; <see cref="HomeThatDay"/> if it is close enough to drive home.</summary>
	public int FreeDay { get; set; }
	public bool HomeThatDay { get; set; }
	public RoadHelp Help { get; set; }
	/// <summary>The label's money still to be spent on rooms, food and gas.</summary>
	public float Support { get; set; }
	public float SupportPaid { get; set; }
	public float WeekTake { get; set; }
	public float Take { get; set; }
	public List<string> WeekNotes { get; set; } = new();
	public List<TourDate> Dates { get; set; } = new();
	/// <summary>--support-slots: whose bill they are on, where that record stood when it was offered, and the house.</summary>
	public string HeadlinerId { get; set; }
	public string HeadlinerName { get; set; }
	public int HeadlinerGenre { get; set; }
	public int HeadlinerPosition { get; set; }
	public int RoomSize { get; set; }
	public List<TownShipment> Shipments { get; set; } = new();
	public int Room => RoomSize > 0 ? RoomSize : TourRules.Capacity(Kind);
	/// <summary>--hard-road: circuit travel, contract clause, promoter reputation, and refusal history.</summary>
	public bool CircuitTravel { get; set; }
	public bool IntegratedClause { get; set; }
	public bool PromoterAlly { get; set; }
	public bool ActRefusedSome { get; set; }
	public bool LabelBackedRefusal { get; set; }
	public bool LabelPressured { get; set; }
	public float CancellationCost { get; set; }
	public string RoadWarning { get; set; }
}

/// <summary>A song's life in the live set.</summary>
public sealed class LiveSongHistory {
	public int Plays { get; set; }
	public int LastDay { get; set; }
}

/// <summary>
/// LiveTouringDirective.md Phase 3 (--real-tours): offers come from people, the manager answers as themselves, every date
/// is a town on a day, the money is the act's, and a letter comes home each week. The label spends and earns nothing here.
/// </summary>
public partial class PlayerDesk {
	/// <summary>One thing said to a manager about an offer or a tour.</summary>
	public const int TourWordMinutes = 10;

	public const int OfferAnswerDays = 4, OfferLeadDays = 14;
	public const float AgentShare = .10f, ManagerShare = .15f, RoomPerHead = 3f, FoodPerHead = 3f, TourGasPerMile = .03f, ShortPay = .5f;

	private readonly List<Tour> tours = new();
	private readonly Dictionary<string, LiveSongHistory> liveSongs = new(StringComparer.Ordinal);
	private readonly Dictionary<string, int> townNights = new(StringComparer.Ordinal);
	private readonly HashSet<string> shortedBy = new(StringComparer.Ordinal);

	public IReadOnlyList<Tour> ToursFor(string artistId) =>
		tours.Where(t => t.ArtistId == artistId).OrderByDescending(t => t.OfferDay).ToList();
	public Tour OpenTour(string artistId) => tours.LastOrDefault(t => t.ArtistId == artistId && t.Status is TourStatus.Offered or TourStatus.Booked);

	/// <summary>Out of town on a tour that day: from the first date to the last, travel days included.</summary>
	public bool OnTheRoad(string artistId, int day) => tours.Any(t => t.ArtistId == artistId && t.Status == TourStatus.Booked && t.Dates.Count > 0
		&& t.Dates[0].Day <= day && t.Dates[^1].Day >= day && !(t.HomeThatDay && t.FreeDay == day));

	public string RoadBlock(string artistId, int day) => BandLife.RealTours && OnTheRoad(artistId, day) ? "They're out on the road." : null;

	// ---- what there is to go on --------------------------------------------------------------------------------

	/// <summary>Why anyone would want them: the act's name, its recent hits and its records on the chart, and where it
	/// has been heard. There is no hidden tour level.</summary>
	private (int Heat, List<(string Region, float Awareness)> Regions) RoadHeat(SimulatedArtist a) {
		int onChart = 0;
		var regions = new Dictionary<string, float>(StringComparer.Ordinal);
		foreach (var runtime in ChartManager.Instance?.GetRecordsForLabel(Label.labelId) ?? Array.Empty<RecordRuntimeData>()) {
			if (runtime.baseRecord.artistId != a.artistId || runtime.weeksSinceRelease > 30) continue;
			if (runtime.currentPosition > 0 && (onChart == 0 || runtime.currentPosition < onChart)) onChart = runtime.currentPosition;
			foreach (var pair in runtime.regionalData) {
				string id = SceneRegionAdapter.ToId(pair.Key);
				if (id != null && pair.Value.awareness >= .2f) regions[id] = Math.Max(regions.GetValueOrDefault(id), pair.Value.awareness);
			}
		}
		// Renown and current buzz, not a lifetime tally: see TourRules.Draw.
		int heat = (int)(TourRules.Draw(a, ChartManager.Instance?.GetCurrentChartWeek() ?? 0, onChart) + .5f);
		if (heat == 0 && regions.Count > 0) heat = 1;
		if (BandLife.LateSixties && heat == 0 && HasRecentAlbum(a)) heat = 1;
		return (heat, regions.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).Select(p => (p.Key, p.Value)).ToList());
	}

	// ---- offers ------------------------------------------------------------------------------------------------

	private void OfferRoadWork(SimulatedArtist a, int day) {
		if (day % 7 != 3 || OpenTour(a.artistId) != null || IsSentHome(a.artistId)) return;
		if (a.members.Count(m => m.isActive && m.lifeState == MemberLifeState.Active) == 0) return;
		var (heat, _) = RoadHeat(a);
		float chance = .10f + .12f * heat + .05f * Mathf.Min(3, townNights.Keys.Count(k => k.StartsWith(a.artistId + "|", StringComparison.Ordinal)) / 4);
		if (BandLife.LateSixties && machine.BookingDesk && !machine.RevueUsesOutsideAgent) chance *= 1f - .3f * machine.AgencyFrost;
		if (!BandLife.Chance($"tour-offer|{a.artistId}|{day}", chance)) return;
		MakeOffer(a, day, null);
	}

	/// <summary>Draw up one offer from what is true about the act today. <paramref name="forced"/> is for checks.</summary>
	internal Tour MakeOffer(SimulatedArtist a, int day, TourKind? forced) {
		var (heat, hot) = RoadHeat(a);
		int year = LocalSceneRoomService.Date(day).year;
		string key = $"offer|{a.artistId}|{day}";
		float Draw(string salt) => BandLife.Unit(key + "|" + salt);
		var family = GenreCatalog.Get(GenreCatalog.MapLegacy(a.primaryGenre, year)).Family;
		ScenePlace home = ScenePlaceRegistry.Get(a.geography?.basePlaceId) ?? ScenePlaceRegistry.Get(Label.homeCityId);
		if (home == null) return null;
		var choices = new List<TourKind> { TourKind.Hops };
		if (heat >= 1) choices.Add(TourKind.OneNighters);
		if (family == GenreFamily.RhythmAndSoul) choices.Add(TourKind.TheatreWeek);
		if (family == GenreFamily.Country) choices.Add(TourKind.CountryPackage);
		if (family is GenreFamily.Folk or GenreFamily.Jazz) choices.Add(TourKind.CollegeDates);
		if (heat >= 2 && year <= 1967 && family != GenreFamily.Country) choices.Add(TourKind.TeenPackage);
		GameDate offerDate = LocalSceneRoomService.Date(day);
		if (BandLife.LateSixties && (heat >= 1 || HasRecentAlbum(a)) && BandLife.Unit(key + "|ballroom") < LateSixtiesRules.BallroomChance(offerDate))
			choices.Add(TourKind.BallroomWeekend);
		var headliner = BandLife.SupportSlots ? PickHeadliner(a, key, home.CountryCode, year) : null;
		if (headliner != null) choices.Add(TourKind.SupportSlot);
		if (forced == TourKind.SupportSlot && headliner == null) return null;
		bool usePkg = heat >= 2 && choices.Contains(TourKind.TeenPackage) && Draw("kind") < .5f * (BandLife.LateSixties ? LateSixtiesRules.PackageWeight(offerDate) : 1f);
		TourKind kind = forced ?? (usePkg ? TourKind.TeenPackage
			: choices[Math.Min(choices.Count - 1, (int)(Draw("pick") * choices.Count))]);

		string region = hot.Count > 0 ? hot[0].Region : home.MarketRegionId;
		IEnumerable<string> Towns(string id) => ScenePlaceRegistry.PlayableInRegion(id).Select(p => p.Id);
		List<string> towns;
		int nights, shows = 1, setMinutes = 45;
		switch (kind) {
			case TourKind.Hops:
				towns = ScenePlaceRegistry.All.Where(p => p.CountryCode == "US" && TourRules.Miles(home.Id, p.Id) <= 150).Select(p => p.Id).ToList();
				nights = 2 + (int)(Draw("len") * 4); setMinutes = 30; break;
			case TourKind.TheatreWeek:
				towns = new List<string> { Towns(region).OrderBy(t => BandLife.Unit(key + "|theatre|" + t)).FirstOrDefault() ?? home.Id };
				nights = 7; shows = 4; setMinutes = 20; break;
			case TourKind.TeenPackage:
				towns = ScenePlaceRegistry.All.Where(p => p.Id == p.PlayableCityId).Select(p => p.Id).ToList();
				nights = 12 + (int)(Draw("len") * 36); shows = 2; setMinutes = 12; break;
			case TourKind.CountryPackage:
				towns = Towns(region).Concat(Towns(home.MarketRegionId)).Distinct().ToList();
				nights = 6 + (int)(Draw("len") * 18); shows = 2; setMinutes = 20; break;
			case TourKind.SupportSlot:
				towns = Towns(region).Concat(ScenePlaceRegistry.All.Where(p => p.CountryCode == home.CountryCode && TourRules.Miles(home.Id, p.Id) <= 200)
					.Select(p => p.Id)).Distinct().ToList();
				nights = 1 + (int)(Draw("len") * (year >= 1966 ? 6 : 4)); setMinutes = 20; break;
			case TourKind.CollegeDates:
				towns = Towns(region).Concat(Towns(home.MarketRegionId)).Distinct().ToList();
				nights = 3 + (int)(Draw("len") * 6); setMinutes = 60; break;
			case TourKind.BallroomWeekend:
				towns = Towns(region).Concat(Towns(home.MarketRegionId)).Distinct().ToList();
				nights = 2 + (int)(Draw("len") * 3); shows = 2; setMinutes = 55; break;
			default:
				towns = Towns(region).ToList();
				nights = 5 + (int)(Draw("len") * 14); break;
		}
		if (BandLife.LateSixties) setMinutes = LateSixtiesRules.SetMinutesFor(kind, offerDate);
		// One-nighters don't stop at a region line: anything a short drive from home is fair game.
		if (kind == TourKind.OneNighters) towns = towns.Concat(ScenePlaceRegistry.All.Where(p => p.CountryCode == "US" && TourRules.Miles(home.Id, p.Id) <= 200)
			.Select(p => p.Id)).Distinct().ToList();
		// An act based in Britain tours Britain: getting onto American bills takes more than a phone call.
		if (home.CountryCode != "US") towns = ScenePlaceRegistry.All.Where(p => p.CountryCode == home.CountryCode).Select(p => p.Id).ToList();
		if (towns.Count == 0) towns = new List<string> { home.Id };

		var temper = TourRules.Temper(a);
		var promoter = TourRules.Promoter(region ?? home.Id, (int)(Draw("promoter") * 4));
		bool package = kind is TourKind.TeenPackage or TourKind.CountryPackage;
		var band = package ? TourRules.PackageWeek(heat, year) : TourRules.NightFee(heat, year);
		// Somebody with nerve gets the better end of the band; somebody without takes what is offered.
		float fee = Mathf.Lerp(band.Low, band.High, Mathf.Clamp(.2f + .6f * temper.Nerve + .3f * (Draw("fee") - .5f), 0f, 1f));
		if (package) fee /= 6f;
		if (kind == TourKind.Hops) fee *= .7f;
		if (kind == TourKind.SupportSlot) fee *= TourRules.OpeningFeeShare;

		var tour = new Tour {
			Id = key, ArtistId = a.artistId, Kind = kind, Status = TourStatus.Offered, Heat = heat, Shows = shows, SetMinutes = setMinutes,
			Agent = a.manager == ManagerArchetype.None ? "a club owner they know" : heat >= 2 || package
				? TourRules.Agencies[(int)(Draw("agency") * TourRules.Agencies.Length) % TourRules.Agencies.Length] : a.managerName ?? "their manager",
			Promoter = promoter.Name, Honesty = promoter.Honesty, OfferDay = day, AnswerDay = day + OfferAnswerDays, LastPlace = home.Id
		};
		if (kind == TourKind.SupportSlot) {
			var (star, position) = headliner.Value;
			tour.HeadlinerId = star.artistId;
			tour.HeadlinerName = star.stageName;
			tour.HeadlinerGenre = (int)star.primaryGenre;
			tour.HeadlinerPosition = position;
			tour.RoomSize = TourRules.HeadlinerRoom(position, year);
		}
		if (BandLife.LateSixties && kind == TourKind.BallroomWeekend && towns.Count > 0) {
			var rp = RegionalPromoterFor(towns[0]);
			if (rp != null) { tour.Promoter = rp.Name; tour.Honesty = Math.Clamp(.75f + .2f * rp.Goodwill, .4f, .98f); }
		}
		var route = TourRules.Route(home.Id, towns, nights, temper.KnowHow, key);
		int date = day + OfferLeadDays + (int)(Draw("start") * 14), run = 0;
		foreach (string town in route) {
			// A free day each week, and never on top of a night already promised to a room.
			while (run == 6 && kind != TourKind.TheatreWeek || LocalSceneRoomService.Bookings.Any(b => b.ArtistId == a.artistId
					&& b.Status == SceneBillStatus.Scheduled && b.Day == date)) { date++; run = 0; }
			tour.Dates.Add(new TourDate { Day = date++, PlaceId = town, Fee = MathF.Round(fee) });
			run++;
		}
		if (BandLife.HardRoad) PrepareHardRoadOffer(a, tour, day);
		tours.Add(tour);
		string line = $"{a.stageName}: {tour.Agent} has {TourRules.KindWord(kind)}, {DateSpan(tour)}.";
		AddOfficePaper("Road offer", line + " " + OfferLetter(tour));
		Note(line);
		return tour;
	}

	/// <summary>--support-slots. AI acts have no dates, so the headliner is a real act with a record in the Top 40 this
	/// week, from the same country, in the act's own family of music where there is one. Keyed to the offer.</summary>
	private (SimulatedArtist Act, int Position)? PickHeadliner(SimulatedArtist a, string key, string country, int year) {
		var found = new List<(SimulatedArtist Act, int Position)>();
		for (int position = 1; position <= 40; position++) {
			var record = ChartManager.Instance?.GetRecordAtPosition(position);
			if (record?.baseRecord == null || record.baseRecord.isPlayerOwned) continue;
			var star = ArtistManager.Instance?.GetArtist(record.baseRecord.artistId);
			if (star == null || !star.isActive || star.artistId == a.artistId || found.Any(f => f.Act.artistId == star.artistId)) continue;
			if (ScenePlaceRegistry.Get(star.geography?.basePlaceId)?.CountryCode != country) continue;
			found.Add((star, position));
		}
		GenreFamily Family(SimulatedArtist x) => GenreCatalog.Get(GenreCatalog.MapLegacy(x.primaryGenre, year)).Family;
		var family = Family(a);
		var kin = found.Where(f => Family(f.Act) == family).ToList();
		if (kin.Count > 0) found = kin;
		return found.Count == 0 ? null : found[Math.Min(found.Count - 1, (int)(BandLife.Unit(key + "|headliner") * found.Count))];
	}

	public static string DateSpan(Tour t) => t.Dates.Count == 0 ? "no dates" :
		$"{t.Dates.Count} {(t.Dates.Count == 1 ? "date" : "dates")}, {LocalSceneRoomService.Date(t.Dates[0].Day).ToHeadlineString()}" +
		(t.Dates[^1].Day == t.Dates[0].Day ? "" : $" to {LocalSceneRoomService.Date(t.Dates[^1].Day).ToHeadlineString()}");

	public static string TourTown(string placeId) => ScenePlaceRegistry.Get(placeId)?.Name ?? placeId;

	/// <summary>What a period letter or phone call would say.</summary>
	public string OfferLetter(Tour t) {
		var towns = t.Dates.Select(d => TourTown(d.PlaceId)).Distinct().ToList();
		string where = towns.Count <= 4 ? string.Join(", ", towns) : $"{string.Join(", ", towns.Take(3))} and {towns.Count - 3} more towns";
		string money = t.Kind is TourKind.TeenPackage or TourKind.CountryPackage
			? $"about ${t.Dates[0].Fee * 6f:N0} a week, third on the bill or lower" : $"${t.Dates[0].Fee:N0} a night";
		string word = BandLife.HardRoad ? PromoterWord(t)
			: shortedBy.Contains(t.Promoter) ? $" {t.Promoter} paid you short before." : $" {t.Promoter} is promoting.";
		if (t.Kind == TourKind.SupportSlot)
			money += $", opening for {t.HeadlinerName}, who {(t.HeadlinerPosition <= 10 ? "are in the Top Ten" : "have a record on the charts")}";
		if (t.Status == TourStatus.Offered && StudioDayInside(t) is { } booked)
			word += $" They're down for the studio on {LocalSceneRoomService.Date(booked).ToShortString()}.";
		if (BandLife.HardRoad && !string.IsNullOrEmpty(t.RoadWarning))
			word += $" {t.RoadWarning}";
		return $"{where}. {money}, {t.SetMinutes} minutes{(t.Shows > 1 ? $", {t.Shows} shows a day" : "")}. The band pays its own way.{word}";
	}

	// ---- your conversation -------------------------------------------------------------------------------------

	/// <summary>One thing said about an offer. The manager answers in their own time and in their own way.</summary>
	public bool SayAboutTour(Tour t, TourWish wish, out string message) {
		if (t == null || t.Status != TourStatus.Offered) { message = "That offer has been answered."; return false; }
		if (t.Asked) { message = "You've had your say on this one."; return false; }
		if (!RequireMinutes(TourWordMinutes, out message)) return false;
		SpendMinutes(TourWordMinutes);
		t.Asked = true;
		t.Wish = wish;
		message = wish switch {
			TourWish.Shorter => "You ask them to keep it short.", TourWish.Longer => "You tell them you'd take more dates if there are any.",
			TourWish.HoldForStudio => "You ask them to stay home and make the record.", TourWish.Object => "You say you don't like it.",
			_ => "You leave it with them."
		};
		Changed?.Invoke();
		return true;
	}

	/// <summary>The manager's answer (§4.1-4.2): money, fatigue, the record, what you said and how they feel about you,
	/// weighed by who they are. An ordinary record contract gives no veto (§4.9).</summary>
	private void AnswerOffer(SimulatedArtist a, Tour t, int day) {
		var temper = TourRules.Temper(a);
		var people = a.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
		if (people.Count == 0) { t.Status = TourStatus.Refused; return; }
		float tired = people.Average(m => Math.Max(m.tiredness, m.voiceWear));
		float trust = people.Average(m => memberTrust.TryGetValue(m.personId, out float v) ? v : .5f);
		string who = a.manager == ManagerArchetype.None ? a.stageName : a.managerName ?? "Their manager";
		float appeal = .35f + .45f * temper.Hunger + .08f * t.Heat - .7f * temper.Care * Math.Max(0f, tired - .35f)
			- (t.Kind == TourKind.Hops && t.Heat >= 2 ? .25f * temper.LongView : 0f);
		float share = Mathf.Clamp(.45f + .55f * temper.Hunger - .5f * temper.Care * tired, .3f, 1f);
		// Costs somebody else is carrying make a thin offer look better.
		appeal += t.Help == RoadHelp.Gift ? .2f : t.Help == RoadHelp.Loan ? .12f : 0f;
		// Somebody who needs to run things gives less ground to a label's suggestions.
		float ear = Mathf.Clamp(trust + .3f - .5f * temper.Control, 0f, 1f);
		switch (t.Wish) {
			case TourWish.Shorter when BandLife.Chance(t.Id + "|shorter", ear + .3f * temper.Care): share = Math.Max(.25f, share - .35f); break;
			case TourWish.Longer: share = Math.Min(1f, share + .3f); appeal += .1f; break;
			case TourWish.HoldForStudio when BandLife.Chance(t.Id + "|hold", .5f * ear + .5f * temper.LongView): appeal = 0f; break;
			case TourWish.Object: appeal -= .25f * ear; break;
		}
		if (appeal < .35f) {
			t.Status = TourStatus.Refused;
			t.Answer = t.Wish == TourWish.HoldForStudio ? $"{who} turns it down: the record comes first."
				: tired > .5f && temper.Care > .5f ? $"{who} turns it down. They're worn out." : $"{who} passes. Not worth the gas.";
		} else {
			int keep = Math.Clamp((int)Math.Round(t.Dates.Count * share), 1, t.Dates.Count);
			bool cut = keep < t.Dates.Count;
			t.Dates.RemoveRange(keep, t.Dates.Count - keep);
			t.Status = TourStatus.Booked;
			string changes = GrantChanges(a, t, ear, temper) + KeepStudioDay(a, t);
			if (BandLife.HardRoad) changes += EvaluateHardRoadAnswer(a, t, people);
			if (t.Status == TourStatus.Booked) {
				if (t.Help != RoadHelp.None) changes += " " + PayTheirWayNow(a, t);
				t.Answer = $"{who} takes it{(cut ? $", but only {DateSpan(t)}" : $": {DateSpan(t)}")}."
					+ (t.Wish == TourWish.HoldForStudio ? " The studio can wait, apparently." : "")
					+ (t.Wish == TourWish.Object ? " Your objection is noted." : "") + changes;
				// The annual road load and the dates room bookings see.
				RoadBooking b = BookingFor(a);
				b.TourWeeks = Mathf.Clamp(b.TourWeeks + Math.Max(1, (t.Dates[^1].Day - t.Dates[0].Day + 1) / 7), 0, 40);
				rehearsalWeeks.RemoveAll(w => w.ArtistId == a.artistId && w.ThroughDay >= t.Dates[0].Day);
			} else {
				t.Answer = $"{who} passes.{changes}";
			}
		}
		// An act that speaks for itself is already named in its answer.
		string answered = t.Answer.StartsWith(a.stageName, StringComparison.Ordinal) ? t.Answer : $"{a.stageName}: {t.Answer}";
		AddOfficePaper("Road", answered);
		Note(answered);
	}

	/// <summary>Ask for them to come home early. The manager decides.</summary>
	public bool BringThemHome(Tour t, out string message) {
		SimulatedArtist a = t == null ? null : ArtistManager.Instance?.GetArtist(t.ArtistId);
		if (a == null || t.Status != TourStatus.Booked) { message = "There's no tour to call off."; return false; }
		if (t.Asked && t.Wish == TourWish.Shorter) { message = "You've already asked."; return false; }
		if (!RequireMinutes(TourWordMinutes, out message)) return false;
		SpendMinutes(TourWordMinutes);
		t.Asked = true; t.Wish = TourWish.Shorter;
		var temper = TourRules.Temper(a);
		float tired = a.members.Where(m => m.isActive).Select(m => Math.Max(m.tiredness, m.voiceWear)).DefaultIfEmpty(0f).Max();
		if (!BandLife.Chance(t.Id + "|home", .15f + .5f * temper.Care + .5f * Math.Max(0f, tired - .4f) - .3f * temper.Hunger)) {
			message = $"{a.managerName ?? "They"} won't cancel. There are promoters to answer to.";
			Changed?.Invoke(); return true;
		}
		int today = SceneDay;
		t.Dates.RemoveAll(d => !d.Played && d.Day > today);
		t.Status = TourStatus.CutShort;
		ReturnUnspent(a, t);
		message = $"{a.managerName ?? "They"} cancels the rest. {a.stageName} {ActGrammar.Verb(a, "is", "are")} coming home.";
		AddOfficePaper("Road", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ---- the dates ---------------------------------------------------------------------------------------------

	/// <summary>The act's day on the road side: answer a waiting offer, play the date, send the letter.</summary>
	private void TourDay(SimulatedArtist a, int day, int year) {
		if (!BandLife.RealTours) return;
		Tour t = OpenTour(a.artistId);
		if (t?.Status == TourStatus.Offered && day + 1 >= t.AnswerDay) AnswerOffer(a, t, day);
		if (t?.Status != TourStatus.Booked) return;
		var people = a.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
		TourDate date = t.Dates.FirstOrDefault(d => d.Day == day);
		if (date != null && people.Count > 0) PlayDate(a, t, date, people, year);
		bool over = t.Dates.Count == 0 || day >= t.Dates[^1].Day;
		if (OnTheRoad(a.artistId, day) && (day - t.Dates[0].Day) % 7 == 6 || over) RoadLetter(a, t, over);
		if (over) { t.Status = TourStatus.Finished; ReturnUnspent(a, t); }
	}

	private void PlayDate(SimulatedArtist a, Tour t, TourDate date, List<Musician> people, int year) {
		string town = TourTown(date.PlaceId);
		double miles = TourRules.Miles(t.LastPlace, date.PlaceId);
		t.LastPlace = date.PlaceId;
		foreach (Musician m in people) m.tiredness = Math.Min(1f, m.tiredness + (float)miles / 400f * .03f);

		// The set: the songs they have, as many as fit, turning over a little each week.
		var songs = RepertoireFor(a.artistId).Select(r => r.Title).Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
		int size = Math.Max(3, t.SetMinutes / 3);
		var set = songs.Count <= size ? songs : songs.Skip(date.Day / 7 % songs.Count).Concat(songs).Take(size).ToList();
		float teaches = 1f;
		if (set.Count > 0) {
			teaches = set.Average(title => liveSongs.TryGetValue(a.artistId + "|" + title, out var h)
				? TourRules.SongTeaches(h.Plays, date.Day - h.LastDay) : 1f);
			foreach (string title in set) {
				if (!liveSongs.TryGetValue(a.artistId + "|" + title, out var h)) liveSongs[a.artistId + "|" + title] = h = new LiveSongHistory();
				h.Plays += t.Shows; h.LastDay = date.Day;
			}
		}
		MusicianWorkService.Credit(a, people, WorkKind.OneNighter, Math.Max(1f, t.Shows * t.SetMinutes / 60f) + .5f, year, learn: teaches);

		// Who came: what they know of the record there, whether the act has played there, and the bill.
		string region = ScenePlaceRegistry.Get(date.PlaceId)?.MarketRegionId;
		float known = RoadHeat(a).Regions.Where(r => r.Region == region).Select(r => r.Awareness).DefaultIfEmpty(0f).Max();
		string standing = a.artistId + "|" + date.PlaceId;
		int before = townNights.GetValueOrDefault(standing);
		bool package = t.Kind is TourKind.TeenPackage or TourKind.CountryPackage;
		bool opening = t.Kind == TourKind.SupportSlot;
		float noise = .3f * (BandLife.Unit($"{t.Id}|crowd|{date.Day}") - .5f);
		// On somebody else's bill the house is theirs, filled by how hot they are, whoever opens.
		float share = opening ? Mathf.Clamp(.55f + .3f * (1f - t.HeadlinerPosition / 40f) + noise, .2f, 1f)
			: Mathf.Clamp(.12f + .5f * known + .15f * a.momentum + .04f * Math.Min(5, before) + (package ? .4f : 0f) + noise, .03f, 1f);
		// --live-fans: followers in reach of the town turn out on top of that, with friends.
		Genre? headliner = opening ? (Genre)t.HeadlinerGenre : null;
		var setting = opening && GenreCatalog.Get(GenreCatalog.MapLegacy((Genre)t.HeadlinerGenre, year)).Family == GenreFamily.Country
			? LiveSetting.CommunityHall : LiveAudience.Of(t.Kind);
		var turnout = LiveTurnout(a, date.PlaceId, setting, date.Day);
		if (BandLife.WorkTheTour) share = Mathf.Clamp(share + WorkDateBefore(a, t, date, people, year), .03f, 1f);
		PlaceRoadFacts roadFacts = null;
		if (BandLife.HardRoad) share = Mathf.Clamp(share + HardRoadBeforeDate(a, t, date, out roadFacts), .03f, 1f);
		GameDate showDate = LocalSceneRoomService.Date(date.Day);
		float venueSeason = MarketSeasonality.GetVenueAttendanceMultiplier(showDate.year, showDate.month, liveTick: true);
		share = Mathf.Clamp(share * venueSeason, .03f, 1f);
		date.Crowd = Math.Min(t.Room, (int)(t.Room * share) + turnout.Came + turnout.Friends);
		var slot = new SceneAppearance { ArtistId = a.artistId, PersonIds = people.Select(m => m.personId).ToList(), StartHour = 20 };
		float quality = BandLife.LiveFans || BandLife.WorkTheTour
			? LiveAudience.Quality(ScenePerformanceService.Resolve(new SceneBill { Id = $"{t.Id}|{date.Day}" }, slot, a)) : 0f;
		if (BandLife.WorkTheTour) WorkDateAfter(date, quality);
		if (BandLife.LiveFans) {
			var night = PlayToCrowd(a, date.PlaceId, setting, date.Day, slot.StartHour, date.Crowd, turnout, quality, t.SetMinutes, headliner);
			if (LiveWord(night, date.Crowd, town) is { } word && BandLife.Chance($"{t.Id}|word|{date.Day}", .35f)) t.WeekNotes.Add(word);
		}
		if (BandLife.LateSixties) LateSixtiesAfterDate(a, t, date, quality, date.Day, year);
		townNights[standing] = before + 1;

		// The money. A promoter who is not honest pays short (or, under --hard-road, can skip out), and you remember the name.
		float paid = date.Fee, lodgingPerHead = RoomPerHead;
		if (BandLife.HardRoad) {
			(paid, lodgingPerHead) = HardRoadSettleDate(a, t, date, people, roadFacts, town);
		} else if (BandLife.Unit($"{t.Id}|paid|{date.Day}") < (1f - t.Honesty) * .25f) {
			paid *= ShortPay;
			shortedBy.Add(t.Promoter);
			t.WeekNotes.Add($"{t.Promoter} paid half in {town} and said the door was light.");
		}
		date.Paid = paid;
		date.Played = true;
		float crew = BandLife.LateSixties ? LateSixtiesRules.CrewCostPerDate(t.Kind, LocalSceneRoomService.Date(date.Day), t.Heat) : 0f;
		float costs = (lodgingPerHead + FoodPerHead) * people.Count + (package ? 0f : (float)miles * TourGasPerMile) + crew;
		float covered = Math.Min(t.Support, costs);
		t.Support -= covered;
		float agentCut = BandLife.LateSixties && machine.BookingDesk && !machine.RevueUsesOutsideAgent ? LateSixtiesRules.InHouseAgentShare : AgentShare;
		float mgmtCut = a.manager == ManagerArchetype.None && !ManagesAct(a.artistId) ? 0f : ManagerShare;
		if (ManagesAct(a.artistId)) { float comm = paid * ManagerShare; Label.cashReserves += comm; Label.monthlyRevenue += comm; }
		float keep = paid * (1f - agentCut - mgmtCut) - costs + covered;
		keep -= RepayRoadLoan(a, keep);
		foreach (Musician m in people) m.wealth += keep / people.Count;
		t.WeekTake += keep;
		t.Take += keep;
		a.momentum = Mathf.Clamp(a.momentum + .001f, 0f, 1f);

		if (date.Crowd < t.Room * .15f) t.WeekNotes.Add($"{town} was near empty.");
		else if (date.Crowd > t.Room * .85f && !package && !opening) t.WeekNotes.Add($"They packed it in {town}.");
		if (teaches < .5f && BandLife.Chance($"{t.Id}|stale|{date.Day}", .15f)) t.WeekNotes.Add("They could play the set asleep, and some nights do.");
	}

	private void RoadLetter(SimulatedArtist a, Tour t, bool last) {
		var played = t.Dates.Where(d => d.Played).ToList();
		if (played.Count == 0) return;
		var people = a.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
		var lines = new List<string> { $"From {TourTown(played[^1].PlaceId)}." };
		lines.AddRange(t.WeekNotes.Distinct().Take(4));
		lines.AddRange(ConditionNotes(a).Take(3));
		float week = people.Count > 0 ? t.WeekTake / people.Count : 0f;
		lines.Add(week >= 0 ? $"About ${week:N0} a head clear this week." : $"We're ${-week:N0} a head out of pocket this week.");
		if (last) {
			float total = people.Count > 0 ? t.Take / people.Count : 0f;
			lines.Add($"That's the last of it: {played.Count} dates, {(total >= 0 ? $"${total:N0} each to show for it" : $"${-total:N0} each in the hole")}.");
		}
		string text = string.Join(" ", lines);
		AddOfficePaper("Road letter", $"{a.stageName}. {text}");
		Note($"A letter from {a.stageName} on the road.");
		AddRemark(new ActRemark { ArtistId = a.artistId, Day = SceneDay, Source = RemarkSource.Road, From = "Letter from the road", Text = text });
		t.WeekNotes.Clear();
		t.WeekTake = 0f;
	}

	private void PruneTours(int day) =>
		tours.RemoveAll(t => t.Status is TourStatus.Refused or TourStatus.Finished or TourStatus.CutShort
			&& (t.Dates.Count == 0 || day - Math.Max(t.OfferDay, t.Dates[^1].Day) > 90));
}
