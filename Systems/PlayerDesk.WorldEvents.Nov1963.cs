using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;

// ============================================================================================
// E2: NOVEMBER 1963 & SHARED OUTCRY SYSTEM (SimTools/WorldEventsDirective.md §4).
//
//  - Friday 22 November 1963 (SetPiece): radio breaks off; your holder performs his dark
//    comedic scene (consuming HolderPortraitOnWall planted in E1). Every holder ends the
//    same way: "The meeting stands. He would have wanted it."
//  - Saturday 23 November 1963 (Visit): the Suit pitches the memorial record. Rush acetate
//    makes fast money and directly triggers Outcry; passing or cutting carefully draws zero.
//  - Sunday 24 November 1963 (Visit): solemn radio heading into Monday's funeral
//    (PeriodHolidays.Mourning). Hold the release or ship into the silence.
//
// Outcry reads real regional race/religion shares directly from Data/BuyerPopulationCells1960.csv
// (cached once lazily on first evaluation; zero mutation to DemographicCells1960.Data.cs or AI runs).
// ============================================================================================
public partial class PlayerDesk {
	private sealed record RegionReligionShares(double TotalPersons, double BlackShare, double CatholicShare, double ProtestantShare);
	private static Dictionary<string, RegionReligionShares> cachedRegionShares;

	private static IReadOnlyDictionary<string, RegionReligionShares> LoadRegionReligionShares() {
		if (cachedRegionShares != null) return cachedRegionShares;
		var map = new Dictionary<string, RegionReligionShares>(StringComparer.Ordinal);
		try {
			string path = ProjectSettings.GlobalizePath("res://Data/BuyerPopulationCells1960.csv");
			if (!File.Exists(path)) return cachedRegionShares = map;

			var totals = new Dictionary<string, (double Persons, double Black, double Catholic, double Protestant)>(StringComparer.Ordinal);
			string[] header = null;
			int iRegion = -1, iRace = -1, iPersons = -1, iCath = -1, iBapt = -1, iMeth = -1, iLuth = -1, iPres = -1, iOProt = -1;

			foreach (string raw in File.ReadLines(path)) {
				if (string.IsNullOrWhiteSpace(raw) || raw.StartsWith('#')) continue;
				string[] cols = raw.Split(',');
				if (header == null) {
					header = cols;
					iRegion = Array.IndexOf(header, "region");
					iRace = Array.IndexOf(header, "race");
					iPersons = Array.IndexOf(header, "persons");
					iCath = Array.IndexOf(header, "rel_catholic");
					iBapt = Array.IndexOf(header, "rel_baptist");
					iMeth = Array.IndexOf(header, "rel_methodist");
					iLuth = Array.IndexOf(header, "rel_lutheran");
					iPres = Array.IndexOf(header, "rel_presbyterian");
					iOProt = Array.IndexOf(header, "rel_other_protestant");
					continue;
				}
				if (iRegion < 0 || iPersons < 0 || cols.Length <= Math.Max(iCath, iPersons)) continue;
				string region = cols[iRegion];
				if (!double.TryParse(cols[iPersons], NumberStyles.Float, CultureInfo.InvariantCulture, out double persons) || persons <= 0) continue;
				double black = iRace >= 0 && cols[iRace] == "black" ? persons : 0;
				double cath = ParseShare(cols, iCath) * persons;
				double prot = (ParseShare(cols, iBapt) + ParseShare(cols, iMeth) + ParseShare(cols, iLuth) + ParseShare(cols, iPres) + ParseShare(cols, iOProt)) * persons;

				var cur = totals.GetValueOrDefault(region);
				totals[region] = (cur.Persons + persons, cur.Black + black, cur.Catholic + cath, cur.Protestant + prot);
			}

			foreach (var kv in totals) {
				if (kv.Value.Persons <= 0) continue;
				map[kv.Key] = new RegionReligionShares(
					kv.Value.Persons,
					kv.Value.Black / kv.Value.Persons,
					kv.Value.Catholic / kv.Value.Persons,
					kv.Value.Protestant / kv.Value.Persons);
			}
		} catch (Exception ex) {
			GD.PrintErr($"Outcry: failed reading BuyerPopulationCells1960.csv: {ex.Message}");
		}
		return cachedRegionShares = map;
	}

