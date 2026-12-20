using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

/// <summary>F4 screen: short radio trials on local name recognition and advance orders on past local sales.</summary>
internal static class FameGatekeepers {
	internal const string Switch = "--fame-gatekeepers";
	internal const string RequestsSwitch = "--fame-listener-requests";
	internal const string ContactRequestResponseSwitch = "--fame-contact-request-response";
	internal const string CleanRequestsSwitch = "--fame-clean-listener-requests";
	internal const string ContactExactFansSwitch = "--fame-contact-exact-fans";
	internal const string ContactFullKnowsSwitch = "--fame-contact-full-knows";
	internal const string NameThresholdPrefix = "--fame-name-threshold=";
	internal const string StationMemoryPrefix = "--fame-station-memory=";
	internal const string NoRequestBridgeSwitch = "--fame-no-request-exposure-bridge";
	// Median conversion in the archived v2 request arm. Only calls attributable
	// to conversion above this rate count toward an extension.
	private const float ReferenceRequestConversion = .0072f;
	private const float ReferenceSellThrough = .20f;
	private const int EvidenceWeeks = 52;
	private static bool enabled;
	private static bool nameTrialsEnabled, ordersEnabled;
	private static float nameThreshold;
	internal static double StationMemoryHalfLife { get; private set; }
	private static double stationMemoryHalfStrength;
	internal static bool RequestsEnabled { get; private set; }
	internal static bool ContactRequestResponse { get; private set; }
	internal static bool ContactExactFans { get; private set; }
	internal static bool ContactFullKnows { get; private set; }
	internal static bool CleanRequests { get; private set; }
	internal static bool RequestExposureBridge { get; private set; }
	private static (int Week, string Station, string RestoredRecord)? requestOffMeeting;
	private static int nameTrials, orderRegions;

