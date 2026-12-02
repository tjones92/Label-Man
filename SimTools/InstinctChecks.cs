using System;
using System.Linq;
using Godot;
using static PlayerDesk;

/// <summary>
/// Checks the founding budget, stepped costs, Gold Record spending, December awards and the save ledger.
///   --path . SimTools/InstinctChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Prints INSTINCT_CHECKS_PASS / _FAIL.
/// </summary>
public partial class InstinctChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	private static readonly PartyMemory Nothing = new() { Where = PartyWhere.Nothing, Who = PartyWho.Nothing, Brag = PartyBrag.Nothing, End = PartyEnd.Nothing };

	public override void _Ready() {
		try {
			var desk = PlayerDesk.Instance;
			Check(FoundingArchetypeData.All.Values.All(profile => InstinctVoices.Sum(voice => InstinctScore(profile.Instincts, voice)) == 10 &&
				InstinctVoices.All(voice => InstinctScore(profile.Instincts, voice) is >= 1 and <= 4)),
				"Every founding archetype starts with ten instinct points and no rank above four");
			Check(desk.FoundLabel("Instinct Checks", "detroit", FoundingArchetype.PromoMan, null, Nothing, out var message), "Found: " + message);
			OwnCopy(desk);
			Earned(desk);
			Spent(desk);
			NoPointWhenFull(desk);
			NoPointAfterSeizure(desk);
			SaveRoundTrip(desk);
			SuitGoldRecord(desk);
			GoldRecord(desk);
			GD.Print($"INSTINCT_CHECKS_PASS ({checks} checks)");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr("INSTINCT_CHECKS_FAIL: " + e.Message);
			GetTree().Quit(1);
		}
	}

	private void OwnCopy(PlayerDesk desk) {
		var table = FoundingArchetypeData.Get(FoundingArchetype.PromoMan).Instincts;
		Check(!ReferenceEquals(desk.BaseInstinctProfile, table), "The run's instincts are its own copy");
		int suit = table.TheSuit;
		desk.BaseInstinctProfile.TheSuit = suit + 1;
		Check(table.TheSuit == suit, "Raising the run's Suit leaves the archetype's table alone");
		desk.BaseInstinctProfile.TheSuit = suit;
		Check(desk.InstinctPoints == 0 && desk.InstinctLedger.Count == 0, "A new label starts with no points and no changes");
	}

	/// <summary>A December sitting in <paramref name="year"/>, rolled by Pay. Returns whether it rolled.</summary>
	private bool PaySitting(PlayerDesk desk, int year, GameDate? deadline = null) {
		var clock = TimeManager.Instance;
		desk.CloseLienSitting();
		desk.FoundLienForChecks(Nothing, LienHolder.Winters);
		var lien = desk.Lien;
		lien.Deadline = deadline ?? new GameDate(year + 1, 1, 1);
		lien.BarYear = year;
		clock.RestoreClock(lien.Deadline.AddDays(-10), 9);
		desk.Label.cashReserves = 50_000f;
		Check(desk.OpenLienSitting(out var m), $"{year}: the sitting opens: {m}");
		var pay = desk.LienSittingOptions(desk.ActiveSitting).First(o => o.verb == LienVerb.Pay);
		bool ok = desk.ChooseLienOption(desk.ActiveSitting, pay, out _) && lien.Extended;
		desk.CloseLienSitting();
		return ok;
	}

	private void Earned(PlayerDesk desk) {
		Check(PaySitting(desk, 1960) && desk.InstinctPoints == 1, "Rolling the 1960 lien earns one point");
		Check(PaySitting(desk, 1961) && desk.InstinctPoints == 2, "Rolling 1961 earns another; unspent points keep");
	}

	private void Spent(PlayerDesk desk) {
		var inst = desk.BaseInstinctProfile;
		int suit = inst.TheSuit;
		Check(desk.SpendInstinctPoint(ExecutiveVoice.Suit, out var m) && inst.TheSuit == suit + 1 && desk.InstinctPoints == 1, "A point raises the Suit by one: " + m);
		var change = desk.InstinctLedger.Last();
		Check(change.Voice == ExecutiveVoice.Suit && change.From == suit && change.To == suit + 1 && change.Why == "December point", "It's on the change ledger");
		int ear = inst.TheEar;
		inst.TheEar = InstinctPointCap;
		Check(!desk.SpendInstinctPoint(ExecutiveVoice.Ear, out var capped) && capped.Contains("gold record") && desk.InstinctPoints == 1, "A 5 takes no point: " + capped);
		inst.TheEar = ear;
		Check(!desk.SpendInstinctPoint(ExecutiveVoice.Street, out var shortfall) && shortfall.Contains("takes 2 points") &&
			desk.InstinctPoints == 1 && inst.TheStreet == 3, "Street 3 to 4 requires two points and cannot spend one");
		desk.SetInstinctPointsForChecks(2);
		Check(desk.SpendInstinctPoint(ExecutiveVoice.Street, out _) && inst.TheStreet == 4 && desk.InstinctPoints == 0,
			"Street 3 to 4 deducts two points and raises the base score");
		Check(!desk.SpendInstinctPoint(ExecutiveVoice.Fixer, out var none) && none.Contains("you have 0"), "With none left, nothing to spend");
		inst.TheSuit = suit; inst.TheStreet--;
	}

	private void NoPointWhenFull(PlayerDesk desk) {
		var inst = desk.BaseInstinctProfile;
		var before = (inst.TheEar, inst.TheStreet, inst.TheSuit, inst.TheFixer);
		inst.TheEar = inst.TheStreet = inst.TheSuit = inst.TheFixer = InstinctPointCap;
		Check(PaySitting(desk, 1962) && desk.InstinctPoints == 0, "With every instinct at 5, a rolled year earns nothing to spend");
		(inst.TheEar, inst.TheStreet, inst.TheSuit, inst.TheFixer) = before;
	}

	private void NoPointAfterSeizure(PlayerDesk desk) {
		Check(PaySitting(desk, 1962, new GameDate(1963, 4, 1)) && desk.InstinctPoints == 0, "The sitting after a seizure's three months isn't a year survived: no point");
	}

	private void SaveRoundTrip(PlayerDesk desk) {
		desk.SetInstinctPointsForChecks(2);
		var (points, ledger) = desk.CaptureInstinctsForChecks();
		desk.RestoreInstinctsForChecks(0, null);
		Check(desk.InstinctPoints == 0 && desk.InstinctLedger.Count == 0, "An older save has no points and no changes");
		desk.RestoreInstinctsForChecks(points, ledger);
		Check(desk.InstinctPoints == 2 && desk.InstinctLedger.Count == ledger.Count && desk.InstinctLedger[0].Voice == ExecutiveVoice.Suit, "Points and the ledger survive a save");
	}

	private void GoldRecord(PlayerDesk desk) {
		var chart = ChartManager.Instance;
		var artist = ArtistManager.Instance.GetAllArtists().First();
		var album = new Record {
			recordId = "instinct_checks_lp", title = "First Things First", artistId = artist.artistId,
			artistName = artist.stageName, primaryGenre = artist.primaryGenre, format = ReleaseFormat.Album,
			labelId = desk.Label.labelId, isPlayerOwned = true, releaseDate = TimeManager.Instance.CurrentDate
		};
		chart.ReleaseRecord(album);
		chart.GetRecordRuntimeData(album.recordId).peakPosition = 10;
		desk.ReadConvictionChartWeek(chart, TimeManager.Instance.CurrentDate);
		Check(desk.HasGoldInstinctFeat(ExecutiveVoice.Ear), "A player-label Top 10 LP earns the Ear feat");
		desk.BaseInstinctProfile.TheEar = 5;
		desk.SetInstinctPointsForChecks(0);
		Check(!desk.SpendInstinctPoint(ExecutiveVoice.Ear, out _), "The feat still needs a December point");
		desk.SetInstinctPointsForChecks(1);
		Check(desk.SpendInstinctPoint(ExecutiveVoice.Ear, out _) && desk.BaseScore(ExecutiveVoice.Ear) == 6 &&
			desk.InstinctPoints == 0 && desk.CaptureState().InstinctFeats.Earned.ContainsKey(ExecutiveVoice.Ear),
			"One point and the recorded feat buy Gold Record rank");
	}

	private void SuitGoldRecord(PlayerDesk desk) {
		const int year = 1963;
		Check(PaySitting(desk, year), "The qualifying year closed the sitting with Pay");
		for (int month = 2; month <= 12; month++) desk.CloseInstinctProfitMonth(new GameDate(year, month, 1), 3_000f);
		desk.CloseInstinctProfitMonth(new GameDate(year + 1, 1, 1), 3_000f);
		desk.CloseInstinctFeatYear(new GameDate(year + 1, 1, 1));
		Check(desk.HasGoldInstinctFeat(ExecutiveVoice.Suit), "Twelve profitable months and a paid sitting earn the Suit feat");
	}
}
