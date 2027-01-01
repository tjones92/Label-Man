using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>An act's standing in one town from repeated good nights (LiveTouringDirective.md §4.8).</summary>
public sealed class TownStronghold {
	public int GoodNights { get; set; }
	public int LastDay { get; set; }
	public bool Headlined { get; set; }
}

/// <summary>A late-sixties regional promoter's memory of the label.</summary>
public sealed class RegionalPromoterStanding {
	public string PlaceId { get; set; }
	public string Name { get; set; }
	public string Room { get; set; }
	public float Goodwill { get; set; } = .5f;
	public int TimesBurned { get; set; }
	public int GoodShows { get; set; }
}

/// <summary>The label's own touring machine (§6): expensive, late, and full of real trade-offs.</summary>
public sealed class LabelMachine {
	public bool ManagementDesk { get; set; }
	public bool BookingDesk { get; set; }
	public bool PrepProgram { get; set; }
	public bool OwnRevue { get; set; }
	public bool RevueUsesOutsideAgent { get; set; }
	public float AgencyFrost { get; set; }
	public List<string> ManagedArtistIds { get; set; } = new();
	public List<string> PreppedArtistIds { get; set; } = new();
	public string RevueHeadlinerId { get; set; }
	public List<string> RevueOpenerIds { get; set; } = new();
	public int LastAuditCheckDay { get; set; } = -1;
}

/// <summary>
/// LiveTouringDirective.md Phase 7 (--late-sixties): smooth era change (1965–69), regional promoters with memory,
/// town strongholds &amp; ballroom weekends, larger crews, album-act touring, and the label's own machine (management desk
/// with tour veto at legal/audit risk, booking desk with agency frost, preparation program, and revue). Player acts only.
/// </summary>
public partial class PlayerDesk {
	/// <summary>Signing an act to the management desk, or vetoing a tour.</summary>
	public const int ManagementWordMinutes = 20;

	private readonly Dictionary<string, TownStronghold> strongholds = new(StringComparer.Ordinal);
	private readonly Dictionary<string, RegionalPromoterStanding> regionalPromoters = new(StringComparer.Ordinal);
	private LabelMachine machine = new();

	public LabelMachine Machine => machine;
	public bool ManagesAct(string artistId) => BandLife.LateSixties && machine.ManagementDesk && artistId != null && machine.ManagedArtistIds.Contains(artistId);
	public bool PrepsAct(string artistId) => BandLife.LateSixties && machine.PrepProgram && artistId != null && machine.PreppedArtistIds.Contains(artistId);

	public int StrongholdNights(string artistId, string placeId) =>
		strongholds.TryGetValue(artistId + "|" + placeId, out var s) ? s.GoodNights : 0;

	public RegionalPromoterStanding RegionalPromoterFor(string placeId) {
		if (string.IsNullOrEmpty(placeId)) return null;
		if (!regionalPromoters.TryGetValue(placeId, out var p)) {
			var info = LateSixtiesRules.RegionalPromoter(placeId, TimeManager.Instance?.CurrentDate ?? GameDate.StartDate);
			regionalPromoters[placeId] = p = new RegionalPromoterStanding { PlaceId = placeId, Name = info.Name, Room = info.Room };
		}
		return p;
	}

	/// <summary>True when an act has an LP out inside a year — lets FM/album bands work steadily without a hit single (§4.8).</summary>
	private bool HasRecentAlbum(SimulatedArtist a) => ChartManager.Instance?.GetRecordsForLabel(Label?.labelId ?? "")
		?.Any(r => r.baseRecord?.artistId == a.artistId && r.baseRecord.format == ReleaseFormat.Album && r.weeksSinceRelease <= 52) == true;

