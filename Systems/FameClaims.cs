using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Who an act's fans came for (BandFameRedesignDirective.md §3.2, Phase 1, observe-only). In every fan cell (region x
/// segment x birth cohort) the heads are claimed by the act's name, its unit (these people together) and each member.
/// Claims are stored as head masses per holder and cohort, always summing to the cell, so decay and losses rescale
/// them with the cell. Gains accrue in the cells that produced them, split by the act's constitution and the members'
/// visibility. Nothing reads the claims but telemetry; Phase 2 moves heads with them.
///
/// Tracked for acts with two or more members (and kept for an act that has shrunk). The cohort tilt and billing are
/// flat (no target yet, and billing has no member link); authorship is near zero in 1960-64 (§5.2), so not modelled.
/// </summary>
public static class FameClaims {
	public const string Name = "name", Unit = "unit", MemberPrefix = "m:";

	/// <summary>(name, unit, members) shares of a gain by constitution (§3.2 seeding table; authored, to be scored on
	/// the §4 lineup-fit bands).</summary>
	public static (double Name, double Unit, double Members) Split(LineupConstitution constitution) => constitution switch {
		LineupConstitution.NameOwned => (.90 - nameOwnedMembers, .10, nameOwnedMembers),
		LineupConstitution.LeaderAndSidemen => (.10, .05, .85),
		LineupConstitution.Duo => (.05, .45, .50),
		LineupConstitution.Solo => (.10, 0, .90),
		_ => (.15, .40, .45), // Band: self-contained
	};

	/// <summary>The same visibility the member fame read-down uses (MusicianRecognitionService).</summary>
	public static double Visibility(Musician m) =>
		.20 + (m.isLeadVocalist ? .40 : 0) + (m.isBandLeader ? .15 : 0) + m.stagePresence * .35;

	public static string Key(Musician m) => MemberPrefix + (m.personId ?? m.FullName);

	public static List<Musician> Active(SimulatedArtist a) =>
		a?.members?.Where(m => m != null && m.isActive).ToList() ?? new List<Musician>();

	public static bool Tracks(SimulatedArtist a, ArtistFanbaseData data) =>
		a != null && !a.isPlayerOwned && (data?.claims?.Count > 0 || Active(a).Count >= 2);

	/// <summary>
	/// Holder weights of a gain, summing to 1. Members split the member share by visibility; a leader-and-sidemen act
	/// squares it (leader high, sidemen low). <paramref name="byRecognition"/> is the one-time migration of heads that
	/// had no claims (old saves): members split by their own recognition, with a small visibility floor.
	/// </summary>
	public static Dictionary<string, double> Weights(SimulatedArtist a, bool byRecognition = false) {
		var members = Active(a);
		var constitution = BandLifeService.ConstitutionOf(a);
		var split = Split(constitution);
		var w = new Dictionary<string, double>(StringComparer.Ordinal);
		double Raw(Musician m) {
			double v = Visibility(m);
			if (constitution == LineupConstitution.LeaderAndSidemen) v *= v;
			return byRecognition ? Math.Max(0, m.personalRecognition) + .01 * v : v;
		}
		double total = members.Sum(Raw);
		if (members.Count == 0 || total <= 0) { w[Name] = split.Name + split.Members; w[Unit] = split.Unit; return Normalise(w); }
		w[Name] = split.Name; w[Unit] = split.Unit;
		foreach (var m in members) w[Key(m)] = w.GetValueOrDefault(Key(m)) + split.Members * Raw(m) / total;
		return Normalise(w);
	}

	private static Dictionary<string, double> Normalise(Dictionary<string, double> w) {
		double t = w.Values.Sum();
		foreach (var k in w.Keys.ToArray()) w[k] = t > 0 ? w[k] / t : 0;
		return w;
	}

	internal static Dictionary<string, double[]> Holders(ArtistFanbaseData data, string region, string segment) {
		data.claims ??= new();
		if (!data.claims.TryGetValue(region, out var bySegment)) data.claims[region] = bySegment = new(StringComparer.Ordinal);
		if (!bySegment.TryGetValue(segment, out var holders)) bySegment[segment] = holders = new(StringComparer.Ordinal);
		return holders;
	}

