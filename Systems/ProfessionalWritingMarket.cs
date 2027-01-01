using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Finite writing capacity, dated access and paid assignments. All randomness is keyed;
/// quotes use public reputation and workload, never the hidden quality of the song being sold.</summary>
public static class ProfessionalWritingMarket {
	public static readonly bool Enabled = SimulationArguments.Get().Contains("--professional-writing-market");
	public const string PlannedSwitch = "--writing-market-planned-assignments", DeliverySwitch = "--writing-market-delivery-offers";
	public static readonly bool PlannedAssignmentsEnabled = SimulationArguments.Get().Contains(PlannedSwitch);
	public static readonly bool DeliveryOffersEnabled = SimulationArguments.Get().Contains(DeliverySwitch);
	public const string ReminderSwitch = "--writing-market-plan-reminders";
	public static readonly bool PlanRemindersEnabled = SimulationArguments.Get().Contains(ReminderSwitch);
	public static event Action<int, string, string, int, int, string, string, string, string> OnPlanReminderAudit;
	public const int ContractWeeks = 12, BillingWeeks = 4, LicenseHoldWeeks = 12, PriorityWeeks = 2;
	public static ProfessionalWritingMarketState State { get; private set; }
	public static int Week => Math.Max(State?.LastWeek ?? 0, ChartManager.Instance?.GetCurrentChartWeek() ?? 0);
	private static IReadOnlyList<ProfessionalSongwriter> Writers => CompositionCatalogService.ProfessionalWriters;
	private static ProfessionalSongwriter Writer(string id) => CompositionCatalogService.GetProfessionalWriter(id);
	private static float Unit(string key) => RepertoireTaxonomy.Unit(BandLife.WorldSeed + "|writing-market|" + key);
	internal static float AccessOrder(string artistId, int week) => Unit("access-order|" + week + "|" + artistId);
	private static bool Active(ProfessionalSongwriter w, int year) => w != null && year >= w.activeStartYear && year <= w.activeEndYear;
	public static string SupplierId(string writerId) {
		var writer = Writer(writerId);
		return writer != null && !string.IsNullOrEmpty(writer.teamPartnerId) && Writer(writer.teamPartnerId)?.teamPartnerId == writerId &&
			string.CompareOrdinal(writer.teamPartnerId, writerId) < 0 ? writer.teamPartnerId : writerId;
	}
	public static string SupplierFor(SongComposition song) => SupplierId(song?.credits.FirstOrDefault(c => c.writerType == WriterEntityType.ProfessionalSongwriter)?.writerId);
	private static IEnumerable<ProfessionalSongwriter> Members(string id) {
		var writer = Writer(id);
		if (writer == null) yield break;
		yield return writer;
		var partner = Writer(writer.teamPartnerId);
		if (partner?.teamPartnerId == id) yield return partner;
	}
	private static bool ActiveSupplier(string id, int year) {
		var lead = Writer(id);
		if (!Active(lead, year)) return false;
		var partner = Writer(lead.teamPartnerId);
		return partner?.teamPartnerId != id || Active(partner, year);
	}
	private static string PartnershipKey(string label, string artist, string writer) => label + "|" + artist + "|" + writer;
	private static ProfessionalWritingPartnership Partnership(string label, string artist, string writer, bool create = false) {
		if (State == null || writer == null) return null;
		string key = PartnershipKey(label, artist, writer);
		if (!State.Partnerships.TryGetValue(key, out var p) && create)
			State.Partnerships[key] = p = new ProfessionalWritingPartnership { LabelId = label, ArtistId = artist, WriterId = writer };
		return p;
	}
	public static string SupplierName(string id) => string.Join(" & ", Members(SupplierId(id)).Select(w => w.name));
	private static WritingContract Contract(string writer, int week) {
		if (State == null || writer == null) return null;
		EnsureIndexes();
		if (!activeContractsByWriter.TryGetValue(writer, out var list)) return null;
		for (int i = list.Count - 1; i >= 0; i--) {
			var c = list[i];
			if (!c.Ended && c.StartWeek <= week && week < c.EndWeek) return c;
		}
		return null;
	}
	public static WritingContract ContractFor(string writer, string label) {
		var c = Contract(SupplierId(writer), Week);
		return c?.LabelId == label ? c : null;
	}

	internal static void Initialize(int year) {
		if (PlanRemindersEnabled && (!PlannedAssignmentsEnabled || !DeliveryOffersEnabled || !LabelReleaseProgramme.MaterialSearchEnabled))
			throw new InvalidOperationException("Plan reminders require planned assignments, delivery offers and anticipatory material search.");
		if ((PlannedAssignmentsEnabled || DeliveryOffersEnabled) && (!Enabled || !ReleaseJudgement.Selecting) ||
			PlannedAssignmentsEnabled && !LabelReleaseProgramme.AllocationEnabled)
			throw new InvalidOperationException("Writing workflow experiments require the market and perceived/fit repertoire selection; planned assignments also require a release slate.");
		State = Enabled ? new ProfessionalWritingMarketState { PlannedAssignments = PlannedAssignmentsEnabled, DeliveryOffers = DeliveryOffersEnabled,
			PlanReminders = PlanRemindersEnabled, Reminders = PlanRemindersEnabled ? new List<WritingPlanReminder>() : null } : null;
		if (!Enabled) return;
		foreach (var writer in Writers.OrderBy(w => w.writerId, StringComparer.Ordinal)) {
			string id = SupplierId(writer.writerId);
			if (State.Suppliers.ContainsKey(id)) continue;
			State.Suppliers[id] = new WritingSupplier { WriterId = id,
				Reputation = Math.Clamp(.3f + .025f * Math.Max(0, year - writer.activeStartYear) + .25f * Unit(id + "|reputation"), .2f, .8f),
				NextWritingWeek = 1 + (int)(Unit(id + "|opening-capacity") * 5) };
		}
		foreach (var song in CompositionCatalogService.AllSongs.Where(s => s.originKind == SongOriginKind.ProfessionalOffice)) {
			string id = SupplierFor(song);
			if (id != null && State.Suppliers.ContainsKey(id)) SetDemo(song.songId, new WritingDemo { SongId = song.songId, WriterId = id });
		}
	}

	public static void RequireSaved(ProfessionalWritingMarketState saved) {
		if ((saved != null) != Enabled || saved != null && (saved.Version != 1 || saved.PlannedAssignments != PlannedAssignmentsEnabled || saved.DeliveryOffers != DeliveryOffersEnabled || saved.PlanReminders != PlanRemindersEnabled || PlanRemindersEnabled && saved.Reminders == null))
			throw new InvalidOperationException("Resume with the saved writing-market and workflow switches. Start a new world to change writing-market policy.");
	}
	internal static void Restore(ProfessionalWritingMarketState saved) { RequireSaved(saved); State = saved; }