	/// <summary>Strongholds and regional promoter memory updated after a night is played.</summary>
	private void LateSixtiesAfterDate(SimulatedArtist a, Tour t, TourDate date, float quality, int day, int year) {
		if (!BandLife.LateSixties || a == null || date == null) return;
		var people = a.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
		float tight = MusicianWorkService.Tightness(a);
		float avgSkill = people.Count > 0 ? people.Average(m => m.instrumentalSkill) : .5f;
		bool thin = LateSixtiesRules.ThinActPunished(t.SetMinutes, tight, avgSkill);

		string key = a.artistId + "|" + date.PlaceId;
		if (thin) {
			t.WeekNotes.Add($"A {t.SetMinutes}-minute set stretched them thin in {TourTown(date.PlaceId)}.");
			if (t.Kind == TourKind.BallroomWeekend) {
				var rp = RegionalPromoterFor(date.PlaceId);
				if (rp != null) rp.Goodwill = Math.Max(0f, rp.Goodwill - .05f);
			}
		} else if (quality >= .58f) {
			if (!strongholds.TryGetValue(key, out var sh)) strongholds[key] = sh = new TownStronghold();
			sh.GoodNights++; sh.LastDay = day;
			if (t.Kind == TourKind.BallroomWeekend) sh.Headlined = true;
			var rp = RegionalPromoterFor(date.PlaceId);
			if (rp != null && t.Kind == TourKind.BallroomWeekend) {
				rp.GoodShows++;
				rp.Goodwill = Math.Min(1f, rp.Goodwill + .06f);
			}
			if (LateSixtiesRules.StrongholdWord(sh.GoodNights) is { } word && sh.GoodNights is 3 or 6)
				t.WeekNotes.Add($"{TourTown(date.PlaceId)} is {word}.");
		}
	}

	/// <summary>Called weekly from MusicianWorkAtDawn: prep program growth/pushback, revue overhead, and audit/impostor risk.</summary>
	private void LateSixtiesAtDawn(int day, int year) {
		if (!BandLife.LateSixties || Label == null || day % 7 != 0) return;

		// Preparation program (Motown ITMI style): helps green/receptive acts, suffocates proud ones.
		if (machine.PrepProgram) {
			float cost = LateSixtiesRules.PrepWeeklyCost;
			if (Label.cashReserves >= cost) {
				OfficeExpense(cost);
				foreach (string id in machine.PreppedArtistIds.ToList()) {
					var a = ArtistManager.Instance?.GetArtist(id);
					if (a == null || a.labelId != Label.labelId) { machine.PreppedArtistIds.Remove(id); continue; }
					var active = a.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).ToList();
					if (active.Count == 0) continue;
					MusicianWorkService.Credit(a, active, WorkKind.Rehearsal, 4f, year, RehearsalFocus.TightenSet);
					foreach (var m in active) {
						if (m.ego > .65f) AddTrust(m, -.015f);
						else m.stagePresence = Math.Min(m.ceilingStage > 0f ? Math.Max(m.ceilingStage, m.formationStage) : 1f, m.stagePresence + .003f);
					}
				}
			}
		}

		// Own revue: bus, insurance, wages. Openers ride on the star; the star notices.
		if (machine.OwnRevue) {
			float cost = LateSixtiesRules.RevueWeeklyCost;
			if (Label.cashReserves >= cost) {
				OfficeExpense(cost);
				var star = machine.RevueHeadlinerId != null ? ArtistManager.Instance?.GetArtist(machine.RevueHeadlinerId) : null;
				if (star != null && machine.RevueOpenerIds.Count > 0)
					foreach (var m in star.members.Where(m => m.isActive)) AddTrust(m, -.005f * machine.RevueOpenerIds.Count);
			}
		}

		// Sitting on both sides of royalties (management + label) invites outside advice and audits (§6).
		if (machine.ManagementDesk && machine.ManagedArtistIds.Count > 0 && day - machine.LastAuditCheckDay >= 28) {
			machine.LastAuditCheckDay = day;
			foreach (string id in machine.ManagedArtistIds) {
				var a = ArtistManager.Instance?.GetArtist(id);
				if (a == null || a.labelId != Label.labelId) continue;
				if (BandLife.Chance($"mgmt-audit|{id}|{day}", .04f) && RoomForMatter()) {
					OpenMatter(new LegalMatter {
						Kind = MatterKind.Audit, Other = $"{a.stageName}'s outside lawyer", ArtistId = a.artistId,
						Cause = $"You manage {a.stageName} and collect their royalties at the same desk. Their lawyer asked to see the books.",
						Claim = "Accounting demanded on both the management commission and the record statements.",
						Principal = 150f, Demand = 150f, Exposure = 450f, Strength = .60f, Mood = .65f, DeadlineDay = day + 21
					}, "Legal");
					AddOfficePaper("Audit", $"{a.stageName}'s outside lawyer asked to examine both the management and royalty books.");
					break;
				}
			}
		}