	internal static void Configure(string[] args) {
		var switches = args.Where(arg => arg == Switch || arg.StartsWith(Switch + "=", StringComparison.Ordinal)).ToArray();
		if (switches.Length > 1) throw new ArgumentException("Name " + Switch + " once.");
		string mode = switches.SingleOrDefault();
		if (mode != null && mode != Switch && mode != Switch + "=retire" && mode != Switch + "=radio" && mode != Switch + "=orders")
			throw new ArgumentException(Switch + " accepts retire, radio or orders.");
		enabled = mode != null;
		nameTrialsEnabled = mode == Switch || mode == Switch + "=radio";
		ordersEnabled = mode == Switch || mode == Switch + "=orders";
		StationMemoryHalfLife = 0;
		stationMemoryHalfStrength = 0;
		string memory = args.SingleOrDefault(arg => arg.StartsWith(StationMemoryPrefix, StringComparison.Ordinal));
		if (memory != null) {
			string[] parts = memory[StationMemoryPrefix.Length..].Split(',');
			if (!nameTrialsEnabled || parts.Length != 2 || !PositiveFinite(parts[0], out double halfLife)
				|| !PositiveFinite(parts[1], out stationMemoryHalfStrength))
				throw new ArgumentException(StationMemoryPrefix + " requires name trials and positive half-life weeks,half-strength spins.");
			StationMemoryHalfLife = halfLife;
		}
		// An explicit minimum is available to reproduce threshold experiments.
		nameThreshold = FanAttachment.FollowupBalance && nameTrialsEnabled ? .10f : 0f;
		string threshold = args.SingleOrDefault(arg => arg.StartsWith(NameThresholdPrefix, StringComparison.Ordinal));
		if (threshold != null && (!nameTrialsEnabled ||
			!float.TryParse(threshold[NameThresholdPrefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out nameThreshold) ||
			!(nameThreshold > 0f && nameThreshold <= 1f)))
			throw new ArgumentException(NameThresholdPrefix + " requires name trials and a share in (0, 1].");
		RequestsEnabled = args.Contains(RequestsSwitch);
		CleanRequests = args.Contains(CleanRequestsSwitch);
		if (CleanRequests && (!RequestsEnabled || !FanAttachment.RungResponse))
			throw new ArgumentException(CleanRequestsSwitch + " requires listener requests and rung response.");
		bool contactResponse = args.Contains(ContactRequestResponseSwitch);
		ContactExactFans = args.Contains(ContactExactFansSwitch);
		ContactFullKnows = args.Contains(ContactFullKnowsSwitch);
		if (ContactFullKnows && (!RequestsEnabled || !contactResponse || !FanAttachment.RungResponse || CleanRequests || ContactExactFans))
			throw new ArgumentException(ContactFullKnowsSwitch + " requires rung response and the v1 contact request response.");
		if ((contactResponse || ContactExactFans) && !RequestsEnabled)
			throw new ArgumentException((ContactExactFans ? ContactExactFansSwitch : ContactRequestResponseSwitch)
				+ " requires " + RequestsSwitch + ".");
		ContactRequestResponse = RequestsEnabled && (FanAttachment.FollowupBalance || contactResponse || ContactExactFans || CleanRequests);
		bool noRequestBridge = args.Contains(NoRequestBridgeSwitch);
		if (noRequestBridge && (!RequestsEnabled || !RegionalFitExposure.StationSupport))
			throw new ArgumentException(NoRequestBridgeSwitch + " requires listener requests and station fit exposure.");
		RequestExposureBridge = RequestsEnabled && RegionalFitExposure.StationSupport && !noRequestBridge;
		requestOffMeeting = null;
		const string meetingSwitch = "--fame-requests-off-at=";
		string meeting = args.SingleOrDefault(arg => arg.StartsWith(meetingSwitch, StringComparison.Ordinal));
		if (meeting != null) {
			string[] parts = meeting[meetingSwitch.Length..].Split(',');
			if (!RequestsEnabled || parts.Length != 3 || !int.TryParse(parts[0], out int week) || week < 1
				|| string.IsNullOrWhiteSpace(parts[1]) || string.IsNullOrWhiteSpace(parts[2]))
				throw new ArgumentException(meetingSwitch + " requires listener requests and week,stationId,restoredRecordId.");
			requestOffMeeting = (week, parts[1], parts[2]);
		}
		if (RequestsEnabled && (!nameTrialsEnabled || StationRegionalSupport.ChartReadsNational))
			throw new ArgumentException(RequestsSwitch + " requires live regional name trials.");
		if (RequestsEnabled && LocalRadioConsumptionProbe.Contact <= 0f)
			throw new ArgumentException(RequestsSwitch + " requires local listening contact.");
		nameTrials = orderRegions = 0;
		if (enabled && !FanAttachment.Enabled) throw new ArgumentException(Switch + " requires fan attachment.");
		if (nameTrialsEnabled && (!StationRegionalSupport.Enabled || !StationPicks.Enabled ||
			StationPicks.Score != StationPicks.PickScore.Fit || !StationPicks.FitBar.HasValue || StationPicks.TrialWeeks > 1))
			throw new ArgumentException(Switch + " name trials require regional fit picks with an ear bar and at most one trial week.");
	}

	private static bool PositiveFinite(string value, out double parsed) =>
		double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) && double.IsFinite(parsed) && parsed > 0;

	internal static bool Applies(Record record) => enabled && FanAttachment.Applies(record) &&
		ChartManager.Instance?.IsGenreMarketV2Live == true;
	internal static bool TrialsApply(Record record) => nameTrialsEnabled && Applies(record);
	internal static bool OrdersApply(Record record) => ordersEnabled && Applies(record);

	internal static PlaylistMeeting.Result ApplyRequestMeetingReplay(PlaylistMeeting.Input input, PlaylistMeeting.Result decision) {
		if (requestOffMeeting is not { } target || target.Week != input.Week || target.Station != input.StationId)
			return decision;
		if (!input.ListenerRequests || decision.Seats.Any(seat => seat.Id == target.RestoredRecord))
			throw new InvalidOperationException($"Request replay did not find a displaced pick for {target.RestoredRecord}.");
		input.ListenerRequests = false;
		var replay = PlaylistMeeting.Resolve(input);
		if (!replay.Seats.Any(seat => seat.Id == target.RestoredRecord && seat.Source == "trial"))
			throw new InvalidOperationException($"Request replay did not restore a fit pick for {target.RestoredRecord}.");
		GD.Print($"FAME_REQUEST_PICK_RESTORED week={input.Week} station={input.StationId} record={target.RestoredRecord}");
		return replay;
	}

