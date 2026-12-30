using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What the desk knows about a promoter from real nights worked (LiveTouringDirective.md §4.4, §4.7).</summary>
public sealed class PromoterRecord {
	public string Name { get; set; }
	public int TimesBooked { get; set; }
	public int TimesShorted { get; set; }
	public int TimesDefaulted { get; set; }
	public float AmountOwed { get; set; }
	public string LastPlaceId { get; set; }
	public string LastArtistId { get; set; }
	public bool Ally { get; set; }
	public string VouchedBy { get; set; }
}

/// <summary>
/// LiveTouringDirective.md Phase 5 (--hard-road): the Black theatre and rooming-house circuit, pre-decision facts about
/// seating/lodging/policing, July 1964 legal shift with uneven practice, promoter reputation and disputes, and the act's
/// right to refuse (backed at label cost, or pressured and remembered — never rewarded). Player acts only.
/// </summary>
public partial class PlayerDesk {
	/// <summary>A telephone call about the road: a refusal, a rider clause, a date pressed.</summary>
	public const int HardRoadCallMinutes = 15;

	private readonly Dictionary<string, PromoterRecord> promoters = new(StringComparer.Ordinal);

	public PromoterRecord PromoterInfo(string name) =>
		name != null && promoters.TryGetValue(name, out var r) ? r : null;

	private PromoterRecord EnsurePromoter(string name, bool ally = false, string vouchedBy = null) {
		if (string.IsNullOrEmpty(name)) return null;
		if (!promoters.TryGetValue(name, out var r)) {
			promoters[name] = r = new PromoterRecord { Name = name, Ally = ally, VouchedBy = vouchedBy };
		} else {
			if (ally) r.Ally = true;
			if (r.VouchedBy == null && vouchedBy != null) r.VouchedBy = vouchedBy;
		}
		return r;
	}

	public bool IsKnownBadPromoter(string name) {
		if (name == null) return false;
		if (shortedBy.Contains(name)) return true;
		return promoters.TryGetValue(name, out var r) && (r.TimesShorted > 0 || r.TimesDefaulted > 0 || r.AmountOwed > 0f);
	}

	/// <summary>Plain-language promoter word shown before departure.</summary>
	public string PromoterWord(Tour t) {
		if (t == null || string.IsNullOrEmpty(t.Promoter)) return "";
		var rec = PromoterInfo(t.Promoter);
		if (t.PromoterAlly || rec?.Ally == true)
			return $" {t.Promoter} runs a straight circuit house and vouches for the rooms.";
		if (rec != null && rec.AmountOwed >= 1f)
			return $" {t.Promoter} still owes ${rec.AmountOwed:N0} from a short night before.";
		if (rec != null && rec.TimesDefaulted > 0)
			return $" {t.Promoter} walked off with the door last time.";
		if (IsKnownBadPromoter(t.Promoter))
			return $" {t.Promoter} paid you short before.";
		if (rec != null && rec.TimesBooked > 0)
			return $" {t.Promoter} paid straight last time.";
		return $" {t.Promoter} is promoting (nobody you know has worked with them yet).";
	}