	/// <summary>
	/// Make each cohort's claims sum to the cell. A cohort with heads and no claims is seeded from <paramref name="seed"/>
	/// (constitution and visibility for new heads, recognition for an old save's); otherwise holders rescale, within
	/// rounding left alone so a reloaded save is byte-identical.
	/// </summary>
	internal static void Reconcile(Dictionary<string, double[]> holders, double[] cell, Func<Dictionary<string, double>> seed) {
		Dictionary<string, double> weights = null;
		for (int c = 0; c < cell.Length; c++) {
			double total = 0;
			foreach (var h in holders.Values) total += h[c];
			if (total > 0) {
				if (Math.Abs(total - cell[c]) > 1e-12 * Math.Max(1, cell[c]))
					foreach (var h in holders.Values) h[c] *= cell[c] / total;
			} else if (cell[c] > 0) {
				weights ??= seed();
				foreach (var pair in weights) Vector(holders, pair.Key)[c] = cell[c] * pair.Value;
			}
		}
	}

	internal static double[] Vector(Dictionary<string, double[]> holders, string key) {
		if (!holders.TryGetValue(key, out var v)) holders[key] = v = new double[FanCohorts.Count];
		return v;
	}

	/// <summary>A settled change: kept heads keep their claims, each cohort's gain accrues by <paramref name="weights"/>,
	/// then the claims are reconciled to the cell after its capacity trim.</summary>
	internal static void Accrue(ArtistFanbaseData data, string region, string segment, double keptShare, double[] gains,
		double[] cell, SimulatedArtist artist, Dictionary<string, double> weights) {
		var holders = Holders(data, region, segment);
		foreach (var h in holders.Values) for (int c = 0; c < h.Length; c++) h[c] *= keptShare;
		for (int c = 0; c < gains.Length; c++) if (gains[c] > 0)
			foreach (var pair in weights) Vector(holders, pair.Key)[c] += gains[c] * pair.Value;
		Reconcile(holders, cell, () => weights);
	}

	/// <summary>Rescale every claim set to its cell and drop sets whose cell is gone (decay, voice change, old saves).</summary>
	public static void Sync(SimulatedArtist artist, ArtistFanbaseData data) {
		if (data == null || !Tracks(artist, data)) return;
		data.claims ??= new();
		foreach (var region in data.claims.Keys.ToArray()) {
			var bySegment = data.claims[region];
			foreach (var segment in bySegment.Keys.ToArray())
				if (!data.cells.TryGetValue(region, out var c) || !c.ContainsKey(segment)) bySegment.Remove(segment);
			if (bySegment.Count == 0) data.claims.Remove(region);
		}
		Dictionary<string, double> migrate = null;
		foreach (var region in data.cells) foreach (var segment in region.Value)
			Reconcile(Holders(data, region.Key, segment.Key), segment.Value, () => migrate ??= Weights(artist, byRecognition: true));
	}

	/// <summary>Head-weighted claims of every holder over the act's cells (optionally one segment).</summary>
	public static Dictionary<string, double> ActClaims(ArtistFanbaseData data, string segment = null) {
		var mass = new Dictionary<string, double>(StringComparer.Ordinal);
		if (data?.claims == null) return mass;
		foreach (var bySegment in data.claims.Values) foreach (var pair in bySegment) {
			if (segment != null && pair.Key != segment) continue;
			foreach (var h in pair.Value) mass[h.Key] = mass.GetValueOrDefault(h.Key) + h.Value.Sum();
		}
		return Normalise(mass);
	}

	// ---- departure (§3.4) ---------------------------------------------------------------------------------------------

	public sealed class Departure {
		public SimulatedArtist Act; public Musician Member; public LineupConstitution Constitution;
		public double Heads, LeaverClaim, UnitClaim, NameClaim, UnitBreak, YouthLeaverClaim, AdultLeaverClaim;
		public int Year; public string Kind;
		/// <summary>Act and leaver recognition before the departure (§3.3 B reads them; telemetry prints them).</summary>
		public float ActRecognition, LeaverRecognition;
		/// <summary>--fame-claims flows, in heads: before + overlap = kept + moved + lost (§4). Moved heads go to the
		/// leaver's escrow when <see cref="Moves"/>, otherwise they are booked in Lost too.</summary>
		public double Before, Kept, Moved, Overlap, Lost, KeptAwareness = 1, FollowYoung, FollowAdult;
		public bool Moves;
	}
	public static event Action<Departure> OnDeparture;