	private static bool Affordable(AILabel label, float fee) {
		float? cash = null;
		return Affordable(label, fee, ref cash);
	}
	private static bool Affordable(AILabel label, float fee, ref float? cash) {
		if (label?.IsActive != true || !float.IsFinite(fee) || fee < 0) return false;
		cash ??= label.cashReserves - (label.isPlayerOwned ? 0 : EconomicLabelLifecycle.CommitmentReserve(label, false));
		return cash.Value >= fee;
	}
	private static void Pay(AILabel label, float fee) {
		if (CompetitorManager.Instance != null) CompetitorManager.Instance.RecordExpense(label, fee, LabelCashKind.OtherOperating);
		else { LabelCompanyAccounts.ChangeCash(label, -fee, LabelCashKind.OtherOperating); label.monthlyExpenses += fee; }
	}
	// Pending orders per writer, counted in one pass over the order book for callers that price every supplier.
	private static float Rate(string writer, bool commission, Dictionary<string, int> pending = null) {
		if (State == null || writer == null || !State.Suppliers.TryGetValue(writer, out var s)) return float.PositiveInfinity;
		// All inputs are observable career evidence or outstanding demand, independent of the song's true hook.
		int workload = pending != null ? pending.GetValueOrDefault(writer) : PendingOrdersForWriter(writer);
		float demand = Math.Min(1, s.Assignments / 20f);
		float fee = (commission ? 100 : 55) * (1 + 2.5f * s.Reputation + .5f * demand + .25f * workload);
		return (float)Math.Ceiling(fee / 5) * 5;
	}
	public static float LicenseFee(SongComposition song, AILabel label, SimulatedArtist artist) {
		if (!Enabled || State == null || song == null) return MaterialPreparationService.CommissionFee;
		if (ProfessionalSongBalance.RoyaltyLicences) return 0;
		if (State.Demos.TryGetValue(song.songId, out var d) && d.LabelId == label?.labelId && d.ArtistId == artist?.artistId &&
			d.Status is WritingDemoStatus.Licensed or WritingDemoStatus.Recorded && (d.Status == WritingDemoStatus.Recorded || d.HoldUntilWeek >= Week)) return 0;
		return Rate(SupplierFor(song), false);
	}
	private static WritingOffer Quote(AILabel label, SimulatedArtist artist, WritingSupplier s) {
		SimulationPerformanceProfiler.Count(SimulationPerformanceProfiler.Work.WriterQuotes);
		var c = Contract(s.WriterId, Week);
		var p = Partnership(label.labelId, artist.artistId, s.WriterId);
		float fee = Rate(s.WriterId, true, pendingOrdersByWriter);
		float convictionRate = label.isPlayerOwned ? PlayerDesk.Instance?.WriterConvictionRate(label) ?? 1f : 1f;
		return new WritingOffer { WriterId = s.WriterId, Name = SupplierName(s.WriterId), Reputation = s.Reputation,
			CommissionFee = fee * (c?.LabelId == label.labelId ? c.Kind == WritingContractKind.Exclusive ? .2f : .8f : 1f) * convictionRate,
			LicenseFee = ProfessionalSongBalance.RoyaltyLicences ? 0 : Rate(s.WriterId, false, pendingOrdersByWriter), PreferredRetainer = fee * .75f * convictionRate,
			ExclusiveRetainer = fee * 2.5f * convictionRate,
			DeliveryWeeks = Members(s.WriterId).Average(w => w.reliability) >= .65f ? 2 : 3,
			PreviousAssignments = p?.Assignments ?? 0, PreviousHits = p?.Hits ?? 0,
			Available = s.BusyUntilWeek <= Week && (c == null || c.LabelId == label.labelId || c.Kind != WritingContractKind.Exclusive) };
	}
	// A booking already knows its supplier. Reprice just that offer at every decision, since a
	// returning client can sign a retainer between choosing the writer and placing the order.
	internal static WritingOffer OfferFor(AILabel label, SimulatedArtist artist, string supplierId) {
		if (!Enabled || State == null || label == null || artist == null || supplierId == null ||
			!State.Suppliers.TryGetValue(supplierId, out var supplier) ||
			!ActiveSupplier(supplierId, TimeManager.Instance?.CurrentDate.year ?? 1960)) return null;
		EnsureIndexes();
		return Quote(label, artist, supplier);
	}
	public static IReadOnlyList<WritingOffer> Offers(AILabel label, SimulatedArtist artist) {
		if (!Enabled || State == null || label == null || artist == null) return Array.Empty<WritingOffer>();
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		EnsureIndexes();
		return State.Suppliers.Values.Where(s => ActiveSupplier(s.WriterId, year)).Select(s => Quote(label, artist, s))
			.OrderByDescending(o => Contract(o.WriterId, Week)?.LabelId == label.labelId)
			.ThenByDescending(o => o.PreviousHits * .25f + o.PreviousAssignments * .025f + Fit(o.WriterId, artist.primaryGenre) * .5f + o.Reputation * .2f + ActCollaborators.SupplierPreference(artist, o.WriterId, Week))
			.ThenBy(o => o.WriterId, StringComparer.Ordinal).ToArray();
	}
	/// <summary>
	/// The writer of <c>Offers(label, artist).FirstOrDefault(o => o.Available)</c>, found without pricing, naming and
	/// sorting every supplier: the same active-supplier filter, the same availability test, the same three sort keys
	/// (own contract first, then the partnership/fit/reputation score, then writer id) evaluated with the same
	/// expressions. Writer ids are unique, so the first offer of that stable sort is this scan's maximum. AI shortlists
	/// ask this once per empty professional pick; on the opening week (every act's first shortlist) the full Offers
	/// list cost ~5 s of the first day end.
	/// </summary>
	internal static string FirstAvailableOfferWriter(AILabel label, SimulatedArtist artist) {
		if (!Enabled || State == null || label == null || artist == null) return null;
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		string best = null;
		bool bestOwn = false;
		float bestScore = 0f;
		foreach (var s in State.Suppliers.Values) {
			if (!ActiveSupplier(s.WriterId, year)) continue;
			var c = Contract(s.WriterId, Week);
			if (!(s.BusyUntilWeek <= Week && (c == null || c.LabelId == label.labelId || c.Kind != WritingContractKind.Exclusive))) continue;
			var p = Partnership(label.labelId, artist.artistId, s.WriterId);
			int previousHits = p?.Hits ?? 0, previousAssignments = p?.Assignments ?? 0;
			float reputation = s.Reputation;
			bool own = c?.LabelId == label.labelId;
			float score = previousHits * .25f + previousAssignments * .025f + Fit(s.WriterId, artist.primaryGenre) * .5f + reputation * .2f + ActCollaborators.SupplierPreference(artist, s.WriterId, Week);
			if (best == null || own && !bestOwn ||
				own == bestOwn && (score > bestScore || score == bestScore && StringComparer.Ordinal.Compare(s.WriterId, best) < 0)) {
				best = s.WriterId; bestOwn = own; bestScore = score;
			}
		}
		return best;
	}
	private static float Fit(string writer, Genre genre) => Members(writer).Average(w => w.primaryGenre == genre ? 1f : w.secondaryGenre == genre ? .85f : .4f + .4f * w.versatility);