		// Occasional impostor group using a hot act's name (§6 -> legal department).
		if (day % 28 == 0 && RoomForMatter()) {
			var hot = Roster.FirstOrDefault(a => a.isActive && RoadHeat(a).Heat >= 3);
			if (hot != null && BandLife.Chance($"impostor|{hot.artistId}|{day}", .05f) && !HasMatter(MatterKind.RivalUnit, artistId: hot.artistId)) {
				OpenMatter(new LegalMatter {
					Kind = MatterKind.RivalUnit, Other = "a regional booking agency", ArtistId = hot.artistId,
					Cause = $"Word came back of an impostor group playing Midwest dates under the name {hot.stageName}.",
					Claim = $"Stop the fake {hot.stageName} unit from working under your act's name.",
					Principal = 100f, Demand = 0f, Exposure = 250f, Strength = .80f, Mood = .70f, DeadlineDay = day + 21
				}, "Legal");
				AddOfficePaper("Impostor group", $"Someone is booking a fake {hot.stageName} unit on the road.");
			}
		}
	}

	// ---- Opening the in-house machine (§6) ----------------------------------------------------------------------

	public bool OpenManagementDesk(out string message) {
		if (!BandLife.LateSixties) { message = "That isn't available."; return false; }
		if (machine.ManagementDesk) { message = "Your management desk is already open."; return false; }
		if (Roster.Count(a => a.isActive) < LateSixtiesRules.MinRosterForMachine) {
			message = $"You need at least {LateSixtiesRules.MinRosterForMachine} active acts before promoters will deal with your own management desk."; return false;
		}
		if (Label.cashReserves < LateSixtiesRules.ManagementDeskSetup) {
			message = $"Setting up a management desk costs ${LateSixtiesRules.ManagementDeskSetup:N0}."; return false;
		}
		if (!Require(2, out message)) return false;
		Spend(2); OfficeExpense(LateSixtiesRules.ManagementDeskSetup);
		machine.ManagementDesk = true;
		message = $"Management desk open (${LateSixtiesRules.ManagementDeskSetup:N0}). You can sign acts under management — commission is yours, and so is the conflict of interest.";
		AddOfficePaper("Management desk", message); Note(message); Changed?.Invoke(); return true;
	}

	public bool SignManagement(SimulatedArtist a, out string message) {
		if (!BandLife.LateSixties || !machine.ManagementDesk || a == null || a.labelId != Label?.labelId) {
			message = "Open the management desk first."; return false;
		}
		if (machine.ManagedArtistIds.Contains(a.artistId)) { message = "You already manage them."; return false; }
		if (!RequireMinutes(ManagementWordMinutes, out message)) return false;
		SpendMinutes(ManagementWordMinutes);
		machine.ManagedArtistIds.Add(a.artistId);
		message = $"You sign a management agreement with {a.stageName}. You now sit on both sides of their royalty statements.";
		AddOfficePaper("Management", message); Note(message); Changed?.Invoke(); return true;
	}

	/// <summary>Real tour veto (§4.9): ONLY available when you manage the act under a signed contract. Still costs trust.</summary>
	public bool VetoTour(Tour t, out string message) {
		var a = t == null ? null : ArtistManager.Instance?.GetArtist(t.ArtistId);
		if (!BandLife.LateSixties || a == null || !ManagesAct(a.artistId)) {
			message = "An ordinary record contract gives you no veto over a tour. You have to manage the act."; return false;
		}
		if (t.Status is not (TourStatus.Offered or TourStatus.Booked)) { message = "There's no tour to stop."; return false; }
		if (!RequireMinutes(ManagementWordMinutes, out message)) return false;
		SpendMinutes(ManagementWordMinutes);
		if (t.Status == TourStatus.Booked) {
			t.Dates.RemoveAll(d => !d.Played && d.Day > SceneDay);
			var rp = RegionalPromoterFor(t.Dates.LastOrDefault()?.PlaceId ?? t.LastPlace);
			if (rp != null) { rp.TimesBurned++; rp.Goodwill = Math.Max(0f, rp.Goodwill - .15f); }
			t.Status = TourStatus.CutShort;
			ReturnUnspent(a, t);
		} else {
			t.Status = TourStatus.Refused;
		}
		t.Answer = $"You vetoed the tour under your management contract. {a.stageName} took it hard.";
		foreach (var m in a.members.Where(m => m.isActive)) AddTrust(m, -.12f);
		message = t.Answer;
		AddOfficePaper("Management veto", message);
		AddRemark(new ActRemark { ArtistId = a.artistId, Day = SceneDay, Source = RemarkSource.Road, From = "Office", Text = message });
		Note(message); Changed?.Invoke(); return true;
	}

	public bool OpenBookingDesk(out string message) {
		if (!BandLife.LateSixties) { message = "That isn't available."; return false; }
		if (machine.BookingDesk) { message = "Your booking desk is already open."; return false; }
		if (Roster.Count(a => a.isActive) < LateSixtiesRules.MinRosterForMachine) {
			message = $"You need at least {LateSixtiesRules.MinRosterForMachine} active acts to run your own booking desk."; return false;
		}
		if (Label.cashReserves < LateSixtiesRules.BookingDeskSetup) {
			message = $"Licensing and opening a booking desk costs ${LateSixtiesRules.BookingDeskSetup:N0}."; return false;
		}
		if (!Require(2, out message)) return false;
		Spend(2); OfficeExpense(LateSixtiesRules.BookingDeskSetup);
		machine.BookingDesk = true;
		machine.AgencyFrost = Math.Min(1f, machine.AgencyFrost + .35f);
		message = $"Booking desk open (${LateSixtiesRules.BookingDeskSetup:N0}). Outside agencies are cooler on your calls now.";
		AddOfficePaper("Booking desk", message); Note(message); Changed?.Invoke(); return true;
	}

	public bool OpenPrepProgram(out string message) {
		if (!BandLife.LateSixties) { message = "That isn't available."; return false; }
		if (machine.PrepProgram) { message = "Artist development is already running."; return false; }
		if (Label.cashReserves < LateSixtiesRules.PrepProgramSetup) {
			message = $"Setting up rehearsal, movement and a musical director costs ${LateSixtiesRules.PrepProgramSetup:N0}."; return false;
		}
		if (!Require(2, out message)) return false;
		Spend(2); OfficeExpense(LateSixtiesRules.PrepProgramSetup);
		machine.PrepProgram = true;
		message = $"Artist preparation program open (${LateSixtiesRules.PrepProgramSetup:N0}, ${LateSixtiesRules.PrepWeeklyCost:N0}/wk). Great for green acts; proud ones chafe.";
		AddOfficePaper("Artist development", message); Note(message); Changed?.Invoke(); return true;
	}

	public bool TogglePrepAct(SimulatedArtist a, out string message) {
		if (!BandLife.LateSixties || !machine.PrepProgram || a == null || a.labelId != Label?.labelId) {
			message = "Open the preparation program first."; return false;
		}
		if (machine.PreppedArtistIds.Remove(a.artistId)) {
			message = $"You took {a.stageName} out of the preparation program.";
		} else {
			machine.PreppedArtistIds.Add(a.artistId);
			message = $"You enrolled {a.stageName} in movement, clothes and rehearsal prep.";
		}
		Changed?.Invoke(); return true;
	}

	public bool LaunchRevue(SimulatedArtist headliner, List<SimulatedArtist> openers, bool useOutsideAgent, out string message) {
		if (!BandLife.LateSixties) { message = "That isn't available."; return false; }
		if (machine.OwnRevue) { message = "Your revue is already running."; return false; }
		if (Roster.Count(a => a.isActive) < LateSixtiesRules.MinRosterForRevue || headliner == null) {
			message = $"A revue needs a star and at least {LateSixtiesRules.MinRosterForRevue} active acts on the roster."; return false;
		}
		if (Label.cashReserves < LateSixtiesRules.RevueBusSetup) {
			message = $"Bus, insurance and band startup cost ${LateSixtiesRules.RevueBusSetup:N0}."; return false;
		}
		if (!Require(2, out message)) return false;
		Spend(2); OfficeExpense(LateSixtiesRules.RevueBusSetup);
		machine.OwnRevue = true;
		machine.RevueUsesOutsideAgent = useOutsideAgent;
		machine.RevueHeadlinerId = headliner.artistId;
		machine.RevueOpenerIds = openers?.Where(o => o != null && o.artistId != headliner.artistId).Select(o => o.artistId).Take(3).ToList() ?? new();
		message = $"Revue launched around {headliner.stageName} (${LateSixtiesRules.RevueBusSetup:N0}, ${LateSixtiesRules.RevueWeeklyCost:N0}/wk)"
			+ (useOutsideAgent ? ", booked through an outside agent." : ", booked in-house.");
		AddOfficePaper("Label revue", message); Note(message); Changed?.Invoke(); return true;
	}
}
