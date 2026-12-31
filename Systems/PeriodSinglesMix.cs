using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// <c>--period-singles-mix[=pool,format,rock,pop]</c> (PeriodSinglesMixNotes.md): Rock and Roll's and Traditional Pop's share of
/// singles units in line with the 1960-64 year-end charts. Off by default; named bare it turns on all four parts.
/// <list type="bullet">
/// <item><c>pool</c>: the line between the two genres in the 1960 opening pool moves from .0959 to .135. They are neighbours
/// in the table, so every other genre keeps its share and the draw count is the same. Under the family type mix the draw is
/// made per act type, so a few other acts still land on a different genre.</item>
/// <item><c>format</c>: Traditional Pop's SingleOrientation .45 to .60, so the added acts sell singles more than LPs.</item>
/// <item><c>rock</c>: Rock and Roll's 1960/62/64 demand keyframes .45/.42/.42 to .39/.36/.27, with .34 in 1963; 1966 on is untouched.</item>
/// <item><c>pop</c>: Traditional Pop's 1964 demand keyframe .44 to .36, level with 1966, instead of rising from 1962.</item>
/// </list>
/// </summary>
public static class PeriodSinglesMix {
	public const string Switch = "--period-singles-mix";
	public const float TraditionalPopPool = .135f, TraditionalPopOrientation = .60f;
	private static readonly float[] RockKeyframes = { .39f, .36f, .27f };
	/// <summary>Rock and Roll's own 1963 level. The midpoint of 1962 and 1964 (.315) left it 6.9% of units over three five-year
	/// runs against 10.0 in the table, and .365 gave 12.6 and 12.7 in the two 2026-12-25 decades. .34 is between; not yet run.</summary>
	internal const float Rock1963 = .34f;
	private const float TraditionalPop1964 = .36f;
	private static readonly string[] Parts = { "pool", "format", "rock", "pop" };
	private static readonly HashSet<string> Live = Read(SimulationArguments.Get());

	public static bool Pool => Live.Contains("pool");
	public static bool Format => Live.Contains("format");
	public static bool Rock => Live.Contains("rock");
	public static bool Pop => Live.Contains("pop");
	public static bool Any => Live.Count > 0;

	internal static HashSet<string> Read(IEnumerable<string> arguments) {
		string[] found = arguments.Where(a => a == Switch || a.StartsWith(Switch + "=", StringComparison.Ordinal)).ToArray();
		if (found.Length == 0) return new HashSet<string>();
		if (found.Length > 1) throw new ArgumentException($"Name {Switch} once.");
		if (found[0] == Switch) return new HashSet<string>(Parts);
		string[] named = found[0][(Switch.Length + 1)..].Split(',');
		if (named.Any(n => !Parts.Contains(n))) throw new ArgumentException($"{Switch} takes any of {string.Join(", ", Parts)}.");
		return new HashSet<string>(named);
	}

	/// <summary>The opening pool table; the same object when the part is off.</summary>
	internal static (float Upper, Genre Genre)[] ApplyPool((float Upper, Genre Genre)[] bands, bool on) {
		if (!on) return bands;
		if (bands[0].Genre != Genre.TraditionalPop || bands[1].Genre != Genre.RockAndRoll)
			throw new InvalidOperationException($"{Switch} needs Traditional Pop and Rock and Roll first in the opening table.");
		if (TraditionalPopPool <= bands[0].Upper || TraditionalPopPool >= bands[1].Upper)
			throw new InvalidOperationException($"{Switch} cannot be combined with this opening table.");
		var result = ((float Upper, Genre Genre)[])bands.Clone();
		result[0] = (TraditionalPopPool, Genre.TraditionalPop);
		return result;
	}

	internal static float? Level1963(Genre genre, bool on) => on && genre == Genre.RockAndRoll ? Rock1963 : null;

	internal static float Orientation(Genre genre, float authored, bool on) =>
		on && genre == Genre.TraditionalPop ? TraditionalPopOrientation : authored;

	/// <summary>Demand keyframes; the same array when the genre's part is off or the genre is another one.</summary>
	internal static float[] Baseline(Genre genre, float[] authored, bool rock, bool pop) {
		if (!(rock && genre == Genre.RockAndRoll || pop && genre == Genre.TraditionalPop)) return authored;
		var result = (float[])authored.Clone();
		if (genre == Genre.RockAndRoll) RockKeyframes.CopyTo(result, 0);
		else result[2] = TraditionalPop1964;
		return result;
	}
}
