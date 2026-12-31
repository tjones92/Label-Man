using System.Collections.Generic;

namespace LabelMan.Naming {
	/// <summary>
	/// A backing band named after its leader, as country stars did it: Buck Owens's Buckaroos, Porter Wagoner's Wagonmasters,
	/// Waylon Jennings's Waylors, George Jones's Jones Boys. Empty when neither name bends that way.
	/// </summary>
	public static class BandPun {
		private static readonly string[] SoftEnds = { "er", "on", "en", "an", "in", "ie", "ey", "y", "e" };

		public static string Of(LineupPerson leader, IRandom rng) {
			var options = new List<string>();
			foreach (string name in new[] { leader.First, leader.Last }) {
				if (string.IsNullOrEmpty(name) || name.Length < 3 || name.IndexOfAny(new[] { ' ', '-', '\'', '.' }) >= 0) continue;
				string end = "", stem = name;
				foreach (string e in SoftEnds)
					if (name.Length - e.Length >= 3 && name.EndsWith(e, System.StringComparison.Ordinal)) { end = e; stem = name.Substring(0, name.Length - e.Length); break; }
				char last = stem[^1];
				bool consonant = "aeiouy".IndexOf(last) < 0;
				if (consonant && stem.Length <= 4 && last != 's' && last != 'h') { options.Add(stem + "aroos"); if (last is 'x' or 'k' or 'l' or 'n') options.Add(stem + "eroons"); }
				if (end == "er" && stem.Length <= 5) options.Add((stem[^1] == stem[^2] ? stem.Substring(0, stem.Length - 1) : stem) + "masters");
				if (end is "on" or "en" or "an" && last is 'l' or 'r' or 't' or 'd') options.Add(stem + "ors");
				if (name == leader.Last && name.Length <= 7) options.Add(name + " Boys");
			}
			return options.Count == 0 ? "" : options[rng.Next(options.Count)];
		}
	}
}