	/// <summary>Fills pre-decision factual notes for an offer under --hard-road.</summary>
	private void PrepareHardRoadOffer(SimulatedArtist a, Tour t, int day) {
		if (!BandLife.HardRoad || a == null || t == null) return;
		var group = HardRoadRules.GroupOf(a);
		if (HardRoadRules.IsCircuitAct(group)) {
			// A theatre week or route anchored on a circuit hub uses the welcoming ally promoter.
			string hub = t.Dates.Select(d => d.PlaceId).FirstOrDefault(HardRoadRules.HasCircuitRoom);
			if (hub != null && (t.Kind == TourKind.TheatreWeek || BandLife.Unit(t.Id + "|ally") < .55f)) {
				var ally = HardRoadRules.AllyPromoter(hub);
				t.Promoter = ally.Name;
				t.Honesty = ally.Honesty;
				t.PromoterAlly = true;
				EnsurePromoter(ally.Name, ally: true, vouchedBy: HardRoadRules.CircuitRoomName(hub));
			}
		}

		var warnings = new List<string>();
		int hubs = 0, segregated = 0, lateDrives = 0, tight = 0;
		foreach (var d in t.Dates) {
			var facts = HardRoadRules.FactsFor(d.PlaceId, LocalSceneRoomService.Date(d.Day), group);
			d.CircuitNight = HardRoadRules.IsCircuitAct(group) && facts.HasCircuitHub;
			d.RoomingHouse = HardRoadRules.IsCircuitAct(group) && facts.Lodging == LodgingKind.RoomingHouse;
			d.LateDrive = HardRoadRules.IsCircuitAct(group) && facts.Lodging == LodgingKind.LateDrive;
			if (d.CircuitNight) hubs++;
			if (facts.Seating == RoomSeating.Segregated) segregated++;
			if (d.LateDrive) lateDrives++;
			if (facts.Policing == PolicingLevel.Tight) tight++;
		}
		if (hubs > 0) warnings.Add($"{hubs} {(hubs == 1 ? "night" : "nights")} on welcoming circuit rooms.");
		if (segregated > 0) {
			bool afterLaw = HardRoadRules.AfterCivilRightsAct(LocalSceneRoomService.Date(t.Dates[0].Day));
			warnings.Add(afterLaw
				? $"{segregated} {(segregated == 1 ? "date" : "dates")} where rooms still segregate despite the law."
				: $"{segregated} {(segregated == 1 ? "date" : "dates")} in segregated rooms.");
		}
		if (lateDrives > 0) warnings.Add($"{lateDrives} {(lateDrives == 1 ? "stop" : "stops")} with no friendly lodging (overnight drive).");
		if (tight > 0) warnings.Add($"Watchful to tight policing after dark on {tight} {(tight == 1 ? "stop" : "stops")}.");
		t.RoadWarning = warnings.Count > 0 ? string.Join(" ", warnings) : null;
	}

	public IReadOnlyList<TourDate> SegregatedDates(Tour t) {
		if (!BandLife.HardRoad || t == null) return Array.Empty<TourDate>();
		var a = ArtistManager.Instance?.GetArtist(t.ArtistId);
		var group = HardRoadRules.GroupOf(a);
		if (!HardRoadRules.IsCircuitAct(group)) return Array.Empty<TourDate>();
		return t.Dates.Where(d => !d.Refused && !d.Played
			&& HardRoadRules.FactsFor(d.PlaceId, LocalSceneRoomService.Date(d.Day), group).Seating == RoomSeating.Segregated).ToList();
	}

	public IReadOnlyList<string> HardRoadFactsFor(Tour t) {
		if (!BandLife.HardRoad || t == null) return Array.Empty<string>();
		var a = ArtistManager.Instance?.GetArtist(t.ArtistId);
		var group = HardRoadRules.GroupOf(a);
		if (!HardRoadRules.IsCircuitAct(group)) return Array.Empty<string>();
		var seen = new HashSet<string>(StringComparer.Ordinal);
		var lines = new List<string>();
		foreach (var d in t.Dates.Where(d => !d.Refused && seen.Add(d.PlaceId))) {
			var f = HardRoadRules.FactsFor(d.PlaceId, LocalSceneRoomService.Date(d.Day), group);
			if (HardRoadRules.FactsLine(f, TourTown(d.PlaceId)) is { } line) lines.Add(line);
		}
		return lines;
	}

	public float CircuitTravelCost(Tour t) =>
		t == null ? 0f : t.Dates.Count(d => !d.Played && !d.Refused) * HardRoadRules.CircuitDriverPerDate;

