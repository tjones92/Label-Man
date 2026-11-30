using System.Collections.Generic;

/// <summary>Presentation lines selected from the evidence already observed at a set.</summary>
internal static class GigLines {
	internal static string Pick(string key, string slot, IReadOnlyDictionary<string, string> facts, IReadOnlyDictionary<string, string> names) =>
		SceneDialogue.Gig.Pick(key, slot, facts, names);
}