	// One read-only pass over a song pool. Compute the label's reserve on the first price check
	// and discard it before any booking or cash movement. The zero-fee gates still run per song.
	internal ref struct LicenseScreen {
		private readonly AILabel label;
		private readonly SimulatedArtist artist;
		private readonly int year, week;
		private float? availableCash;

		internal LicenseScreen(AILabel label, SimulatedArtist artist = null) {
			this.label = label;
			this.artist = artist;
			year = TimeManager.Instance?.CurrentDate.year ?? 1960;
			week = Week;
		}
		internal bool Allows(SongComposition song, bool hideRecorded = false) {
			if (!Enabled || song?.originKind != SongOriginKind.ProfessionalOffice || State == null) return true;
			if (label == null || !State.Demos.TryGetValue(song.songId, out var d) || d.Status == WritingDemoStatus.Shelved || song.originYear > year) return false;
			if (hideRecorded && d.Status == WritingDemoStatus.Recorded) return false;
			if (d.Status == WritingDemoStatus.Recorded || d.Status == WritingDemoStatus.Licensed && d.HoldUntilWeek >= week)
				return d.LabelId == label.labelId && (artist == null || d.ArtistId == artist.artistId);
			if (d.AvailableWeek > week || d.PriorityUntilWeek > week && d.LabelId != label.labelId ||
				d.ArtistId != null && d.HoldUntilWeek >= week && artist != null && d.ArtistId != artist.artistId) return false;
			float fee = ProfessionalSongBalance.RoyaltyLicences ? 0 : Rate(SupplierFor(song), false);
			return Affordable(label, fee, ref availableCash) ||
				ZeroFeeMaterialGate.Clears(label, fee) || MidTierHitActPackage.ClearsZeroFee(label, artist, fee);
		}
	}
	public static bool CanLicense(SongComposition song, AILabel label, SimulatedArtist artist = null) =>
		new LicenseScreen(label, artist).Allows(song);

	// The family catalogue grows throughout the decade. Most entries have already
	// been cut or shelved. Keep one bit per public position and only the sparse
	// exceptions for each owner. Never cache cash, placement, or the final answer.
	private sealed class PitchIndex {
		internal readonly IReadOnlyList<SongComposition> Pool;
		internal readonly int Count;
		private readonly ulong[] open;
		private readonly Dictionary<string, List<int>> reserved = new(StringComparer.Ordinal);

		internal PitchIndex(IReadOnlyList<SongComposition> pool, int week) {
			Pool = pool;
			Count = pool.Count;
			open = new ulong[(Count + 63) / 64];
			for (int i = 0; i < Count; i++) {
				var song = pool[i];
				if (song?.originKind == SongOriginKind.ProfessionalOffice) {
					if (!State.Demos.TryGetValue(song.songId, out var demo) || demo.Status == WritingDemoStatus.Shelved) continue;
					if (demo.LabelId != null && (demo.Status == WritingDemoStatus.Recorded ||
						demo.Status == WritingDemoStatus.Licensed && demo.HoldUntilWeek >= week)) {
						if (!reserved.TryGetValue(demo.LabelId, out var slots)) reserved.Add(demo.LabelId, slots = new());
						slots.Add(i);
						continue;
					}
				}
				open[i >> 6] |= 1UL << (i & 63);
			}
		}

		internal IEnumerable<SongComposition> Candidates(string labelId) {
			List<int> slots = null;
			if (labelId != null) reserved.TryGetValue(labelId, out slots);
			int next = 0, count = slots?.Count ?? 0;
			for (int w = 0; w < open.Length; w++) {
				ulong bits = open[w];
				while (next < count && (slots[next] >> 6) == w)
					bits |= 1UL << (slots[next++] & 63);
				while (bits != 0) {
					yield return Pool[(w << 6) + System.Numerics.BitOperations.TrailingZeroCount(bits)];
					bits &= bits - 1;
				}
			}
		}
	}
	private static readonly Dictionary<Genre, PitchIndex> pitchIndexes = new();
	private static int pitchWeek;

	// Within a week, new holds and recordings can only narrow access. LicenseScreen
	// checks them live. Expiration, replacement and world load rebuild the masks.
	internal static IEnumerable<SongComposition> PitchCandidates(IReadOnlyList<SongComposition> pool, Genre genre, AILabel label) {
		if (!Enabled || State == null || pool.Count < 64) return pool;
		EnsureIndexes();
		int week = Week;
		if (pitchWeek != week) { pitchWeek = week; pitchIndexes.Clear(); }
		if (!pitchIndexes.TryGetValue(genre, out var index) || !ReferenceEquals(index.Pool, pool) || index.Count != pool.Count)
			pitchIndexes[genre] = index = new PitchIndex(pool, week);
		return index.Candidates(label?.labelId);
	}