	/// <summary>Back the act's refusal (or pull segregated dates before departure): label carries the cancellation cost and
	/// gains member trust. Never rewarded with a hidden bonus.</summary>
	public bool BackRefusal(Tour t, out string message) {
		var a = t == null ? null : ArtistManager.Instance?.GetArtist(t.ArtistId);
		if (!BandLife.HardRoad || a == null || t.Status is not (TourStatus.Offered or TourStatus.Booked)) {
			message = "There's no tour to adjust."; return false;
		}
		var bad = SegregatedDates(t);
		if (bad.Count == 0 && !t.ActRefusedSome) { message = "There are no segregated dates left to drop."; return false; }
		float cost = t.Status == TourStatus.Booked ? bad.Count * HardRoadRules.BackRefusalCostPerDate : 0f;
		if (Label.cashReserves < cost) { message = $"Covering the cancellations is ${cost:N0}, and you don't have it."; return false; }
		if (!RequireMinutes(HardRoadCallMinutes, out message)) return false;
		SpendMinutes(HardRoadCallMinutes);
		if (cost > 0f) { Label.cashReserves -= cost; Label.monthlyExpenses += cost; t.CancellationCost += cost; }
		foreach (var d in bad) { d.Refused = true; d.Ledger = $"{TourTown(d.PlaceId)}: backed their refusal; date dropped."; }
		t.Dates.RemoveAll(d => d.Refused && !d.Played && d.Day > SceneDay);
		t.LabelBackedRefusal = true;
		t.ActRefusedSome = false;
		foreach (var m in a.members.Where(m => m.isActive)) AddTrust(m, HardRoadRules.BackRefusalTrustGain);
		if (t.Dates.Count == 0) {
			t.Status = t.Status == TourStatus.Offered ? TourStatus.Refused : TourStatus.CutShort;
			ReturnUnspent(a, t);
			message = $"You back {a.stageName} and cancel the route{(cost > 0f ? $" (${cost:N0} paid to clear the rooms)" : "")}. They won't forget it.";
		} else {
			message = $"You back {a.stageName} and drop {bad.Count} segregated {(bad.Count == 1 ? "date" : "dates")}{(cost > 0f ? $" (${cost:N0})" : "")}.";
		}
		AddOfficePaper("Hard road", message);
		AddRemark(new ActRemark { ArtistId = a.artistId, Day = SceneDay, Source = RemarkSource.Road, From = "Office", Text = message });
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Insist on an integrated-room clause in the contract (Sam Cooke / Cow Palace precedent).</summary>
	public bool AskIntegratedClause(Tour t, out string message) {
		var a = t == null ? null : ArtistManager.Instance?.GetArtist(t.ArtistId);
		if (!BandLife.HardRoad || a == null || t.Status != TourStatus.Offered) { message = "That offer has been answered."; return false; }
		if (t.IntegratedClause) { message = "That clause is already in the ask."; return false; }
		if (SegregatedDates(t).Count == 0) { message = "None of these dates are segregated."; return false; }
		if (!RequireMinutes(HardRoadCallMinutes, out message)) return false;
		SpendMinutes(HardRoadCallMinutes);
		t.IntegratedClause = true;
		foreach (var d in SegregatedDates(t)) d.IntegratedClause = true;
		message = $"You tell {t.Agent} the act won't sign without an integrated-room clause.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Arrange a circuit driver and booked rooming houses for the route: cuts overnight-drive wear and trouble risk.</summary>
	public bool ArrangeCircuitTravel(Tour t, out string message) {
		var a = t == null ? null : ArtistManager.Instance?.GetArtist(t.ArtistId);
		if (!BandLife.HardRoad || a == null || t.Status is not (TourStatus.Offered or TourStatus.Booked)) {
			message = "There's no tour to arrange travel for."; return false;
		}
		if (t.CircuitTravel) { message = "A circuit driver is already lined up."; return false; }
		float cost = CircuitTravelCost(t);
		if (cost <= 0f) { message = "There are no dates left to cover."; return false; }
		if (Label.cashReserves < cost) { message = $"A circuit driver and rooming houses come to ${cost:N0}."; return false; }
		if (!RequireMinutes(HardRoadCallMinutes, out message)) return false;
		SpendMinutes(HardRoadCallMinutes);
		Label.cashReserves -= cost;
		Label.monthlyExpenses += cost;
		t.CircuitTravel = true;
		message = $"You line up a circuit driver and rooming houses for {a.stageName} (${cost:N0}).";
		AddOfficePaper("Road travel", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Pressure the act to play a segregated date they resisted. Costs trust immediately, is remembered, and gives
	/// NO bonus of any kind.</summary>
	public bool PressureForDate(Tour t, int day, out string message) {
		var a = t == null ? null : ArtistManager.Instance?.GetArtist(t.ArtistId);
		if (!BandLife.HardRoad || a == null || t.Status != TourStatus.Booked) { message = "There's no booked tour."; return false; }
		var date = t.Dates.FirstOrDefault(d => d.Day == day && !d.Played);
		if (date == null) { message = "That date is gone."; return false; }
		if (date.Pressured) { message = "You've already leaned on them about that night."; return false; }
		if (!RequireMinutes(HardRoadCallMinutes, out message)) return false;
		SpendMinutes(HardRoadCallMinutes);
		t.LabelPressured = true;
		foreach (var m in a.members.Where(m => m.isActive)) AddTrust(m, -HardRoadRules.PressureTrustLoss);
		var group = HardRoadRules.GroupOf(a);
		var facts = HardRoadRules.FactsFor(date.PlaceId, LocalSceneRoomService.Date(date.Day), group);
		var leader = a.members.Where(m => m.isActive).OrderByDescending(m => m.ego).FirstOrDefault();
		// A proud act can still say no even under pressure.
		if (BandLife.Chance($"{t.Id}|pressure-walk|{day}", HardRoadRules.RefusalLikelihood(leader, facts) * .6f)) {
			date.Refused = true;
			date.Ledger = $"{TourTown(date.PlaceId)}: you pushed them to play it, and they refused anyway.";
			t.Dates.Remove(date);
			message = $"{a.stageName} wouldn't do it, even with you leaning on them. The {TourTown(date.PlaceId)} date is off, and trust took a hit.";
		} else {
			date.Pressured = true;
			date.Refused = false;
			message = $"You tell {a.stageName} to play {TourTown(date.PlaceId)} anyway. They agree, and nobody in the room forgets it.";
		}
		AddOfficePaper("Hard road", message);
		AddRemark(new ActRemark { ArtistId = a.artistId, Day = SceneDay, Source = RemarkSource.Road, From = "Office", Text = message });
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Refuse a tour outright because of a known bad promoter (no trust penalty).</summary>
	public bool RefuseBadPromoter(Tour t, out string message) {
		var a = t == null ? null : ArtistManager.Instance?.GetArtist(t.ArtistId);
		if (!BandLife.HardRoad || a == null || t.Status != TourStatus.Offered) { message = "That offer has been answered."; return false; }
		if (!IsKnownBadPromoter(t.Promoter)) { message = "You have no cause to blacklist that promoter yet."; return false; }
		if (!RequireMinutes(HardRoadCallMinutes, out message)) return false;
		SpendMinutes(HardRoadCallMinutes);
		t.Status = TourStatus.Refused;
		t.Answer = $"You refused {t.Promoter} because of how they paid before.";
		message = t.Answer;
		AddOfficePaper("Road", $"{a.stageName}: {message}");
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Chase money owed by a promoter who shorted or skipped out on a night.</summary>
	public bool PressPromoter(string promoterName, out string message) {
		var rec = PromoterInfo(promoterName);
		if (!BandLife.HardRoad || rec == null || rec.AmountOwed < 1f) { message = "Nobody owes you anything on the books."; return false; }
		if (!RequireMinutes(HardRoadCallMinutes, out message)) return false;
		SpendMinutes(HardRoadCallMinutes);
		float roll = BandLife.Unit($"collect|{promoterName}|{SceneDay}|{rec.AmountOwed:F0}");
		if (roll < .35f) {
			message = $"{promoterName} didn't return the call. Still owes ${rec.AmountOwed:N0}.";
		} else {
			float share = roll > .75f ? 1f : .5f;
			float got = MathF.Round(rec.AmountOwed * share);
			rec.AmountOwed = Math.Max(0f, rec.AmountOwed - got);
			var act = rec.LastArtistId != null ? ArtistManager.Instance?.GetArtist(rec.LastArtistId) : null;
			var people = act?.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
			if (people != null && people.Count > 0) foreach (var m in people) m.wealth += got / people.Count;
			message = rec.AmountOwed < 1f
				? $"You got the full ${got:N0} out of {promoterName} for the band."
				: $"You shook ${got:N0} loose from {promoterName}. Still owes ${rec.AmountOwed:N0}.";
		}
		AddOfficePaper("Settlement", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public IReadOnlyList<PromoterRecord> PromotersOwing() =>
		promoters.Values.Where(r => r.AmountOwed >= 1f).OrderByDescending(r => r.AmountOwed).ThenBy(r => r.Name, StringComparer.Ordinal).ToList();

	/// <summary>Checks only: record a promoter debt without replaying a night.</summary>
	internal void MarkShortedForChecks(string name, float owed, string artistId) {
		var rec = EnsurePromoter(name);
		rec.TimesBooked++; rec.TimesShorted++; rec.AmountOwed += owed; rec.LastArtistId = artistId;
		shortedBy.Add(name);
	}

	/// <summary>During AnswerOffer: integrated-room clauses and the act's own choice on segregated dates.</summary>
	private string EvaluateHardRoadAnswer(SimulatedArtist a, Tour t, List<Musician> people) {
		if (!BandLife.HardRoad || a == null || t == null) return "";
		var group = HardRoadRules.GroupOf(a);
		if (!HardRoadRules.IsCircuitAct(group)) return "";
		var notes = new List<string>();
		var groupLeader = people.OrderByDescending(m => m.ego).FirstOrDefault();

		if (t.IntegratedClause) {
			int kept = 0, dropped = 0;
			foreach (var d in t.Dates.ToList()) {
				var f = HardRoadRules.FactsFor(d.PlaceId, LocalSceneRoomService.Date(d.Day), group);
				if (f.Seating != RoomSeating.Segregated) continue;
				// After July 2, 1964 the law backs the clause, so most promoters accept; before, many drop the date.
				float accept = f.AfterCivilRightsAct ? .80f : .35f;
				if (BandLife.Chance($"{t.Id}|clause|{d.Day}", accept)) kept++;
				else { d.Refused = true; t.Dates.Remove(d); dropped++; }
			}
			if (dropped > 0) notes.Add($"{dropped} {(dropped == 1 ? "room" : "rooms")} refused the integrated-room clause and dropped off.");
			else if (kept > 0) notes.Add("The promoters agreed to the integrated-room clause.");
		} else if (!t.LabelBackedRefusal) {
			int refused = 0;
			foreach (var d in t.Dates.ToList()) {
				var f = HardRoadRules.FactsFor(d.PlaceId, LocalSceneRoomService.Date(d.Day), group);
				if (f.Seating != RoomSeating.Segregated) continue;
				if (BandLife.Chance($"{t.Id}|act-refuse|{d.Day}", HardRoadRules.RefusalLikelihood(groupLeader, f))) {
					d.Refused = true;
					t.ActRefusedSome = true;
					refused++;
					t.Dates.Remove(d);
				}
			}
			if (refused > 0) {
				foreach (var m in people) AddTrust(m, .01f);
				notes.Add($"{a.stageName} refused {refused} segregated {(refused == 1 ? "date" : "dates")}.");
			}
		}
		if (t.Dates.Count == 0) {
			t.Status = TourStatus.Refused;
			notes.Add("Nothing left on the sheet to play.");
		}
		return notes.Count > 0 ? " " + string.Join(" ", notes) : "";
	}

	/// <summary>Before the doors open on a --hard-road night: welcoming circuit house boost (never a danger bonus).</summary>
	private float HardRoadBeforeDate(SimulatedArtist a, Tour t, TourDate date, out PlaceRoadFacts facts) {
		var group = HardRoadRules.GroupOf(a);
		facts = HardRoadRules.FactsFor(date.PlaceId, LocalSceneRoomService.Date(date.Day), group);
		if (!BandLife.HardRoad || !HardRoadRules.IsCircuitAct(group)) return 0f;
		if (date.CircuitNight && HardRoadRules.CircuitRoomName(date.PlaceId) is { } room) {
			t.WeekNotes.Add($"Warm house at {room} in {TourTown(date.PlaceId)}.");
			return HardRoadRules.CircuitHubCrowdBoost;
		}
		return 0f;
	}

	/// <summary>Money, lodging, overnight drives, and rare sober trouble on a --hard-road night.</summary>
	private (float Paid, float LodgingPerHead) HardRoadSettleDate(SimulatedArtist a, Tour t, TourDate date, List<Musician> people,
		PlaceRoadFacts facts, string town) {
		float paid = date.Fee;
		float lodgingPerHead = RoomPerHead;
		if (!BandLife.HardRoad) return (paid, lodgingPerHead);

		var rec = EnsurePromoter(t.Promoter, ally: t.PromoterAlly);
		if (rec != null) { rec.TimesBooked++; rec.LastPlaceId = date.PlaceId; rec.LastArtistId = a.artistId; }

		// Ally promoters pay straight. Dishonest ones can short pay or, rarely, skip out entirely.
		if (!t.PromoterAlly) {
			float roll = BandLife.Unit($"{t.Id}|paid|{date.Day}");
			float defaultRisk = (1f - t.Honesty) * .08f;
			float shortRisk = (1f - t.Honesty) * .25f;
			if (roll < defaultRisk) {
				paid = 0f;
				date.Defaulted = true;
				shortedBy.Add(t.Promoter);
				if (rec != null) { rec.TimesDefaulted++; rec.AmountOwed += date.Fee; }
				t.WeekNotes.Add($"{t.Promoter} left {town} with the door money. Still owes ${date.Fee:N0}.");
			} else if (roll < defaultRisk + shortRisk) {
				paid = date.Fee * ShortPay;
				date.Shorted = true;
				shortedBy.Add(t.Promoter);
				if (rec != null) { rec.TimesShorted++; rec.AmountOwed += date.Fee - paid; }
				t.WeekNotes.Add($"{t.Promoter} paid half in {town} and said the door was light.");
			}
		}

		// Friendly rooming house vs forced late drive out of town.
		if (HardRoadRules.IsCircuitAct(HardRoadRules.GroupOf(a))) {
			if (date.RoomingHouse || (t.CircuitTravel && facts.RoomingHouse != null)) {
				lodgingPerHead = HardRoadRules.RoomingHousePerHead;
				if (BandLife.Chance($"{t.Id}|rh-note|{date.Day}", .25f))
					t.WeekNotes.Add($"{facts.RoomingHouse} put them up right and fed them well.");
			} else if (date.LateDrive && !t.CircuitTravel) {
				lodgingPerHead = 0f;
				foreach (var m in people) m.tiredness = Math.Min(1f, m.tiredness + HardRoadRules.LateDriveTiredness);
				t.WeekNotes.Add($"Nowhere to sleep in {town}; they drove through the night.");
			}

			// Rare, serious road trouble — never a bonus, never slurs, never a punchline.
			float trouble = HardRoadRules.TroubleChance(facts, t.CircuitTravel, date.RoomingHouse);
			if (trouble > 0f && BandLife.Chance($"{t.Id}|trouble|{date.Day}", trouble)) {
				string line = HardRoadRules.TroubleWord(town, date.Pressured, $"{t.Id}|{date.Day}");
				t.WeekNotes.Add(line);
				foreach (var m in people) {
					m.tiredness = Math.Min(1f, m.tiredness + .12f);
					if (date.Pressured) AddTrust(m, -HardRoadRules.PressureTroubleExtraTrustLoss);
				}
				AddOfficePaper("Road incident", $"{a.stageName}: {line}");
				AddRemark(new ActRemark { ArtistId = a.artistId, Day = SceneDay, Source = RemarkSource.Road, From = "Road", Text = line });
			}
		}
		return (paid, lodgingPerHead);
	}
}