	/// <summary>The share of the core a member is: their visibility over the lineup's (a duo's member is all of it).</summary>
	public static double UnitBreak(SimulatedArtist a, Musician m) {
		var members = Active(a);
		if (!members.Contains(m)) members.Add(m);
		if (members.Count <= 2) return 1;
		double total = members.Sum(Visibility);
		return total > 0 ? Visibility(m) / total : 1d / members.Count;
	}

	/// <summary>
	/// Called as <paramref name="m"/> leaves, before the lineup changes. Records the leaver's claim; under --fame-claims
	/// settles every fan cell (§3.4 steps 2-3), awareness and the media following, and puts the leaver's followers in
	/// escrow. Then drops the leaver's claim with the broken part of the unit and renormalises the act's remaining claims
	/// in each cohort (§3.4 step 4). Without the switch no heads move.
	/// </summary>
	public static void OnMemberLeft(SimulatedArtist a, Musician m, string kind, int year) {
		if (a == null || m == null || a.isPlayerOwned) return;
		var data = a.fanbase;
		if (data?.endSettled == true) return;
		bool tracked = data != null && Tracks(a, data);
		bool transfer = Transfer && (tracked || Active(a).Count >= 2);
		if (!tracked && !transfer) return;
		if (tracked) {
			if (transfer) ArtistFanbase.SyncCells(data, year);
			Sync(a, data);
		}
		var constitution = BandLifeService.ConstitutionOf(a);
		double b = UnitBreak(a, m);
		string key = Key(m);
		var claims = tracked ? ActClaims(data) : Weights(a, byRecognition: true);
		var youth = tracked ? ActClaims(data, nameof(AudienceSegment.Youth)) : claims;
		var adult = tracked ? ActClaims(data, nameof(AudienceSegment.AdultMOR)) : claims;
		var d = new Departure {
			Act = a, Member = m, Constitution = constitution, Heads = ArtistFanbase.Heads(data), Year = year, Kind = kind,
			LeaverClaim = claims.GetValueOrDefault(key), UnitClaim = claims.GetValueOrDefault(Unit),
			NameClaim = claims.GetValueOrDefault(Name), UnitBreak = b,
			YouthLeaverClaim = youth.GetValueOrDefault(key), AdultLeaverClaim = adult.GetValueOrDefault(key),
			ActRecognition = a.publicRecognition, LeaverRecognition = m.personalRecognition,
		};
		if (transfer) Settle(a, m, data, tracked, b, constitution, claims, kind, d, year);
		OnDeparture?.Invoke(d);
		if (!tracked) return;
		foreach (var bySegment in data.claims.Values) foreach (var holders in bySegment.Values) {
			if (holders.TryGetValue(Unit, out var unit)) for (int c = 0; c < unit.Length; c++) unit[c] *= 1 - b;
			holders.Remove(key);
		}
		// The remaining holders rescale to the cells. A cohort the leaver held alone reseeds from the remaining members'
		// recognition and the name, as an old save's heads do (the leaver is still in the lineup here, so excluded).
		Dictionary<string, double> rest = null;
		Dictionary<string, double> Rest() {
			if (rest != null) return rest;
			rest = Weights(a, byRecognition: true); rest.Remove(key);
			if (rest.Values.Sum() <= 0) rest[Name] = 1;
			return rest = Normalise(rest);
		}
		foreach (var region in data.cells) foreach (var segment in region.Value)
			Reconcile(Holders(data, region.Key, segment.Key), segment.Value, Rest);
	}

	// ---- Phase 2: departure transfer, escrow and landing (--fame-claims) ----------------------------------------------