	public static IReadOnlyList<SongComposition> Visible(IReadOnlyList<SongComposition> pool, AILabel label, SimulatedArtist artist = null,
			Genre? catalogueGenre = null) {
		if (!Enabled || State == null || pool == null) return pool;
		if (pool.Count == 0) return Array.Empty<SongComposition>();
		using var timing = SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.ProfessionalVisibility);
		SimulationPerformanceProfiler.Count(SimulationPerformanceProfiler.Work.VisibilityEntries, pool.Count);
		var screen = new LicenseScreen(label, artist);
		List<SongComposition> result = null;
		var candidates = catalogueGenre.HasValue ? PitchCandidates(pool, catalogueGenre.Value, label) : pool;
		foreach (var song in candidates) {
			if (screen.Allows(song, hideRecorded: true)) {
				result ??= new List<SongComposition>();
				result.Add(song);
			}
		}
		SimulationPerformanceProfiler.Count(SimulationPerformanceProfiler.Work.VisibilityAccepted, result?.Count ?? 0);
		return result == null ? Array.Empty<SongComposition>() : result;
	}
	// Runtime-only derived indexes over State, rebuilt whenever State is replaced (new world, restore, tests)
	// and kept in step at every mutation site. Never saved.
	private static ProfessionalWritingMarketState indexedFor;
	private static HashSet<WritingDemo> licensedDemos;
	private static Dictionary<string, HashSet<WritingDemo>> availableDemosByWriter;
	private static Dictionary<string, int> pendingOrdersByWriter;
	private static Dictionary<string, int> pendingOrdersByArtist;
	private static Dictionary<string, int> pendingOrdersByPlanId;
	private static Dictionary<string, int> pendingReminderOrdersByPlanId;
	private static Dictionary<string, int> latestOrderWeekByArtist;
	private static HashSet<(string SongId, string ArtistId)> deliveredOfferedPairs;
	private static List<WritingOrder> deliveredUnOfferedOrders;
	private static Dictionary<string, List<WritingContract>> activeContractsByWriter;
	private static List<WritingContract> nonEndedContracts;

	private static void EnsureIndexes() {
		if (ReferenceEquals(indexedFor, State) && licensedDemos != null) return;
		indexedFor = State;
		pitchIndexes.Clear();
		licensedDemos = new HashSet<WritingDemo>();
		availableDemosByWriter = new Dictionary<string, HashSet<WritingDemo>>(StringComparer.Ordinal);
		pendingOrdersByWriter = new Dictionary<string, int>(StringComparer.Ordinal);
		pendingOrdersByArtist = new Dictionary<string, int>(StringComparer.Ordinal);
		pendingOrdersByPlanId = new Dictionary<string, int>(StringComparer.Ordinal);
		pendingReminderOrdersByPlanId = new Dictionary<string, int>(StringComparer.Ordinal);
		latestOrderWeekByArtist = new Dictionary<string, int>(StringComparer.Ordinal);
		deliveredOfferedPairs = new HashSet<(string, string)>();
		deliveredUnOfferedOrders = new List<WritingOrder>();
		activeContractsByWriter = new Dictionary<string, List<WritingContract>>(StringComparer.Ordinal);
		nonEndedContracts = new List<WritingContract>();
		if (State == null) return;
		foreach (var d in State.Demos.Values) {
			if (d.Status == WritingDemoStatus.Licensed) licensedDemos.Add(d);
			else if (d.Status == WritingDemoStatus.Available && d.WriterId != null) AddAvailableDemo(d);
		}
		foreach (var o in State.Orders) {
			if (o.ArtistId != null) {
				if (!latestOrderWeekByArtist.TryGetValue(o.ArtistId, out int prev) || o.StartedWeek > prev)
					latestOrderWeekByArtist[o.ArtistId] = o.StartedWeek;
			}
			if (o.Status == WritingOrderStatus.Pending) {
				if (o.WriterId != null) pendingOrdersByWriter[o.WriterId] = pendingOrdersByWriter.GetValueOrDefault(o.WriterId) + 1;
				if (o.ArtistId != null) pendingOrdersByArtist[o.ArtistId] = pendingOrdersByArtist.GetValueOrDefault(o.ArtistId) + 1;
				if (o.ReleasePlanId != null) {
					pendingOrdersByPlanId[o.ReleasePlanId] = pendingOrdersByPlanId.GetValueOrDefault(o.ReleasePlanId) + 1;
					if (o.PlanReminder) pendingReminderOrdersByPlanId[o.ReleasePlanId] = pendingReminderOrdersByPlanId.GetValueOrDefault(o.ReleasePlanId) + 1;
				}
			} else if (o.Status == WritingOrderStatus.Delivered && !o.DeliveryOffered) {
				deliveredUnOfferedOrders.Add(o);
			}
			if (o.DeliveryOffered && o.SongId != null && o.ArtistId != null)
				deliveredOfferedPairs.Add((o.SongId, o.ArtistId));
		}
		foreach (var c in State.Contracts) {
			if (c.Ended) continue;
			nonEndedContracts.Add(c);
			if (c.WriterId == null) continue;
			if (!activeContractsByWriter.TryGetValue(c.WriterId, out var list))
				activeContractsByWriter[c.WriterId] = list = new List<WritingContract>();
			list.Add(c);
		}
	}
	private static HashSet<WritingDemo> LicensedDemos() { EnsureIndexes(); return licensedDemos; }
	private static void AddAvailableDemo(WritingDemo demo) {
		if (demo.WriterId == null) return;
		if (!availableDemosByWriter.TryGetValue(demo.WriterId, out var set))
			availableDemosByWriter[demo.WriterId] = set = new HashSet<WritingDemo>();
		set.Add(demo);
	}
	private static void RemoveAvailableDemo(WritingDemo demo) {
		if (demo.WriterId != null && availableDemosByWriter.TryGetValue(demo.WriterId, out var set)) set.Remove(demo);
	}
	private static void SetDemo(string songId, WritingDemo demo) {
		EnsureIndexes();
		pitchIndexes.Clear();
		if (State.Demos.TryGetValue(songId, out var prev)) {
			if (prev.Status == WritingDemoStatus.Licensed) licensedDemos.Remove(prev);
			else if (prev.Status == WritingDemoStatus.Available) RemoveAvailableDemo(prev);
		}
		State.Demos[songId] = demo;
		if (demo.Status == WritingDemoStatus.Licensed) licensedDemos.Add(demo);
		else if (demo.Status == WritingDemoStatus.Available) AddAvailableDemo(demo);
	}
	private static void SetStatus(WritingDemo demo, WritingDemoStatus status) {
		EnsureIndexes();
		if (demo.Status == status) return;
		if (status == WritingDemoStatus.Available) pitchIndexes.Clear();
		if (demo.Status == WritingDemoStatus.Licensed) licensedDemos.Remove(demo);
		else if (demo.Status == WritingDemoStatus.Available) RemoveAvailableDemo(demo);
		demo.Status = status;
		if (status == WritingDemoStatus.Licensed) licensedDemos.Add(demo);
		else if (status == WritingDemoStatus.Available) AddAvailableDemo(demo);
	}
	private static int PendingOrdersForWriter(string writerId) {
		if (writerId == null || State == null) return 0;
		EnsureIndexes();
		return pendingOrdersByWriter.GetValueOrDefault(writerId);
	}
	private static bool HasPendingOrderForArtist(string artistId) {
		if (artistId == null || State == null) return false;
		EnsureIndexes();
		return pendingOrdersByArtist.GetValueOrDefault(artistId) > 0;
	}
	private static bool HasRecentOrderForArtist(string artistId, int week) {
		if (artistId == null || State == null) return false;
		EnsureIndexes();
		return latestOrderWeekByArtist.TryGetValue(artistId, out int latest) && week - latest < 8;
	}
	private static void DecrementCount(Dictionary<string, int> dict, string key) {
		if (key == null || !dict.TryGetValue(key, out int count)) return;
		if (count <= 1) dict.Remove(key); else dict[key] = count - 1;
	}
	private static void IndexOrderAdded(WritingOrder order) {
		EnsureIndexes();
		if (order.ArtistId != null) {
			if (!latestOrderWeekByArtist.TryGetValue(order.ArtistId, out int prev) || order.StartedWeek > prev)
				latestOrderWeekByArtist[order.ArtistId] = order.StartedWeek;
		}
		if (order.Status == WritingOrderStatus.Pending) {
			if (order.WriterId != null) pendingOrdersByWriter[order.WriterId] = pendingOrdersByWriter.GetValueOrDefault(order.WriterId) + 1;
			if (order.ArtistId != null) pendingOrdersByArtist[order.ArtistId] = pendingOrdersByArtist.GetValueOrDefault(order.ArtistId) + 1;
			if (order.ReleasePlanId != null) {
				pendingOrdersByPlanId[order.ReleasePlanId] = pendingOrdersByPlanId.GetValueOrDefault(order.ReleasePlanId) + 1;
				if (order.PlanReminder) pendingReminderOrdersByPlanId[order.ReleasePlanId] = pendingReminderOrdersByPlanId.GetValueOrDefault(order.ReleasePlanId) + 1;
			}
		}
	}
	private static void IndexOrderLeavingPending(WritingOrder order) {
		EnsureIndexes();
		DecrementCount(pendingOrdersByWriter, order.WriterId);
		DecrementCount(pendingOrdersByArtist, order.ArtistId);
		if (order.ReleasePlanId != null) {
			DecrementCount(pendingOrdersByPlanId, order.ReleasePlanId);
			if (order.PlanReminder) DecrementCount(pendingReminderOrdersByPlanId, order.ReleasePlanId);
		}
	}
	internal static void MarkDeliveryOffered(WritingOrder order) {
		if (order == null) return;
		EnsureIndexes();
		order.DeliveryOffered = true;
		deliveredUnOfferedOrders.Remove(order);
		if (order.SongId != null && order.ArtistId != null)
			deliveredOfferedPairs.Add((order.SongId, order.ArtistId));
	}
	internal static SongComposition OwnedDelivery(AILabel label, SimulatedArtist artist) {
		if (!Enabled || State == null || label == null || artist == null) return null;
		// Earliest AvailableWeek, then ordinal SongId: the same pick as the former sort, independent of set order.
		WritingDemo best = null;
		foreach (var d in LicensedDemos()) {
			if (d.Status != WritingDemoStatus.Licensed || d.LabelId != label.labelId || d.ArtistId != artist.artistId ||
				d.HoldUntilWeek < Week || d.AvailableWeek > Week) continue;
			if (best == null || d.AvailableWeek < best.AvailableWeek ||
				d.AvailableWeek == best.AvailableWeek && string.CompareOrdinal(d.SongId, best.SongId) < 0) best = d;
		}
		return best == null ? null : CompositionCatalogService.GetSong(best.SongId);
	}
	public static bool TryLicense(SongComposition song, AILabel label, SimulatedArtist artist, out string message) {
		message = "";
		if (!Enabled || song?.originKind != SongOriginKind.ProfessionalOffice) return true;
		if (artist == null || artist.labelId != label?.labelId || !CanLicense(song, label, artist)) { message = "That song is no longer available to this act."; return false; }
		var existing = State.Demos[song.songId];
		if (existing.LabelId == label.labelId && existing.ArtistId == artist.artistId &&
			(existing.Status == WritingDemoStatus.Recorded || existing.Status == WritingDemoStatus.Licensed && existing.HoldUntilWeek >= Week)) {
			message = "This act already controls the first recording of this song."; return true;
		}
		float fee = LicenseFee(song, label, artist);
		if (fee > 0) Pay(label, fee);
		var demo = State.Demos[song.songId];
		State.Suppliers[demo.WriterId].LicenseFees += fee;
		bool first = demo.Status != WritingDemoStatus.Licensed && demo.Status != WritingDemoStatus.Recorded || demo.HoldUntilWeek < Week;
		demo.LabelId = label.labelId; demo.ArtistId = artist.artistId; demo.FeePaid += fee;
		if (demo.Status != WritingDemoStatus.Recorded) { SetStatus(demo, WritingDemoStatus.Licensed); demo.HoldUntilWeek = Week + LicenseHoldWeeks; }
		if (first) {
			Partnership(label.labelId, artist.artistId, demo.WriterId, true).Assignments++;
			State.Suppliers[demo.WriterId].Assignments++;
		}
		message = $"Licensed \"{song.title}\" for ${fee:N0}; first recording reserved for {LicenseHoldWeeks} weeks. Publishing stays with its current owner.";
		return true;
	}

	public static bool TryCommission(AILabel label, SimulatedArtist artist, string writerId, GameDate date, out WritingOrder order, out string message, string coWriterPersonId = null) {
		order = null; message = "No writing capacity is available right now.";
		if (!Enabled || State == null || artist == null || artist.labelId != label?.labelId ||
			coWriterPersonId != null && artist.members?.Any(m => m.isActive && m.personId == coWriterPersonId) != true ||
			HasPendingOrderForArtist(artist.artistId)) return false;
		writerId = SupplierId(writerId);
		var offer = OfferFor(label, artist, writerId);
		if (offer == null || !offer.Available || !ActiveSupplier(writerId, date.AddDays(offer.DeliveryWeeks * 7).year)) return false;
		if (!Affordable(label, offer.CommissionFee)) { message = $"The writing fee is ${offer.CommissionFee:N0}; available cash is too low."; return false; }
		Pay(label, offer.CommissionFee);
		order = new WritingOrder { Id = "writing-order-" + ++State.Sequence, WriterId = writerId, LabelId = label.labelId, ArtistId = artist.artistId,
			Genre = artist.primaryGenre, CoWriterPersonId = coWriterPersonId, StartedWeek = Week, DeliveryWeek = Week + offer.DeliveryWeeks, DueDate = date.AddDays(offer.DeliveryWeeks * 7), Fee = offer.CommissionFee };
		State.Orders.Add(order);
		IndexOrderAdded(order);
		var supplier = State.Suppliers[writerId]; supplier.BusyUntilWeek = order.DeliveryWeek; supplier.Assignments++;
		supplier.CommissionFees += order.Fee;
		var p = Partnership(label.labelId, artist.artistId, writerId, true); p.Assignments++; p.LastAssignmentWeek = Week;
		message = $"{offer.Name} will deliver a new song for {artist.stageName} by {order.DueDate.ToHeadlineString()} (${order.Fee:N0}). The fee pays for the work; it does not guarantee a usable song.";
		return true;
	}

	// Buying work is a production decision, not a side effect of every unsuccessful demo read.
	// Keep player bookings unrestricted; autonomous clients first use what they already paid for.
	internal static bool CanAiCommission(AILabel label, SimulatedArtist artist) {
		if (!Enabled || State == null || label == null || label.isPlayerOwned || artist == null ||
			OwnedDelivery(label, artist) != null ||
			HasPendingOrderForArtist(artist.artistId) || HasRecentOrderForArtist(artist.artistId, Week)) return false;
		return !PlannedAssignmentsEnabled || CommissionPlan(label, artist, 2) != null;
	}
	internal static bool EligibleCommissionPlan(ReleaseSlateItem item, AILabel label, SimulatedArtist artist, int week, int deliveryWeeks) =>
		item != null && label != null && artist != null && item.LabelId == label.labelId && item.ArtistId == artist.artistId &&
		item.ContractSequence == artist.contractSequence && item.Format == ReleaseFormat.Single && LabelReleaseProgramme.IsOpen(item) &&
		item.PreparedRecord == null && item.PreparedWeek == null && CompetitorManager.Instance?.IsPreparingProgrammeItem(item) != true &&
		item.ReadyWeek >= week + deliveryWeeks && item.ReadyWeek <= week + LabelReleaseProgramme.Horizon &&
		item.IntendedWeek >= week + deliveryWeeks &&
		item.MaterialSearch?.State is not (ProgrammeMaterialState.Pending or ProgrammeMaterialState.Ready);
	private static ReleaseSlateItem CommissionPlan(AILabel label, SimulatedArtist artist, int deliveryWeeks) =>
		CompetitorManager.Instance?.GetReleaseSlateForArtist(artist.artistId).Where(i => EligibleCommissionPlan(i, label, artist, Week, deliveryWeeks))
			.OrderBy(i => i.ReadyWeek).ThenBy(i => i.Id, StringComparer.Ordinal).FirstOrDefault();
	internal static void RememberPlanlessArrival(AILabel label, SimulatedArtist artist, int week) {
		if (!PlanRemindersEnabled || State?.Reminders == null || label == null || artist == null || week <= 0) return;
		if (CompetitorManager.Instance.GetReleaseSlateForArtist(artist.artistId).Any(i => i.LabelId == label.labelId && i.ArtistId == artist.artistId &&
			i.ContractSequence == artist.contractSequence && i.Format == ReleaseFormat.Single)) return;
		if (State.Reminders.Any(r => r.LabelId == label.labelId && r.ArtistId == artist.artistId && r.ContractSequence == artist.contractSequence && r.ExpiresWeek >= week)) return;
		State.Reminders.Add(new WritingPlanReminder { LabelId = label.labelId, ArtistId = artist.artistId, ContractSequence = artist.contractSequence,
			CreatedWeek = week, ExpiresWeek = week + 8 });
		OnPlanReminderAudit?.Invoke(week, label.labelId, artist.artistId, artist.contractSequence, week, "created", "no-matching-plan", null, null);
	}
	internal static void ReconsiderPlanReminders(AILabel label, GameDate date, int week) {
		if (!PlanRemindersEnabled || State?.Reminders == null || label == null) return;
		foreach (var reminder in State.Reminders.Where(r => r.LabelId == label.labelId && r.CreatedWeek < week && week <= r.ExpiresWeek)
			.OrderBy(r => r.ArtistId, StringComparer.Ordinal).ThenBy(r => r.CreatedWeek).ToArray()) {
			var artist = label.roster.FirstOrDefault(a => a.artistId == reminder.ArtistId);
			if (label.IsActive != true || label.isPlayerOwned || artist == null || artist.labelId != label.labelId || artist.contractSequence != reminder.ContractSequence ||
				!GenreSupplyService.IsEligibleExistingArtistForEnabledRelease(artist)) {
				State.Reminders.Remove(reminder);
				OnPlanReminderAudit?.Invoke(week, reminder.LabelId, reminder.ArtistId, reminder.ContractSequence, reminder.CreatedWeek, "discarded", "client-unavailable", null, null);
				continue;
			}
			var plan = CompetitorManager.Instance.GetReleaseSlateForArtist(artist.artistId).Where(i => !i.WritingReminderAttempted && !i.WritingReminderMaterialReviewed && i.MaterialSearch == null &&
				EligibleCommissionPlan(i, label, artist, Week, 2)).OrderBy(i => i.ReadyWeek).ThenBy(i => i.Id, StringComparer.Ordinal).FirstOrDefault();
			if (plan == null) continue;
			State.Reminders.Remove(reminder);
			plan.WritingReminderAttempted = true;
			if (CompetitorManager.Instance.PlanGenre(label, artist, date.year, plan) is { } proposal)
				artist = artist.ProjectView(proposal);
			string reason;
			string orderId = null;
			if (!AiRepertoireService.Acts.TryGetValue(artist.artistId, out var act)) reason = "untracked-repertoire";
			else if (act.Candidates.Count(c => c.Disposition == ShadowDisposition.Active) >= 2) reason = "candidate-count";
			else {
				var offer = OfferFor(label, artist, FirstAvailableOfferWriter(label, artist));
				if (offer == null) reason = "no-available-writer";
				else if (CommissionPlan(label, artist, offer.DeliveryWeeks)?.Id != plan.Id) reason = "delivery-plan-mismatch";
				else if (TryAiCommission(label, artist, offer.WriterId, date, out reason)) {
					var order = State.Orders[^1];
					order.PlanReminder = true;
					orderId = order.Id;
					if (order.Status == WritingOrderStatus.Pending && order.ReleasePlanId != null) {
						EnsureIndexes();
						pendingReminderOrdersByPlanId[order.ReleasePlanId] = pendingReminderOrdersByPlanId.GetValueOrDefault(order.ReleasePlanId) + 1;
					}
				}
			}
			OnPlanReminderAudit?.Invoke(week, label.labelId, artist.artistId, reminder.ContractSequence, reminder.CreatedWeek, "attempt", reason, plan.Id, orderId);
		}
	}
	// Read-only audit of the existing AI gates; it does not reserve or book anything.
	internal static (bool owned, bool pending, bool recent, WritingOffer offer, bool reserve, ReleaseSlateItem plan, bool deliveryActive, bool clientMatches) ObserveAiCommission(AILabel label, SimulatedArtist artist, GameDate date) {
		var offer = OfferFor(label, artist, FirstAvailableOfferWriter(label, artist));
		return (OwnedDelivery(label, artist) != null,
			HasPendingOrderForArtist(artist.artistId),
			HasRecentOrderForArtist(artist.artistId, Week),
			offer, offer != null && Affordable(label, offer.CommissionFee * 8),
			offer == null ? null : CommissionPlan(label, artist, offer.DeliveryWeeks),
			offer != null && ActiveSupplier(offer.WriterId, date.AddDays(offer.DeliveryWeeks * 7).year),
			label != null && label.IsActive && !label.isPlayerOwned && artist.labelId == label.labelId);
	}
	internal static bool AwaitingCommission(ReleaseSlateItem item) {
		if (!PlannedAssignmentsEnabled || State == null || item == null) return false;
		EnsureIndexes();
		return pendingOrdersByPlanId.GetValueOrDefault(item.Id) > 0;
	}
	internal static bool AwaitingReminderCommission(ReleaseSlateItem item) {
		if (!PlanRemindersEnabled || State == null || item == null) return false;
		EnsureIndexes();
		return pendingReminderOrdersByPlanId.GetValueOrDefault(item.Id) > 0;
	}
	internal static bool WasDeliveryOffered(string songId, string artistId) {
		if (!DeliveryOffersEnabled || State == null || songId == null || artistId == null) return false;
		EnsureIndexes();
		return deliveredOfferedPairs.Contains((songId, artistId));
	}
	internal static bool TryAiCommission(AILabel label, SimulatedArtist artist, string writerId, GameDate date) =>
		TryAiCommission(label, artist, writerId, date, out _);
	internal static bool TryAiCommission(AILabel label, SimulatedArtist artist, string writerId, GameDate date, out string reason) {
		reason = "invalid-client";
		if (!Enabled || State == null || label == null || label.isPlayerOwned || artist == null) return false;
		reason = "owned-delivery";
		if (OwnedDelivery(label, artist) != null) return false;
		reason = "pending-or-recent-order";
		if (HasPendingOrderForArtist(artist.artistId) || HasRecentOrderForArtist(artist.artistId, Week)) return false;
		reason = "no-plan-minimum-delivery";
		if (PlannedAssignmentsEnabled && CommissionPlan(label, artist, 2) == null) return false;
		var offer = OfferFor(label, artist, SupplierId(writerId));
		reason = "offer-unavailable";
		if (offer == null || !offer.Available) return false;
		reason = "cash-reserve";
		if (!Affordable(label, offer.CommissionFee * 8)) return false;
		var plan = PlannedAssignmentsEnabled ? CommissionPlan(label, artist, offer.DeliveryWeeks) : null;
		reason = "no-plan-delivery-time";
		if (PlannedAssignmentsEnabled && plan == null) return false;
		if (plan != null && CompetitorManager.Instance.PlanGenre(label, artist, date.year, plan) is { } proposal)
			artist = artist.ProjectView(proposal);
		reason = "booking-refused";
		if (!TryCommission(label, artist, writerId, date, out var order, out _)) return false;
		order.ReleasePlanId = plan?.Id;
		if (order.ReleasePlanId != null && order.Status == WritingOrderStatus.Pending) {
			EnsureIndexes();
			pendingOrdersByPlanId[order.ReleasePlanId] = pendingOrdersByPlanId.GetValueOrDefault(order.ReleasePlanId) + 1;
			if (order.PlanReminder) pendingReminderOrdersByPlanId[order.ReleasePlanId] = pendingReminderOrdersByPlanId.GetValueOrDefault(order.ReleasePlanId) + 1;
		}
		reason = "ordered";
		return true;
	}

	/// <summary>Why this supplier cannot take that contract from this label now, or null when only the money is left to settle.</summary>
	public static string ContractBlock(AILabel label, string writerId, WritingContractKind kind) {
		const string No = "This supplier cannot take that contract.";
		writerId = SupplierId(writerId);
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		EnsureIndexes();
		if (!Enabled || State == null || writerId == null || kind is not (WritingContractKind.Preferred or WritingContractKind.Exclusive) || label == null ||
			!State.Suppliers.ContainsKey(writerId) || !ActiveSupplier(writerId, year)) return No;
		if (Contract(writerId, Week) != null) return "They are already under contract.";
		if (nonEndedContracts.Count(c => c.LabelId == label.labelId && !c.Ended && c.EndWeek > Week) >= 2) return "A label can keep two writers on retainer, and you have two.";
		if (kind != WritingContractKind.Exclusive) return null;
		// Reserve only a minority of world capacity; one exclusive supplier per label.
		if (nonEndedContracts.Any(c => c.LabelId == label.labelId && !c.Ended && c.EndWeek > Week && c.Kind == kind)) return "You already have an exclusive writer.";
		return nonEndedContracts.Count(c => !c.Ended && c.EndWeek > Week && c.Kind == kind) >= Math.Max(1, State.Suppliers.Count / 4)
			? "No writer is taking exclusive work right now." : null;
	}
	public static bool TryContract(AILabel label, string writerId, WritingContractKind kind, out string message, bool convictionCounter = false) {
		message = ContractBlock(label, writerId, kind);
		if (message != null) return false;
		writerId = SupplierId(writerId);
		float fee = Rate(writerId, true) * (kind == WritingContractKind.Preferred ? .75f : 2.5f);
		float counterRate = 1f;
		if (label.isPlayerOwned && PlayerDesk.Instance is { } desk) {
			fee *= desk.WriterConvictionRate(label);
			if (convictionCounter && kind == WritingContractKind.Preferred && desk.StaffWriterArgument != null)
				counterRate = desk.StaffWriterCounterRate(writerId);
		}
		fee *= counterRate;
		if (!Affordable(label, fee)) { message = $"The retainer is ${fee:N0} every four weeks; available cash is too low."; return false; }
		Pay(label, fee);
		State.Suppliers[writerId].RetainerFees += fee;
		var contract = new WritingContract { WriterId = writerId, LabelId = label.labelId, Kind = kind, StartWeek = Week,
			EndWeek = Week + ContractWeeks, NextPaymentWeek = Week + BillingWeeks, Retainer = fee };
		State.Contracts.Add(contract);
		nonEndedContracts.Add(contract);
		if (!activeContractsByWriter.TryGetValue(writerId, out var wlist))
			activeContractsByWriter[writerId] = wlist = new List<WritingContract>();
		wlist.Add(contract);
		message = $"{SupplierName(writerId)}: {kind} for {ContractWeeks} weeks, ${fee:N0} every four weeks. " +
			(kind == WritingContractKind.Preferred ? "Two-week first refusal on new demos; discounted assignments." : "New writing capacity reserved; assignments still require delivery time.") + " Existing songs and publishing rights are excluded.";
		if (convictionCounter) message += counterRate < 1f ? " They agreed to a lower retainer." : " They kept the original quote.";
		return true;
	}

	public static float DemoRead(SongComposition song, AILabel label, string axis = "craft", float? scoutingAbility = null) {
		float truth = axis == "hook" ? song.commercialHook : song.GetCraftScore();
		float band = .18f - .12f * Math.Clamp(scoutingAbility ?? label.scoutingAbility, 0, 1);
		return Math.Clamp(truth + (Unit(label.labelId + "|" + song.songId + "|" + axis) * 2 - 1) * band, 0, 1);
	}
	internal static bool NeedsFirstRecordingLicense(SongComposition song) => Enabled && State != null && song != null &&
		State.Demos.TryGetValue(song.songId, out var d) && !d.Released;
	internal static void MarkReleased(string songId) {
		if (Enabled && State != null && songId != null && State.Demos.TryGetValue(songId, out var d)) d.Released = true;
	}
	private static void EndContract(WritingContract contract, int week) {
		EnsureIndexes();
		contract.Ended = true;
		nonEndedContracts.Remove(contract);
		if (contract.WriterId != null && activeContractsByWriter.TryGetValue(contract.WriterId, out var list))
			list.Remove(contract);
		if (contract.WriterId != null && availableDemosByWriter.TryGetValue(contract.WriterId, out var demos)) {
			foreach (var d in demos)
				if (d.LabelId == contract.LabelId) d.PriorityUntilWeek = Math.Min(d.PriorityUntilWeek, week);
		}
	}
	internal static void MarkRecorded(SongComposition song, string artistId) {
		if (!Enabled || State == null || song == null || !State.Demos.TryGetValue(song.songId, out var d) ||
			d.Status != WritingDemoStatus.Licensed || artistId != null && d.ArtistId != artistId) return;
		SetStatus(d, WritingDemoStatus.Recorded);
		Partnership(d.LabelId, d.ArtistId, d.WriterId, true).Recordings++;
	}
	internal static void ObserveChart(IEnumerable<RecordRuntimeData> chart) {
		if (!Enabled || State == null) return;
		foreach (var r in chart.Where(r => r.currentPosition >= 1 && r.currentPosition <= 40)) {
			var record = r.baseRecord;
			string writer = SupplierFor(CompositionCatalogService.GetSong(record.songId));
			if (writer == null || !State.Suppliers.TryGetValue(writer, out var s) || !State.ObservedHits.Add(record.recordId)) continue;
			s.Hits++; s.Reputation = Math.Min(1, s.Reputation + .025f);
			Partnership(record.labelId, record.artistId, writer, true).Hits++;
		}
	}

	public static void Deliver(GameDate date) {
		if (!Enabled || State == null) return;
		EnsureIndexes();
		foreach (var order in State.Orders.Where(o => o.Status == WritingOrderStatus.Pending && o.DueDate <= date).ToArray()) {
			var artist = ArtistManager.Instance?.GetArtist(order.ArtistId);
			var label = ChartManager.Instance?.GetLabelById(order.LabelId);
			if (label?.IsActive != true || artist?.labelId != order.LabelId || !ActiveSupplier(order.WriterId, date.year)) {
				IndexOrderLeavingPending(order);
				order.Status = WritingOrderStatus.Cancelled;
				continue;
			}
			var p = Partnership(order.LabelId, order.ArtistId, order.WriterId);
			var song = CompositionCatalogService.WriteOfficeSong(Writer(order.WriterId).publisherId, new[] { order.Genre }, date.year,
				order.WriterId, true, Math.Min(1, (p?.Recordings ?? 0) / 5f), artist.members?.FirstOrDefault(m => m.personId == order.CoWriterPersonId));
			IndexOrderLeavingPending(order);
			order.SongId = song.songId; order.Status = WritingOrderStatus.Delivered;
			if (!order.DeliveryOffered) deliveredUnOfferedOrders.Add(order);
			var delivered = new WritingDemo { SongId = song.songId, WriterId = order.WriterId, LabelId = order.LabelId, ArtistId = order.ArtistId,
				AvailableWeek = order.DeliveryWeek, HoldUntilWeek = order.DeliveryWeek + LicenseHoldWeeks, FeePaid = order.Fee, Status = WritingDemoStatus.Licensed };
			SetDemo(song.songId, delivered);
			if (DeliveryOffersEnabled && !label.isPlayerOwned) AiRepertoireService.OfferWritingDelivery(label, artist, order, date);
		}
	}

	internal static void Advance(int week, GameDate date) {
		if (!Enabled || State == null || week <= State.LastWeek) return;
		EnsureIndexes();
		State.LastWeek = week;
		if (PlanRemindersEnabled) foreach (var reminder in State.Reminders.Where(r => week > r.ExpiresWeek).ToArray()) {
			State.Reminders.Remove(reminder);
			OnPlanReminderAudit?.Invoke(week, reminder.LabelId, reminder.ArtistId, reminder.ContractSequence, reminder.CreatedWeek, "expired", "no-eligible-plan", null, null);
		}
		foreach (var c in nonEndedContracts.ToArray()) {
			var label = ChartManager.Instance?.GetLabelById(c.LabelId);
			if (week >= c.EndWeek || label?.IsActive != true || !ActiveSupplier(c.WriterId, date.year)) { EndContract(c, week); continue; }
			if (week >= c.NextPaymentWeek) {
				if (!Affordable(label, c.Retainer)) EndContract(c, week);
				else { Pay(label, c.Retainer); State.Suppliers[c.WriterId].RetainerFees += c.Retainer; c.NextPaymentWeek += BillingWeeks; }
			}
		}
		Deliver(date);
		if (DeliveryOffersEnabled) foreach (var o in deliveredUnOfferedOrders.ToArray())
			AiRepertoireService.OfferWritingDelivery(ChartManager.Instance?.GetLabelById(o.LabelId), ArtistManager.Instance?.GetArtist(o.ArtistId), o, date);
		foreach (var d in LicensedDemos().Where(d => d.Status == WritingDemoStatus.Licensed && d.HoldUntilWeek < week).ToArray()) {
			SetStatus(d, WritingDemoStatus.Available); d.LabelId = null; d.ArtistId = null; d.PriorityUntilWeek = 0;
		}
		var supplyStart = SimulationPerformanceProfiler.Begin();
		foreach (var s in State.Suppliers.Values.OrderBy(s => s.WriterId, StringComparer.Ordinal)) {
			if (!ActiveSupplier(s.WriterId, date.year) || week < s.NextWritingWeek || week <= s.BusyUntilWeek) continue;
			s.NextWritingWeek = week + ProfessionalSongBalance.CadenceWeeks(Unit(s.WriterId + "|cadence"));
			if (availableDemosByWriter.TryGetValue(s.WriterId, out var available) && available.Count >= 8) continue;
			var writer = Writer(s.WriterId);
			var pub = CompositionCatalogService.Publishers.First(p => p.publisherId == writer.publisherId);
			var song = CompositionCatalogService.WriteOfficeSong(pub.publisherId, pub.focusGenres, date.year, s.WriterId, true);
			var contract = Contract(s.WriterId, week);
			float selfRead = song.GetCraftScore() + (Unit(song.songId + "|self-read") * 2 - 1) * .12f;
			SetDemo(song.songId, new WritingDemo { SongId = song.songId, WriterId = s.WriterId, AvailableWeek = week,
				Status = selfRead < .47f ? WritingDemoStatus.Shelved : WritingDemoStatus.Available,
				LabelId = contract?.LabelId, PriorityUntilWeek = contract == null ? 0 : contract.Kind == WritingContractKind.Exclusive ? contract.EndWeek : week + PriorityWeeks });
		}
		SimulationPerformanceProfiler.End(SimulationPerformanceProfiler.Phase.WritingDemoSupply, supplyStart);
		using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.WritingReturningClients))
			RunReturningClients(date);
	}

	private static void RunReturningClients(GameDate date) {
		foreach (var p in State.Partnerships.Values.Where(p => p.Hits > 0 && Week - p.LastAssignmentWeek >= 8).OrderBy(p => p.LastAssignmentWeek).ThenBy(p => p.ArtistId, StringComparer.Ordinal).ToArray()) {
			var label = ChartManager.Instance?.GetLabelById(p.LabelId);
			var artist = ArtistManager.Instance?.GetArtist(p.ArtistId);
			if (label?.IsActive != true || label.isPlayerOwned || artist?.labelId != p.LabelId || !CanAiCommission(label, artist)) continue;
			if (LicensedDemos().Any(d => d.ArtistId == p.ArtistId && d.Status == WritingDemoStatus.Licensed && d.HoldUntilWeek >= Week)) continue;
			var offer = OfferFor(label, artist, p.WriterId);
			if (offer == null || !offer.Available || label.cashReserves < offer.CommissionFee * 8) continue;
			if (PlannedAssignmentsEnabled && CommissionPlan(label, artist, offer.DeliveryWeeks) == null) continue;
			if (p.Assignments >= 3 && Contract(p.WriterId, Week) == null && label.cashReserves > offer.ExclusiveRetainer * 12)
				TryContract(label, p.WriterId, p.Hits >= 3 ? WritingContractKind.Exclusive : WritingContractKind.Preferred, out _);
			TryAiCommission(label, artist, p.WriterId, date);
		}
	}
}
