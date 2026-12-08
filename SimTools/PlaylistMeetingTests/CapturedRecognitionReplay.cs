using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

internal sealed class CapturedRecognitionReplay {
	private sealed record Cell(double Reach, double Likes);
	private sealed record Region(string Id, double Shape, float Share, List<Cell> Cells);
	private sealed record Entry(string Kind, int Week, string Artist, string Record, float Before, float After, double Amount,
		List<Region> Regions);
	private readonly Dictionary<string, (float Control, float Weekly)> stock = new(StringComparer.Ordinal);
	internal readonly Dictionary<(string Record, string Region), (float Control, float Weekly)> Probability = new();
	internal readonly Dictionary<string, (int Week, string Artist, float Control, float Weekly)> Launches = new(StringComparer.Ordinal);
	internal int Deposits, Retentions, ExitDeposits, WeeklyDeposits;
	internal double ExitRaw, WeeklyRaw;

	private static float Add(float stock, float raw) => Math.Clamp(stock + raw * (1f - stock), 0f, 1f);
	private static float Share(float stock, Region region) {
		double reach = region.Cells.Sum(cell => cell.Reach);
		return reach > 0 ? (float)(region.Cells.Sum(cell =>
			Math.Clamp(stock * cell.Reach * region.Shape, cell.Likes, cell.Reach)) / reach) : 0;
	}

	internal CapturedRecognitionReplay(IEnumerable<string> timeline) {
		var earned = new Dictionary<(string Kind, string Record), double>();
		foreach (string line in timeline) {
			var entry = JsonSerializer.Deserialize<Entry>(line);
			var (control, weekly) = stock.GetValueOrDefault(entry.Artist, (entry.Before, entry.Before));
			Check(control, entry.Before, entry, "opening stock");
			switch (entry.Kind) {
				case "deposit":
					control = Add(control, (float)entry.Amount);
					weekly = Add(weekly, (float)entry.Amount);
					Deposits++;
					break;
				case "exit":
				case "weekly":
					var key = (entry.Kind, entry.Record);
					double total = earned[key] = earned.GetValueOrDefault(key) + entry.Amount;
					if (total > .070002)
						throw new InvalidOperationException($"{entry.Kind} recognition exceeds chart caps for {entry.Record}.");
					if (entry.Kind == "weekly") {
						weekly = Add(weekly, (float)entry.Amount);
						WeeklyRaw += entry.Amount;
						WeeklyDeposits++;
						break;
					}
					control = Add(control, (float)entry.Amount);
					ExitRaw += entry.Amount;
					ExitDeposits++;
					break;
				case "retention":
					control = (float)(control * entry.Amount);
					weekly = (float)(weekly * entry.Amount);
					Retentions++;
					break;
				case "launch":
					Launches.Add(entry.Record, (entry.Week, entry.Artist, control, weekly));
					foreach (var region in entry.Regions) {
						Check(Share(control, region), region.Share, entry, "launch share in " + region.Id);
						Probability.Add((entry.Record, region.Id), (region.Share, Share(weekly, region)));
					}
					break;
				default:
					throw new InvalidOperationException("Unknown recognition event " + entry.Kind);
			}
			if (entry.Kind != "launch") Check(control, entry.After, entry, "closing stock");
			// Use the recorded stock at every boundary to avoid accumulated machine rounding in the control.
			stock[entry.Artist] = (entry.Kind == "launch" ? entry.Before : entry.After, weekly);
		}
	}

	private static void Check(float computed, float observed, Entry entry, string measurement) {
		if (Math.Abs(computed - observed) > 0.000002f)
			throw new InvalidOperationException($"Recognition mismatch ({measurement}) for {entry.Artist}, week {entry.Week}, " +
				$"{entry.Kind}: {computed:R} != {observed:R}.");
	}
}