	// The trial's station supplies one slice of the same bounded radio contact used by local demand.
	// A tenth of modeled takers call in expectation. Sample whether at least two calls arrive.
	internal static (float Expected, bool Supported, float Conversion) ListenerRequests(RegionalRecordData local, int age,
			float stationPanel, string recordId, string stationId, int week) {
		if (local == null || local.breakoutDiagnosticAge != age || stationPanel <= 0f) return default;
		float contact = 1f - MathF.Exp(-LocalRadioConsumptionProbe.Contact * stationPanel);
		float conversion = local.demandListenerTakerRate;
		float expected = .10f * local.demandPotentialAudience * contact * conversion;
		double atLeastTwo = RequestSupportProbability(local.demandPotentialAudience * contact, conversion);
		double draw = PhiloxCounterRandom.Unit(SimulationSeedBootstrap.RequestedSeed ?? 1UL, recordId,
			"listener-requests|" + stationId, week, 0);
		if (CellExposure.Replay && !CellExposure.Enthusiasm && local.replayEnthusiasm is float enthusiasm)
			GD.Print(FormattableString.Invariant($"REQUEST_REPLAY {week},{stationId},{recordId},{local.demandPotentialAudience * contact:R},{conversion:R},{enthusiasm:R},{draw:R},{atLeastTwo:R}"));
		return (expected, draw < atLeastTwo, conversion);
	}

	internal static double RequestSupportProbability(float contacted, float conversion) {
		double actionableRate = ContactRequestResponse || (CellExposure.Enthusiasm && !CellExposure.RequestCutoff)
			? conversion * (conversion / (conversion + ReferenceRequestConversion))
			: Math.Max(0f, conversion - ReferenceRequestConversion);
		if (CleanRequests) actionableRate *= conversion / (conversion + ReferenceRequestConversion);
		double actionableCalls = .10 * contacted * actionableRate;
		return 1d - (1d + actionableCalls) * Math.Exp(-actionableCalls);
	}

	internal static float ListenerTakerRate(float demand, float potentialAudience, float contactAwareShare, float fanDemand = 0f) {
		if (potentialAudience <= 0f) return 0f;
		float aware = potentialAudience * contactAwareShare;
		float awareTakers = aware > 0f ? demand / aware : 0f;
		// Ordinary Fans seek the release. Their intent already spans the whole audience,
		// so only broad and Like intent needs the contact-awareness divisor.
		return Math.Clamp(awareTakers + fanDemand / potentialAudience, 0f, 1f);
	}

	internal static float NameThreshold => nameThreshold;
	internal static float RegionalNameRecognition(RecordRuntimeData record, string regionId) =>
		record.fanAudience?.regions.GetValueOrDefault(regionId)?.knowsShare ?? 0f;

	internal static bool NameTrial(RecordRuntimeData record, string stationId, float probability, StationActMemory memory, int week) {
		if (probability < nameThreshold) return false;
		string artist = record.baseRecord.artistId;
		if (memory != null && StationMemoryHalfLife > 0)
			probability = StationActMemory.Recognition(probability,
				memory.PriorSpins(artist, record.baseRecord.recordId, week, StationMemoryHalfLife), stationMemoryHalfStrength);
		return PlaylistMeeting.KnowsAct(BandLife.WorldSeed, artist, stationId, probability);
	}

	internal static void Observe(SimulatedArtist artist, string region, int week, int stock, int units) {
		if (artist == null || stock <= 0) return;
		var history = artist.gatekeeperSales ??= new Dictionary<string, GatekeeperSellThrough>(StringComparer.Ordinal);
		if (!history.TryGetValue(region, out var observation) || observation.week != week) {
			observation = new GatekeeperSellThrough { week = week };
			history[region] = observation;
		}
		observation.stock += stock;
		observation.units += units;
	}

	internal static float OrderScale(SimulatedArtist artist, string region, int week) {
		if (artist.gatekeeperSales == null || !artist.gatekeeperSales.TryGetValue(region, out var observation)) return 1f;
		int age = week - observation.week;
		if (age < 1 || age > EvidenceWeeks) return 1f;
		float excess = (observation.units - ReferenceSellThrough * observation.stock) / (observation.stock + 1000f);
		if (excess <= 0f) return 1f;
		orderRegions++;
		return 1f + Math.Min(.25f, excess) * MathF.Pow(.5f, age / 26f);
	}

	internal static void NoteNameTrial() => nameTrials++;
	internal static void Report() {
		if (enabled) GD.Print($"FAME_GATEKEEPERS nameTrials={nameTrials} orderRegions={orderRegions}");
	}
}

public sealed class GatekeeperSellThrough {
	public int week, stock, units;
}
