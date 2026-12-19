using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>
/// F2 of the fame redesign (GenreRollAndFameHandoff.md, "F2 design: named appeal"). With <c>--named-appeal</c>, a live
/// single's national connect draw is the sum of three keyed standard normals: the song's appeal (keyed by song, so every
/// record of a song shares it), the performance (keyed by record) and the public's taste (the old record draw), weighted
/// so the sum stays standard normal and the connect share, kink and normalizer hold for every act. A programmer's ear
/// hears the song and the performance, not the taste and not the act's chart clock. Fans hear a record through their
/// segment's taste for its two genres, with a floor, instead of the share of the genre's route. Off: nothing reads it.
/// </summary>
public static class NamedAppeal {
	public const string Switch = "--named-appeal";
	public const string SongPrefix = "--named-appeal-song=";
	public const string PerformancePrefix = "--named-appeal-performance=";
	public const string ActSharePrefix = "--named-appeal-act-share=";
	public const string EarActSwitch = "--named-appeal-ear-act";
	public const string FanFloorPrefix = "--named-appeal-fan-floor=";
	/// <summary>Which parts are on, for the screen: <c>draw</c> (the split national draw), <c>ear</c> (programmers' fit pick),
	/// <c>fans</c> (fans' style fit at capture). Default all three.</summary>
	public const string PartsPrefix = "--named-appeal-parts=";
	/// <summary>How much of the second genre's taste a fan hears, against the primary's.</summary>
	public const double SecondGenreWeight = .6;
	public static bool Enabled { get; private set; }
	public static bool Draw { get; private set; }
	public static bool EarPick { get; private set; }
	public static bool EarAct { get; private set; }
	public static bool Fans { get; private set; }
	public static double SongShare { get; private set; } = .2;
	public static double PerformanceShare { get; private set; } = .2;
	public static double ActShare { get; private set; }
	public static double FanFloor { get; private set; } = .25;
	public static double AudibleShare => SongShare + PerformanceShare;
	private static bool configured;

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		var args = (arguments ?? Array.Empty<string>()).ToArray();
		Enabled = args.Contains(Switch);
		SongShare = Read(args, SongPrefix, .2, 0, 1);
		PerformanceShare = Read(args, PerformancePrefix, .2, 0, 1);
		ActShare = Read(args, ActSharePrefix, 0, 0, 1);
		FanFloor = Read(args, FanFloorPrefix, .25, 0, 1);
		string parts = args.FirstOrDefault(a => a.StartsWith(PartsPrefix, StringComparison.Ordinal))?.Substring(PartsPrefix.Length) ?? "draw,ear,fans";
		var named = parts.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (named.Length == 0 || named.Any(p => p != "draw" && p != "ear" && p != "fans"))
			throw new ArgumentException(PartsPrefix + " takes draw, ear and fans, comma separated.");
		Draw = Enabled && named.Contains("draw"); EarPick = Enabled && named.Contains("ear"); Fans = Enabled && named.Contains("fans");
		EarAct = args.Contains(EarActSwitch);
		if (EarAct && (!EarPick || ActShare <= 0d))
			throw new ArgumentException(EarActSwitch + " requires " + Switch + " ear and positive " + ActSharePrefix + ".");
		if (SongShare + PerformanceShare + ActShare > 1 + 1e-9) throw new ArgumentException(SongPrefix + ", " + PerformancePrefix + " and " + ActSharePrefix + " must sum to at most 1.");
		if (!Enabled && args.Any(a => a.StartsWith(SongPrefix, StringComparison.Ordinal) || a.StartsWith(PerformancePrefix, StringComparison.Ordinal)
			|| a.StartsWith(ActSharePrefix, StringComparison.Ordinal) || a.StartsWith(FanFloorPrefix, StringComparison.Ordinal) || a.StartsWith(PartsPrefix, StringComparison.Ordinal)))
			throw new ArgumentException("The named-appeal shares and fan floor need " + Switch + ".");
		configured = true;
	}

	internal static void SetForChecks(bool enabled, double song = .2, double performance = .2, double fanFloor = .25) {
		configured = true; Enabled = Draw = EarPick = Fans = enabled; SongShare = song; PerformanceShare = performance; FanFloor = fanFloor;
	}

	/// <summary>The national draw from its parts. All inputs are standard normals; variance stays exactly 1.</summary>
	internal static double Combine(double song, double performance, double taste, double act = 0d) =>
		Math.Sqrt(SongShare) * song + Math.Sqrt(PerformanceShare) * performance
		+ (ActShare > 0d ? Math.Sqrt(ActShare) * act : 0d)
		+ Math.Sqrt(Math.Max(0, 1 - SongShare - PerformanceShare - ActShare)) * taste;

	/// <summary>A listener's hearing of the record: correlated with the true draw through song, performance, and
	/// (when --named-appeal-ear-act is on) the act's persistent share; variance stays exactly 1.</summary>
	internal static double Ear(double song, double performance, double earNoise, double act = 0d) =>
		EarAct && ActShare > 0d
			? Math.Sqrt(SongShare) * song + Math.Sqrt(PerformanceShare) * performance
				+ Math.Sqrt(ActShare) * act + Math.Sqrt(Math.Max(0, 1 - SongShare - PerformanceShare - ActShare)) * earNoise
			: Math.Sqrt(SongShare) * song + Math.Sqrt(PerformanceShare) * performance
				+ Math.Sqrt(Math.Max(0, 1 - AudibleShare)) * earNoise;

	/// <summary>A fan in <paramref name="segment"/> hears a record of these genres: the floor, plus the rest scaled by the
	/// segment's taste for the primary genre or (at <see cref="SecondGenreWeight"/>) the second, each against the genre's
	/// strongest segment. Segment size does not enter.</summary>
	internal static double FanFit(Genre primary, Genre second, string segment, int year) =>
		FanFloor + (1 - FanFloor) * Math.Max(Taste(primary, segment, year), SecondGenreWeight * Taste(second, segment, year));

	internal static double Taste(Genre genre, string segment, int year) {
		if (!GenreCatalog.TryGet(GenreCatalog.MapLegacy(genre, year), out GenreProfile profile) || profile.SegmentWeights.Count == 0) return 0;
		double max = profile.SegmentWeights.Values.Max();
		return max > 0 && profile.SegmentWeights.TryGetValue(segment, out float w) ? Math.Clamp(w / max, 0, 1) : 0;
	}

	private static double Read(string[] args, string prefix, double fallback, double min, double max) {
		string raw = args.FirstOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal))?.Substring(prefix.Length);
		if (raw == null) return fallback;
		if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) || v < min || v > max)
			throw new ArgumentException($"{prefix} takes a number from {min} to {max}.");
		return v;
	}
}
