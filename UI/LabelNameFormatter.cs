/// <summary>A label's size and kind in the trade's words. The enum names are saved and used by the simulation, so only what
/// prints is worded here ("boutique" was not said of a record company in the 1960s).</summary>
public static class LabelNameFormatter
{
	public static string Tier(LabelTier tier) => tier switch {
		LabelTier.Major => "Major",
		LabelTier.MidTier => "Leading independent",
		LabelTier.Independent => "Independent",
		LabelTier.Small => "Small label",
		_ => "Specialty house",
	};

	public static string Archetype(LabelArchetype archetype) => archetype switch {
		LabelArchetype.CorporateGiant => "Corporate house",
		LabelArchetype.SoulFactory => "Soul",
		LabelArchetype.RockRebel => "Rock and roll",
		LabelArchetype.TeenHitMachine => "Teen hits",
		LabelArchetype.BluesRoots => "Blues",
		LabelArchetype.CountrySpecialist => "Country",
		LabelArchetype.FolkBoutique => "Folk",
		LabelArchetype.JazzPrestige => "Jazz",
		LabelArchetype.GospelPowerhouse => "Gospel",
		LabelArchetype.EasyListeningHouse => "Easy listening",
		LabelArchetype.ComedyNovelty => "Comedy & novelty",
		LabelArchetype.LatinSpecialist => "Latin",
		LabelArchetype.PsychedelicRock => "Underground rock",
		LabelArchetype.CaribbeanImporter => "Caribbean",
		LabelArchetype.MainstreamPopHouse => "Pop house",
		_ => "Regional",
	};
}
