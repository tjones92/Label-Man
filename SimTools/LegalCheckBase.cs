using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What the legal check scenes share: a founded label, an act, records set to a given sale, and days that pass.</summary>
public abstract partial class LegalCheckBase : Node {
	private int checks;
	protected PlayerDesk desk;
	protected TimeManager clock;
	protected string message;
	protected virtual string City => "detroit";
	protected abstract string Tag { get; }
	protected abstract void Run();

	protected void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	protected static bool Near(float a, float b, float by = .02f) => Math.Abs(a - b) < by;
	protected int Today => LocalSceneRoomService.Day(clock.CurrentDate);
	protected LegalMatter M(int number) => desk.Matter(number);

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			desk = PlayerDesk.Instance; clock = TimeManager.Instance;
			Check(desk.FoundLabel("Legal Checks", City, out message), message);
			desk.DismissLienMorning();
			NextDay();
			Run();
			GD.Print($"{Tag}_PASS ({checks})");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr($"{Tag}_FAIL after {checks}: " + e);
			GetTree().Quit(1);
		}
	}

	/// <summary>A night, with the bank topped up to <paramref name="floor"/> so ordinary bills never end the check.</summary>
	protected void NextDay(float floor = 3000f) {
		desk.Label.cashReserves = Math.Max(desk.Label.cashReserves, floor);
		clock.EndDay();
		if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
	}
	protected void Days(int n) { for (int i = 0; i < n; i++) NextDay(); }
	protected void Until(Func<bool> done, int most, string what) { for (int i = 0; i < most && !done(); i++) NextDay(); if (!done()) throw new InvalidOperationException($"not within {most} days: {what}"); }
	protected void Morning() {
		while (LocalSceneRoomService.Date(Today).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || PeriodHolidays.TradeClosed(clock.CurrentDate)) NextDay();
		clock.RestoreClock(clock.CurrentDate, 9);
	}
	protected void Jump(GameDate date) => clock.RestoreClock(date, 9);

	protected SimulatedArtist Sign(int skip = 0, Func<SimulatedArtist, bool> which = null) {
		var act = ArtistManager.Instance.GetAllArtists().Where(a => a.isActive && string.IsNullOrEmpty(a.labelId) && (which == null || which(a))).Skip(skip).First();
		int year = clock.CurrentDate.year;
		desk.Label.maxRosterSize = Math.Max(desk.Label.maxRosterSize, desk.Label.roster.Count + 2);
		desk.Label.SignArtist(act, year, new ContractTermSheet(0f, .04f, 5, 0, true, false, 0f, act.manager, act.managerName, ""));
		ArtistManager.Instance.SignArtist(act, desk.Label.labelId, year);
		return act;
	}

	/// <summary>The player's save doesn't hold the rest of the world, so an act that left before <see cref="Back"/> is put back by hand.</summary>
	protected SimulatedArtist Reseat(string id) {
		var act = ArtistManager.Instance.GetArtist(id);
		if (act.labelId == desk.Label.labelId && desk.Label.roster.Contains(act)) return act;
		ArtistManager.Instance.DropArtist(act, clock.CurrentDate.year, CompetitorManager.Instance.GetLabel(act.labelId), ArtistDropReason.Voluntary);
		desk.Label.roster.RemoveAll(a => a.artistId == id);
		desk.Label.SignArtist(act, clock.CurrentDate.year, new ContractTermSheet(0f, .04f, 5, 0, true, false, 0f, act.manager, act.managerName, ""));
		ArtistManager.Instance.SignArtist(act, desk.Label.labelId, clock.CurrentDate.year);
		return act;
	}

	protected RecordRuntimeData Rec(string id) => desk.ReleasedRecords.First(r => r.baseRecord.recordId == id);

	protected Record Release(SimulatedArtist act, string id, string title, int sold = 0, Action<Record> shape = null) {
		var record = new Record { recordId = id, title = title, artistId = act.artistId, artistName = act.stageName, labelId = desk.Label.labelId, format = ReleaseFormat.Single,
			primaryGenre = act.primaryGenre, hookStrength = .5f, productionQuality = .5f, originality = .6f, publishingControl = PublishingControlType.PublicDomain };
		shape?.Invoke(record);
		Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, record, 0f, 0f, clock.CurrentDate), $"released “{title}”");
		if (sold > 0) Rec(id).totalUnitsSold = sold;
		return record;
	}

	/// <summary>Runs days until this kind of folder is on the desk, opening the envelope the morning it comes.</summary>
	protected LegalMatter Arrive(MatterKind kind, int most = 40) {
		Until(() => desk.Legal.Matters.Any(m => m.Kind == kind && m.Stage != MatterStage.Closed), most, $"a {kind} matter");
		var m = desk.Legal.Matters.Last(x => x.Kind == kind);
		Until(() => desk.MatterKnown(m) || desk.UnopenedLetters.Any(l => l.Item == m.LetterItem), 8, "its letter");
		Morning();
		if (desk.UnopenedLetters.FirstOrDefault(l => l.Item == m.LetterItem) is { } letter) desk.OpenLetter(letter);
		Check(desk.MatterKnown(m) && !string.IsNullOrEmpty(m.Cause) && !string.IsNullOrEmpty(m.Claim), $"{kind} from {m.Other}, ${m.Demand:N2}. Cause: {m.Cause}");
		return m;
	}

	private PlayerSaveData kept; private GameDate keptDate; private Dictionary<string, long> keptSales;
	protected void Keep() { kept = desk.CaptureState(); keptDate = clock.CurrentDate; keptSales = desk.ReleasedRecords.ToDictionary(r => r.baseRecord.recordId, r => (long)r.totalUnitsSold); }
	protected void Back(float cash = 3000f) {
		clock.RestoreClock(keptDate, 9);
		if (!desk.RestoreState(kept, out message)) throw new InvalidOperationException(message);
		desk.Label.cashReserves = cash;
		foreach (var (id, sold) in keptSales) if (desk.ReleasedRecords.FirstOrDefault(r => r.baseRecord.recordId == id) is { } rec) rec.totalUnitsSold = (int)sold;
	}
}