	private static double ParseShare(string[] cols, int idx) =>
		idx >= 0 && idx < cols.Length && double.TryParse(cols[idx], NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

	// ── E2: November 1963 delivery ───────────────────────────────────────────────────────────────────

	private void DeliverJfkAssassinationSetPiece(WorldEventDef def, GameDate date) {
		worldEvents.JfkRadioSolemn = true;
		LienHolder holder = lien?.Holder ?? LienHolder.Sawyer;
		string holderName = LienHolders.TryGetValue(holder, out var profile) ? profile.Name : "Your holder";
		string portrait = string.IsNullOrEmpty(worldEvents.PortraitOnWall)
			? WorldEvents.HolderPortrait(holder, afterInauguration: true)
			: worldEvents.PortraitOnWall;

		string scene = holder switch {
			LienHolder.Sawyer =>
				$"The desk radio breaks off mid-record. An hour later {holderName} calls from the club. He really has closed the room for four nights — and then he reads you the itemized loss on all four nights, down to the ice. \"The meeting stands. He would have wanted it.\"",
			LienHolder.Kubiak =>
				$"The desk radio breaks off mid-record. {holderName} rings before the afternoon news ends. He put \"The Star-Spangled Banner\" on every jukebox he owns, still a dime a play. \"The meeting stands. He would have wanted it.\"",
			LienHolder.Winters =>
				$"The desk radio breaks off mid-record. By four o'clock {holderName} is at your door with two pages of pencilled lyrics. He's already written the memorial song and needs you to cut it by Thursday. \"The meeting stands. He would have wanted it.\"",
			LienHolder.Floria =>
				$"The desk radio breaks off mid-record. A black-bordered card arrives from head office; behind {holderName}, {portrait}'s portrait hangs straight on the wall. Inside the card, in neat type, is your sitting date. \"The meeting stands. He would have wanted it.\"",
			LienHolder.Germain =>
				$"The desk radio breaks off mid-record. {holderName} turns up in a dark tie and weeps magnificently in his full broadcast voice. When he blows his nose, he asks how it sounded. \"The meeting stands. He would have wanted it.\"",
			_ =>
				$"The desk radio breaks off mid-record. \"The meeting stands. He would have wanted it.\""
		};

		var tokens = new Dictionary<string, string>(StringComparer.Ordinal) {
			["holder"] = holderName,
			["portrait"] = portrait
		};
		var choices = new List<WorldEventChoice> {
			new("acknowledge_meeting", "Fold the card and put the desk straight")
		};
		DeliverWorldEvent(def, tokens, choices, scene);
	}

	private void DeliverJfkMemorialPitchVisit(WorldEventDef def, GameDate date) {
		var choices = new List<WorldEventChoice> {
			new("pass_memorial", "Leave it alone"),
			new("rush_memorial", $"Rush an acetate cut (${WorldEvents.MemorialRushAcetateCost:F0})"),
			new("careful_memorial", $"Cut it quietly after Monday (${WorldEvents.MemorialCarefulCost:F0})")
		};
		DeliverWorldEvent(def, null, choices, def.Summary);
	}

	private void DeliverJfkMourningNoticeVisit(WorldEventDef def, GameDate date) {
		var choices = new List<WorldEventChoice> {
			new("hold_release", "Hold shipping through Monday"),
			new("ship_anyway", "Let the records go out")
		};
		DeliverWorldEvent(def, null, choices, def.Summary);
	}

	private bool ApplyNov1963Choice(string eventId, string choiceId, out string message) {
		switch (eventId) {
			case WorldEvents.JfkAssassination1963Id:
				message = "You folded the card beside the radio. The desk stayed quiet until dark.";
				return true;

			case WorldEvents.JfkMemorialPitch1963Id:
				if (choiceId == "pass_memorial") {
					Label.reputation = Math.Min(1f, Label.reputation + 0.015f);
					message = "You told the Suit to put the sleeve back in the drawer. The Ear didn't say thank you, but he nodded once.";
					return true;
				}
				if (choiceId == "rush_memorial") {
					if (Label.cashReserves < WorldEvents.MemorialRushAcetateCost) {
						message = $"Cutting a rush acetate takes ${WorldEvents.MemorialRushAcetateCost:F0}.";
						return false;
					}
					OfficeExpense(WorldEvents.MemorialRushAcetateCost);
					float payout = 110f + MathF.Round(MixedUnit($"{BandLife.WorldSeed}|jfk-memorial|{Label.labelId}") * 50f);
					Label.cashReserves += payout;
					var report = EvaluateAndApplyOutcry(
						WorldEvents.JfkMemorialPitch1963Id,
						"Rushed JFK memorial acetate",
						OutcryCause.RushedDays | OutcryCause.PoorRecording | OutcryCause.BraggedProfit,
						CurrentWorldEventDate);
					message = $"The rush acetate moved fast (+${payout:F0} after ${WorldEvents.MemorialRushAcetateCost:F0} cut). {report.Summary}";
					return true;
				}
				if (choiceId == "careful_memorial") {
					if (Label.cashReserves < WorldEvents.MemorialCarefulCost) {
						message = $"Cutting a proper memorial single takes ${WorldEvents.MemorialCarefulCost:F0}.";
						return false;
					}
					OfficeExpense(WorldEvents.MemorialCarefulCost);
					Label.cashReserves += 95f;
					// None of the "done badly" flags hold -> zero outcry.
					var clean = EvaluateAndApplyOutcry(
						WorldEvents.JfkMemorialPitch1963Id,
						"Careful JFK memorial single",
						OutcryCause.None,
						CurrentWorldEventDate);
					message = $"You waited until after Monday and cut it straight. {clean.Summary}";
					return true;
				}
				message = "Left on the blotter.";
				return false;

			case WorldEvents.JfkMourningWeek1963Id:
				if (choiceId == "hold_release") {
					worldEvents.HeldMourningRelease = true;
					BumpHomeStationRapport(0.02f, 2);
					message = "You held the boxes by the door until Tuesday. The program directors noticed.";
				} else {
					worldEvents.HeldMourningRelease = false;
					BumpHomeStationRapport(-0.03f, 2);
					message = "You shipped anyway. Half the stations never took it out of the sleeve.";
				}
				return true;

			default:
				message = "Noted.";
				return false;
		}
	}

	// ── Shared Outcry evaluator ──────────────────────────────────────────────────────────────────────

	/// <summary>Shared backlash judgement for memorial records, topical records, protest songs, and scandals.
	/// 1) Was it done badly? If None, zero outcry.
	/// 2) Who minds? Weighted by real regional race/religion shares from BuyerPopulationCells1960.csv.
	/// 3) What do they already think of you? High reputation gets judged harder for cashing in.
	/// 4) Lands through existing state only: Label.reputation + regional station rapport + saved report.</summary>
	public OutcryReport EvaluateAndApplyOutcry(string eventId, string subject, OutcryCause causes, GameDate date) {
		var report = new OutcryReport {
			EventId = eventId,
			Subject = subject,
			Date = date,
			Causes = causes
		};

		if (causes == OutcryCause.None) {
			report.Summary = "No outcry followed.";
			worldEvents.Outcries.Add(report);
			return report;
		}

		// 1) Severity from how badly it was done.
		float badness = 0f;
		if (causes.HasFlag(OutcryCause.RushedDays)) badness += 0.35f;
		if (causes.HasFlag(OutcryCause.PoorRecording)) badness += 0.25f;
		if (causes.HasFlag(OutcryCause.WrongAct)) badness += 0.25f;
		if (causes.HasFlag(OutcryCause.LoudSleeve)) badness += 0.20f;
		if (causes.HasFlag(OutcryCause.BraggedProfit)) badness += 0.30f;
		badness = Math.Clamp(badness, 0.1f, 1.0f);

		// 3) Prior reputation multiplier: respected labels are forgiven less for a cynical cash-in.
		float rep = Label?.reputation ?? 0.3f;
		float priorWeight = 0.65f + rep * 0.70f;
		if (HasPlayerEverPaidPayola()) priorWeight *= 0.90f; // Known hustler slightly less shocking.

		// 2) Per-region care table using BuyerPopulationCells1960.csv shares.
		var shares = LoadRegionReligionShares();
		var regions = shares.Count > 0
			? shares
			: new Dictionary<string, RegionReligionShares>(StringComparer.Ordinal) {
				["eastcoast"] = new(1, 0.10, 0.38, 0.45),
				["greatlakes"] = new(1, 0.08, 0.32, 0.52),
				["deepsouth"] = new(1, 0.28, 0.08, 0.85),
				["westcoast"] = new(1, 0.06, 0.24, 0.50)
			};

		foreach (var kv in regions) {
			// Kennedy's approval ran strongest among Catholic and Black voters, softer in heavily Protestant Deep South.
			float care = (float)Math.Clamp(0.25 + kv.Value.CatholicShare * 1.15 + kv.Value.BlackShare * 0.95 - (kv.Key == "deepsouth" ? 0.15 : 0.0), 0.10, 1.25);
			float score = MathF.Round(badness * priorWeight * care, 3);
			report.RegionScores[kv.Key] = score;
			if (score >= 0.45f) report.FuriousRegions.Add(kv.Key);
			else if (score <= 0.28f) report.ForgivingRegions.Add(kv.Key);
		}

		// 4) Land through existing state: home region rapport + modest reputation hit.
		string homeRegion = Label?.homeRegion;
		float homeScore = homeRegion != null && report.RegionScores.TryGetValue(homeRegion, out float hs) ? hs : badness * priorWeight * 0.5f;
		float repPenalty = MathF.Round(Math.Clamp(homeScore * 0.06f, 0.01f, 0.09f), 3);
		report.NetPenalty = repPenalty;

		if (Label != null) {
			Label.reputation = Math.Max(0.05f, Label.reputation - repPenalty);
			BumpRegionStationRapport(homeRegion, -Math.Clamp(homeScore * 0.08f, 0.02f, 0.10f), 2);
			foreach (string furious in report.FuriousRegions.Where(r => r != homeRegion).Take(2))
				BumpRegionStationRapport(furious, -0.04f, 1);
		}

		string furiousText = report.FuriousRegions.Count > 0 ? $"Backlash strongest in {string.Join(", ", report.FuriousRegions.Take(2))}." : "Local jocks grumbled about the rush.";
		report.Summary = $"{furiousText} (−{repPenalty:F3} standing).";
		worldEvents.Outcries.Add(report);
		tradeNews.Add($"OUTCRY: {subject} — {report.Summary}");
		return report;
	}

	private void BumpRegionStationRapport(string regionId, float delta, int maxStations) {
		if (ChartManager.Instance == null || Label == null || string.IsNullOrEmpty(regionId)) return;
		var stations = (ChartManager.Instance.ReporterStationsInRegion(regionId) ?? Array.Empty<RadioStation>())
			.Where(s => s?.rt != null)
			.OrderBy(s => MixedUnit($"{BandLife.WorldSeed}|outcry-stn|{Label.labelId}|{s.stationId}"))
			.Take(maxStations);
		foreach (var s in stations) {
			float cur = s.rt.labelRapport.GetValueOrDefault(Label.labelId, 0f);
			s.rt.labelRapport[Label.labelId] = Math.Clamp(cur + delta, -1f, 1f);
		}
	}
}