	public const string Switch = "--fame-claims", KPrefix = "--fame-claims-k=", StayPrefix = "--fame-claims-stay=",
		FollowPrefix = "--fame-claims-follow=", NameOwnedMembersPrefix = "--fame-claims-nameowned-members=";
	/// <summary>A leaver whose act-level claim reaches this inherits the parent's hit dates (§3.3 D).</summary>
	public const double HitDateFloor = .10;
	private static bool configured;
	public static bool Transfer { get; private set; }
	/// <summary>The overlap parameter (§3.4 step 3). It sets how many fans do both, so it moves only the booked loss:
	/// what the act keeps and what follows the leaver are each fan's two chances.</summary>
	public static double K { get; private set; } = 1.5;
	private static double stayScale = 1, followScale = 1;
	/// <summary>A name-owned act's member share of each gain (the rest of .90 goes to the name). Default .35.</summary>
	private static double nameOwnedMembers = .35;
	private static int Week => ChartManager.Instance?.GetCurrentChartWeek() ?? 0;

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		var args = (arguments ?? Array.Empty<string>()).ToArray();
		Transfer = args.Contains(Switch);
		K = Read(args, KPrefix, 1.5, 0, 10);
		stayScale = Read(args, StayPrefix, 1, 0, 4);
		followScale = Read(args, FollowPrefix, 1, 0, 4);
		nameOwnedMembers = Read(args, NameOwnedMembersPrefix, .35, 0, .90);
		if (!Transfer && args.Any(x => x.StartsWith(Switch + "-", StringComparison.Ordinal)))
			throw new ArgumentException("The --fame-claims-* settings require " + Switch);
		configured = true;
		if (Transfer) Godot.GD.Print(FormattableString.Invariant($"FAME_CLAIMS transfer on k={K} stay={stayScale} follow={followScale} nameOwnedMembers={nameOwnedMembers}"));
	}

	private static double Read(string[] args, string prefix, double fallback, double min, double max) {
		var values = args.Where(x => x.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
		if (values.Length > 1) throw new ArgumentException("Name " + prefix + " once.");
		if (values.Length == 0) return fallback;
		if (!double.TryParse(values[0][prefix.Length..], System.Globalization.NumberStyles.Float,
			System.Globalization.CultureInfo.InvariantCulture, out double v) || !double.IsFinite(v) || v < min || v > max)
			throw new ArgumentException(prefix + $" requires [{min}, {max}].");
		return v;
	}

	internal static void SetForChecks(bool transfer, double k = 1.5, double stay = 1, double follow = 1) {
		configured = true; Transfer = transfer; K = k; stayScale = stay; followScale = follow; nameOwnedMembers = .35;
	}

	/// <summary>(σ, φ) by constitution: how much of the leaver's claim stays with the act, and how much follows them
	/// (§3.4). Authored, scaled by --fame-claims-stay / -follow; Phase 2 scores them on §6.</summary>
	public static (double Stay, double Follow) Rates(LineupConstitution constitution) {
		var (stay, follow) = constitution switch {
			LineupConstitution.NameOwned => (.50, .40),
			LineupConstitution.LeaderAndSidemen => (.10, .75),
			LineupConstitution.Duo => (.10, .70),
			_ => (.20, .60), // Band
		};
		return (Math.Min(1, stay * stayScale), Math.Min(1, follow * followScale));
	}

	/// <summary>One fan cell's two chances (§3.4 step 2) and their overlap held inside its bounds (step 3).</summary>
	public static (double Stay, double Follow, double Overlap) Chances(double leaver, double unit, double unitBreak, double stay, double follow) {
		double pStay = Math.Clamp(1 - unit * unitBreak - leaver * (1 - stay), 0, 1), pFollow = Math.Clamp(follow * leaver, 0, 1);
		return (pStay, pFollow, Math.Clamp(K * pStay * pFollow, Math.Max(0, pStay + pFollow - 1), Math.Min(pStay, pFollow)));
	}

	private static void Settle(SimulatedArtist a, Musician m, ArtistFanbaseData data, bool tracked, double b,
		LineupConstitution constitution, Dictionary<string, double> claims, string kind, Departure d, int year) {
		var (stay, follow) = Rates(constitution);
		string key = Key(m);
		bool carries = kind != nameof(DepartureKind.Death) && m.lifeState != MemberLifeState.Deceased;
		var escrow = carries ? Escrow(m, a, claims, year) : null;
		d.Moves = carries;
		// A. Counts: cell by cell.
		if (tracked) {
			foreach (string region in data.cells.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList())
			foreach (string segment in data.cells[region].Keys.OrderBy(k => k, StringComparer.Ordinal).ToList()) {
				var cell = data.cells[region][segment];
				var holders = Holders(data, region, segment);
				holders.TryGetValue(key, out var mine); holders.TryGetValue(Unit, out var unit);
				double[] moved = null;
				double sum = 0;
				for (int c = 0; c < cell.Length; c++) {
					double before = cell[c];
					if (before > 0) {
						var (pStay, pFollow, overlap) = Chances(mine == null ? 0 : mine[c] / before, unit == null ? 0 : unit[c] / before, b, stay, follow);
						d.Before += before; d.Kept += pStay * before; d.Moved += pFollow * before; d.Overlap += overlap * before;
						cell[c] = pStay * before;
						if (escrow != null && pFollow > 0) (moved ??= new double[FanCohorts.Count])[c] = pFollow * before;
					}
					sum += cell[c];
				}
				data.regions[region][segment] = sum;
				if (moved != null) AddHeads(escrow.fans, region, segment, moved, data);
			}
			data.departedHeads += d.Before - d.Kept;
		}
		d.Lost = d.Before + d.Overlap - d.Kept - (carries ? d.Moved : 0);
		// B. Awareness: the leaver gets their claim, the act keeps the name, the unbroken unit and the others' claims.
		double leaverClaim = claims.GetValueOrDefault(key), unitClaim = claims.GetValueOrDefault(Unit);
		d.KeptAwareness = Math.Clamp(1 - leaverClaim - unitClaim * b, 0, 1);
		if (carries) m.personalRecognition = Math.Max(m.personalRecognition, (float)(leaverClaim * a.publicRecognition));
		ArtistRecognitionService.RetainPublicRecognition(a, d.KeptAwareness);
		a.culturalStanding = (float)(a.culturalStanding * d.KeptAwareness);
		// A. The media following, by the act's youth claims (young followers) and adult claims (adult followers).
		if (MediaAtmosphereService.FollowingFor(a.artistId) is MediaFollowingState fs) {
			var youth = tracked ? ActClaims(data, nameof(AudienceSegment.Youth)) : claims;
			var adult = tracked ? AdultClaims(data) : claims;
			if (youth.Count == 0) youth = claims;
			if (adult.Count == 0) adult = claims;
			var (sy, fy, _) = Chances(youth.GetValueOrDefault(key), youth.GetValueOrDefault(Unit), b, stay, follow);
			var (sa, fa, _) = Chances(adult.GetValueOrDefault(key), adult.GetValueOrDefault(Unit), b, stay, follow);
			foreach (string region in fs.Regions.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList()) {
				var fr = fs.Regions[region];
				FollowingRegion er = null;
				if (escrow != null) {
					escrow.following ??= new(StringComparer.Ordinal);
					if (!escrow.following.TryGetValue(region, out er)) escrow.following[region] = er = new FollowingRegion();
				}
				foreach (int cohort in fr.Young.Keys.OrderBy(k => k).ToList()) {
					float n = fr.Young[cohort];
					fr.Young[cohort] = (float)(n * sy);
					d.FollowYoung += n * fy;
					if (er != null) er.Young[cohort] = er.Young.GetValueOrDefault(cohort) + (float)(n * fy);
				}
				d.FollowAdult += fr.Adult * fa;
				if (er != null) er.Adult += (float)(fr.Adult * fa);
				fr.Adult = (float)(fr.Adult * sa);
			}
		}
	}

	/// <summary>Adult claims: every segment but Youth.</summary>
	private static Dictionary<string, double> AdultClaims(ArtistFanbaseData data) {
		var mass = new Dictionary<string, double>(StringComparer.Ordinal);
		if (data?.claims == null) return mass;
		foreach (var bySegment in data.claims.Values) foreach (var pair in bySegment) {
			if (pair.Key == nameof(AudienceSegment.Youth)) continue;
			foreach (var h in pair.Value) mass[h.Key] = mass.GetValueOrDefault(h.Key) + h.Value.Sum();
		}
		return Normalise(mass);
	}

	/// <summary>The leaver's escrow (§3.5), opened or decayed to now, with the parent's quality and hit-date snapshot.</summary>
	private static PortableFame Escrow(Musician m, SimulatedArtist a, Dictionary<string, double> claims, int year) {
		int week = Week;
		var p = m.portableFame;
		if (p != null) DecayEscrow(p, week, year);
		else m.portableFame = p = new PortableFame { sinceWeek = week, fans = new ArtistFanbaseData { lastDecayWeek = week } };
		string key = Key(m);
		double members = claims.Where(x => x.Key.StartsWith(MemberPrefix, StringComparison.Ordinal)).Sum(x => x.Value);
		p.fromArtistId = a.artistId;
		p.claim = claims.GetValueOrDefault(key);
		p.memberShare = members > 0 ? claims.GetValueOrDefault(key) / members : 0;
		p.reputation = a.reputation; p.criticalAcclaim = a.criticalAcclaim; p.momentum = a.momentum;
		p.hitCadenceLastTop40Week = a.hitCadenceLastTop40Week; p.hypeLastTop40Week = a.hypeLastTop40Week;
		p.hypeLastTop10Week = a.hypeLastTop10Week; p.seniorCoolingLastTop40Week = a.seniorCoolingLastTop40Week;
		var regard = MediaAtmosphereService.FollowingFor(a.artistId)?.Regard;
		p.regard = regard == null || regard.Count == 0 ? null : new Dictionary<string, float>(regard, StringComparer.Ordinal);
		return p;
	}

	/// <summary>Escrow decays at the fanbase half-life while its person has no act. Returns the heads lost.</summary>
	internal static double DecayEscrow(PortableFame p, int week, int year) {
		if (week <= p.sinceWeek) return 0;
		double before = ArtistFanbase.Heads(p.fans);
		double retention = Math.Pow(.5, (week - p.sinceWeek) / ArtistFanbase.HalfLife);
		p.fans.lastDecayWeek = p.sinceWeek;
		ArtistFanbase.Decay(p.fans, week, ArtistFanbase.HalfLife);
		ArtistFanbase.SyncCells(p.fans, year);
		if (p.following != null) foreach (var fr in p.following.Values) {
			foreach (int cohort in fr.Young.Keys.ToList()) fr.Young[cohort] = (float)(fr.Young[cohort] * retention);
			fr.Adult = (float)(fr.Adult * retention);
		}
		p.sinceWeek = week;
		return before - ArtistFanbase.Heads(p.fans);
	}

	private static void AddHeads(ArtistFanbaseData data, string region, string segment, double[] v, ArtistFanbaseData source) {
		if (!data.regions.TryGetValue(region, out var heads)) data.regions[region] = heads = new();
		data.cells ??= new();
		if (!data.cells.TryGetValue(region, out var bySegment)) data.cells[region] = bySegment = new(StringComparer.Ordinal);
		if (!bySegment.TryGetValue(segment, out var cell)) bySegment[segment] = cell = new double[FanCohorts.Count];
		ArtistFanbase.MergeSex(data, region, segment, cell, v, ArtistFanbase.FemaleShares(source, region, segment));
		double sum = 0;
		for (int c = 0; c < cell.Length; c++) { cell[c] += v[c]; sum += cell[c]; }
		heads[segment] = sum;
	}

	public sealed class Landing {
		public Musician Person; public SimulatedArtist Act; public string FromArtistId; public bool Solo;
		public int Year, Weeks;
		public double Heads, DecayLost, Lost, HostHeads, Claim, MemberShare, Weight, FollowYoung, FollowAdult;
		public bool HitDates;
	}
	public static event Action<Landing> OnLanding;

	/// <summary>
	/// A person with escrow joins an act (§3.5-3.6): a solo act takes all of it; a group takes it as a brought claim,
	/// so the joiner owns those fans if they leave again. Quality stores (§3.3 C) move to the audience-weighted mean;
	/// a solo spin-out, whose own audience is not modelled, weights the parent by the leaver's share of its member
	/// claims. A solo whose claim reached <see cref="HitDateFloor"/> inherits the parent's hit dates, aged (§3.3 D).
	/// </summary>
	public static void OnJoined(Musician m, SimulatedArtist a, int year) {
		var p = m?.portableFame;
		if (p == null || !Transfer || a == null) return;
		m.portableFame = null;
		int week = Week;
		var land = new Landing { Person = m, Act = a, FromArtistId = p.fromArtistId, Year = year, Weeks = week - p.sinceWeek,
			Claim = p.claim, MemberShare = p.memberShare };
		land.DecayLost = DecayEscrow(p, week, year);
		double brought = ArtistFanbase.Heads(p.fans);
		if (a.isPlayerOwned) { land.Lost = brought; OnLanding?.Invoke(land); return; } // player acts keep no fan cells
		land.Solo = Active(a).Count <= 1;
		var data = a.fanbase ??= new ArtistFanbaseData { lastDecayWeek = week };
		land.HostHeads = ArtistFanbase.Heads(data);
		bool tracked = !land.Solo && Tracks(a, data);
		if (tracked) { ArtistFanbase.SyncCells(data, year); Sync(a, data); }
		foreach (string region in p.fans.cells.Keys.OrderBy(k => k, StringComparer.Ordinal))
		foreach (var pair in p.fans.cells[region].OrderBy(x => x.Key, StringComparer.Ordinal)) {
			var cell = ArtistFanbase.Cell(data, region, pair.Key, year);
			ArtistFanbase.MergeSex(data, region, pair.Key, cell, pair.Value, ArtistFanbase.FemaleShares(p.fans, region, pair.Key));
			double[] mine = tracked ? Vector(Holders(data, region, pair.Key), Key(m)) : null;
			double old = 0, added = 0;
			for (int c = 0; c < cell.Length; c++) {
				old += cell[c]; cell[c] += pair.Value[c]; added += pair.Value[c];
				if (mine != null) mine[c] += pair.Value[c];
			}
			if (!data.regions.TryGetValue(region, out var heads)) data.regions[region] = heads = new();
			heads[pair.Key] = old + added;
			land.Heads += added;
		}
		if (tracked) Sync(a, data);
		var fs = p.following == null ? MediaAtmosphereService.FollowingFor(a.artistId) : MediaAtmosphereService.EnsureFollowing(a);
		if (fs != null && p.following != null) foreach (var pair in p.following.OrderBy(x => x.Key, StringComparer.Ordinal)) {
			if (!fs.Regions.TryGetValue(pair.Key, out var fr)) fs.Regions[pair.Key] = fr = new FollowingRegion();
			foreach (var y in pair.Value.Young.OrderBy(x => x.Key)) { fr.Young[y.Key] = fr.Young.GetValueOrDefault(y.Key) + y.Value; land.FollowYoung += y.Value; }
			fr.Adult += pair.Value.Adult; land.FollowAdult += pair.Value.Adult;
		}
		// C. Quality: the audience-weighted mean.
		double w = land.Solo ? p.memberShare : land.HostHeads + land.Heads > 0 ? land.Heads / (land.HostHeads + land.Heads) : 0;
		land.Weight = w;
		float Mix(float own, float parent) => (float)(own + w * (parent - own));
		a.reputation = Mix(a.reputation, p.reputation);
		a.criticalAcclaim = Mix(a.criticalAcclaim, p.criticalAcclaim);
		a.momentum = Mix(a.momentum, p.momentum);
		if (fs != null && p.regard != null)
			foreach (var r in p.regard.OrderBy(x => x.Key, StringComparer.Ordinal)) fs.Regard[r.Key] = Mix(fs.Regard.GetValueOrDefault(r.Key), r.Value);
		// D. Dates: copied to a solo act, aged as --voice-change ages them.
		if (land.Solo && p.claim >= HitDateFloor && a.hitCadenceLastTop40Week == HitActCadence.Unset) {
			int shift = (int)Math.Round(SingleCommercialFit.ActRecordHalfLifeWeeks * Math.Log(1d / Math.Max(p.memberShare, .01), 2d));
			a.hitCadenceLastTop40Week = HitActHype.AgeClock(p.hitCadenceLastTop40Week, shift);
			a.hypeLastTop40Week = HitActHype.AgeClock(p.hypeLastTop40Week, shift);
			a.hypeLastTop10Week = HitActHype.AgeClock(p.hypeLastTop10Week, shift);
			a.seniorCoolingLastTop40Week = HitActHype.AgeClock(p.seniorCoolingLastTop40Week, shift);
			land.HitDates = p.hitCadenceLastTop40Week != HitActCadence.Unset;
		}
		OnLanding?.Invoke(land);
	}

	/// <summary>
	/// The act ends (§3.7), settled as one event before its members are released: each member's followers (their
	/// claim, at the follow rate) go to their escrow, and their recognition rises to their claim; the unit's and the
	/// name's claims are lost, as are the members' unfollowed fans. The act's stores are emptied, so nothing is orphaned.
	/// One <see cref="OnDeparture"/> record per member (kind ActEnd) and one for the name and unit (no member).
	/// </summary>
	public static void OnActEnd(SimulatedArtist a, int year) {
		if (!Transfer || a == null || a.isPlayerOwned) return;
		var data = a.fanbase;
		var members = Active(a);
		if (data?.endSettled == true || members.Count == 0) return;
		bool tracked = data != null && Tracks(a, data);
		if (!tracked && members.Count < 2) return;
		if (tracked) { ArtistFanbase.SyncCells(data, year); Sync(a, data); }
		var constitution = BandLifeService.ConstitutionOf(a);
		var claims = tracked ? ActClaims(data) : Weights(a, byRecognition: true);
		var (_, follow) = Rates(constitution);
		var fs = MediaAtmosphereService.FollowingFor(a.artistId);
		var youth = tracked ? ActClaims(data, nameof(AudienceSegment.Youth)) : claims;
		var adult = tracked ? AdultClaims(data) : claims;
		if (youth.Count == 0) youth = claims;
		if (adult.Count == 0) adult = claims;
		double total = ArtistFanbase.Heads(data), moved = 0;
		foreach (var m in members.OrderBy(Key, StringComparer.Ordinal)) {
			string key = Key(m);
			bool carries = m.lifeState != MemberLifeState.Deceased;
			var d = new Departure { Act = a, Member = m, Constitution = constitution, Heads = total, Year = year, Kind = "ActEnd",
				LeaverClaim = claims.GetValueOrDefault(key), UnitClaim = claims.GetValueOrDefault(Unit), NameClaim = claims.GetValueOrDefault(Name),
				UnitBreak = 1, YouthLeaverClaim = youth.GetValueOrDefault(key), AdultLeaverClaim = adult.GetValueOrDefault(key),
				ActRecognition = a.publicRecognition, LeaverRecognition = m.personalRecognition, KeptAwareness = 0, Moves = carries };
			var escrow = carries ? Escrow(m, a, claims, year) : null;
			if (tracked) foreach (string region in data.claims.Keys.OrderBy(k => k, StringComparer.Ordinal))
			foreach (var pair in data.claims[region].OrderBy(x => x.Key, StringComparer.Ordinal)) {
				if (!pair.Value.TryGetValue(key, out var mine)) continue;
				var v = new double[FanCohorts.Count];
				for (int c = 0; c < v.Length; c++) { d.Before += mine[c]; v[c] = follow * mine[c]; d.Moved += v[c]; }
				if (escrow != null) AddHeads(escrow.fans, region, pair.Key, v, data);
			}
			d.Lost = d.Before - (carries ? d.Moved : 0);
			if (carries) moved += d.Moved;
			if (carries) m.personalRecognition = Math.Max(m.personalRecognition, (float)(d.LeaverClaim * a.publicRecognition));
			if (fs != null) {
				double fy = follow * d.YouthLeaverClaim, fa = follow * d.AdultLeaverClaim;
				foreach (var region in fs.Regions.OrderBy(x => x.Key, StringComparer.Ordinal)) {
					FollowingRegion er = null;
					if (escrow != null) {
						escrow.following ??= new(StringComparer.Ordinal);
						if (!escrow.following.TryGetValue(region.Key, out er)) escrow.following[region.Key] = er = new FollowingRegion();
					}
					foreach (var y in region.Value.Young.OrderBy(x => x.Key)) {
						d.FollowYoung += y.Value * fy;
						if (er != null) er.Young[y.Key] = er.Young.GetValueOrDefault(y.Key) + (float)(y.Value * fy);
					}
					d.FollowAdult += region.Value.Adult * fa;
					if (er != null) er.Adult += (float)(region.Value.Adult * fa);
				}
			}
			OnDeparture?.Invoke(d);
		}
		// The name and the unit: lost with the act (a name that carries on is a later reunion's to read).
		double heldByMembers = 0;
		if (tracked) foreach (var bySegment in data.claims.Values) foreach (var holders in bySegment.Values)
			foreach (var h in holders) if (h.Key.StartsWith(MemberPrefix, StringComparison.Ordinal)) heldByMembers += h.Value.Sum();
		OnDeparture?.Invoke(new Departure { Act = a, Constitution = constitution, Heads = total, Year = year, Kind = "ActEnd",
			NameClaim = claims.GetValueOrDefault(Name), UnitClaim = claims.GetValueOrDefault(Unit), UnitBreak = 1,
			ActRecognition = a.publicRecognition, KeptAwareness = 0, Before = total - heldByMembers, Lost = total - heldByMembers });
		if (data != null) {
			data.departedHeads += total;
			data.regions.Clear(); data.cells?.Clear(); data.claims = null; data.femaleShares = null;
			data.endSettled = true;
		}
		if (fs != null) foreach (var fr in fs.Regions.Values) {
			foreach (int cohort in fr.Young.Keys.ToList()) fr.Young[cohort] = 0;
			fr.Adult = 0;
		}
	}
}
