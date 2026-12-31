/// <summary>A part in an act. Its own Godot-free file so the naming census can use the line-up rules.</summary>
public enum MusicianRole {
	LeadVocals, BackingVocals, LeadGuitar, RhythmGuitar, Bass, Drums, Piano, Organ, 
	Saxophone, Trumpet, Harmonica, Violin, Percussion, MultiInstrumentalist,
	/// <summary>No part: only meaningful as a second role. Last, so saved roles keep their numbers.</summary>
	None
}
