// Systems/Naming/People.cs
// The game's door to PeopleNames for people who are keyed, not drawn: the dealer at a shop, the booker of a room, the
// editor of a paper. A name here is a hash of what the person belongs to, so asking for it moves no random stream and
// always gets the same answer. The acts' own members come through NameGenerator, on the act stream.

using System;
using LabelMan.Naming;

public static class People {
	private static readonly Lazy<PeopleNames> names = new(() => PeopleNames.Load(file => {
		string path = "res://Data/Naming/" + file;
		if (!Godot.FileAccess.FileExists(path)) return null;
		using var f = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
		return f?.GetAsText();
	}) ?? throw new InvalidOperationException("Data/Naming has no name lists."));

	/// <summary>One copy for the whole game; NameGenerator draws the acts from the same one.</summary>
	public static PeopleNames Names => names.Value;

	/// <summary>0..1 from a key. The last step spreads keys that differ only at the end, which a bare FNV hash leaves close.</summary>
	private static double Unit(string key) {
		ulong h = 14695981039346656037UL;
		foreach (char c in key) { h ^= c; h = unchecked(h * 1099511628211UL); }
		h ^= h >> 30; h = unchecked(h * 0xBF58476D1CE4E5B9UL); h ^= h >> 27; h = unchecked(h * 0x94D049BB133111EBUL); h ^= h >> 31;
		return (h >> 11) / (double)(1UL << 53);
	}

	/// <param name="trade">A key of "trades" in Data/Naming/people.mix.json: who tended to do this work.</param>
	/// <param name="place">A city id or a market region, for who lived there; null for the whole country.</param>
	/// <param name="lean">A background to favour heavily, such as that of the act this person looks after.</param>
	public static PersonName Named(string key, string trade, string place = null, bool female = false, string lean = null, bool young = false) =>
		Names.Worker(trade, place, female, salt => Unit("people-v1|" + key + "|" + salt), lean, young);

	/// <summary>A musician who comes into the world after generation: a replacement, a session player.</summary>
	public static PersonName Musician(string key, Genre genre, string place, string background, bool female) =>
		Names.Musician(genre.ToString(), place, background, female, ActNaming.IsBritishGenre(genre), salt => Unit("people-v1|" + key + "|" + salt));

	/// <summary>A first name in a family whose surname is already known.</summary>
	public static string FirstName(string key, string background, bool female, bool elder) =>
		Names.First(background, female, elder, plain: true, salt => Unit("people-v1|" + key + "|" + salt));

	/// <summary>Whether a person, by first name or full name, is a woman. Generated women always have a name that says so.</summary>
	public static bool IsWoman(string name) => !string.IsNullOrWhiteSpace(name) && Names.IsWoman(name.Trim().Split(' ')[0]);

	/// <summary>A member's background: the one they were made with, or what the name suggests for someone from an older save.</summary>
	public static string BackgroundOf(Musician m) => m == null ? null : m.background ?? Names.Guess(m.firstName, m.lastName);

	/// <summary>The background an act's people share, or null when they don't.</summary>
	public static string BackgroundOf(SimulatedArtist act) {
		string shared = null; int with = 0, all = 0;
		if (act?.members == null) return null;
		foreach (var m in act.members) {
			if (!m.isActive) continue;
			all++; string b = BackgroundOf(m);
			if (b == null) continue;
			if (shared == null) { shared = b; with = 1; } else if (shared == b) with++;
		}
		return with * 2 > all ? shared : null;
	}
}
