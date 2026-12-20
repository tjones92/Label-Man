using System;
using System.Collections.Generic;

/// <summary>Ordered inputs for replaying the recognition stock and the audience that reads it.</summary>
internal static class FollowupRecognitionCapture {
	internal const string Switch = "--followup-airplay-capture";
	internal static Action<object> Sink { get; set; }
	internal static bool Enabled => Sink != null;

	internal sealed record Stock(string Kind, int Week, string Artist, string Record, float Before, float After, double Amount);
	internal sealed record Cell(double Reach, double Likes);
	internal sealed record Region(string Id, double Shape, float Share, List<Cell> Cells);
	internal sealed record Launch(string Kind, int Week, string Artist, string Record, float Before, List<Region> Regions);

	internal static void WriteStock(string kind, SimulatedArtist artist, string record, float before, double amount) {
		Sink?.Invoke(new Stock(kind, ChartManager.Instance?.GetCurrentChartWeek() ?? 0,
			artist.artistId, record, before, artist.publicRecognition, amount));
	}

	internal static void WriteLaunch(SimulatedArtist artist, Record record, AudienceLedger.View ledger, List<Region> regions) {
		Sink?.Invoke(new Launch("launch", ChartManager.Instance?.GetCurrentChartWeek() ?? 0,
			artist.artistId, record.recordId, (float)ledger.Recognition, regions));
	}
}
