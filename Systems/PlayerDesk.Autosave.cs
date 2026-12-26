using System;
using System.Diagnostics;
using Godot;

/// <summary>
/// Rolling autosave at dawn. A full-world save is not free -- capturing the state takes ~50 ms but serialising and
/// compressing it takes seconds (about 2.5 s on a January-1960 world, and the world only grows) -- so an autosave
/// on every morning would stall a player who is skipping through days. Two guards keep it off the hot path:
/// a wall-clock floor between saves, and a floor proportional to how long the last one took, so saving can never
/// cost more than a couple of percent of the player's real time. The write itself is deferred to the end of the
/// frame, after every day-start handler has run, so a multi-day skip saves once, on the morning it lands.
/// </summary>
public partial class PlayerDesk {
	/// <summary>Never autosave more often than this many real seconds.</summary>
	private const double AutosaveMinIntervalSeconds = 300.0;
	/// <summary>The share of real time autosaving may take: the next one waits at least lastDuration / this.</summary>
	private const double AutosaveTimeShare = 0.02;

	private ulong lastAutosaveTicksMs;
	private double lastAutosaveSeconds;
	private bool autosaveQueued;
	private bool exitAutosaveDone;
	/// <summary>UI checks that pass days through the real desk set this, so they never write into the player's autosave slots.</summary>
	internal static bool AutosaveOffForChecks;

	public override void _Notification(int what) {
		if (what == NotificationWMCloseRequest) AutosaveOnExit();
	}

	/// <summary>Writes a rolling autosave once when the player exits (via the menu or closing the window),
	/// so progress since the last dawn isn't lost.</summary>
	internal bool AutosaveOnExit() {
		if (exitAutosaveDone || AutosaveOffForChecks || UIManager.Instance == null || Label == null || IsGameOver) return false;
		exitAutosaveDone = true;
		var clock = Stopwatch.StartNew();
		bool ok = SaveGameService.Autosave(out string slot, out string message);
		GD.Print($"[Autosave] exit {(ok ? "wrote" : "FAILED")} {slot} in {clock.Elapsed.TotalSeconds:F1}s. {message}");
		return ok;
	}

	/// <summary>How long a given save has to wait: the wall-clock floor, or 50x the last save's duration if longer.</summary>
	internal static double AutosaveWaitSeconds(double lastDurationSeconds) =>
		Math.Max(AutosaveMinIntervalSeconds, lastDurationSeconds / AutosaveTimeShare);

	private void QueueDawnAutosave() {
		// Real play only: the headless audits and probes have no UI, and must not litter the player's saves.
		if (AutosaveOffForChecks || UIManager.Instance == null || Label == null || IsGameOver || autosaveQueued) return;
		double sinceLast = lastAutosaveTicksMs == 0 ? double.MaxValue : (Time.GetTicksMsec() - lastAutosaveTicksMs) / 1000.0;
		if (sinceLast < AutosaveWaitSeconds(lastAutosaveSeconds)) return;
		autosaveQueued = true;
		CallDeferred(nameof(ShowDawnAutosave));
	}

	private void ShowDawnAutosave() {
		if (UIManager.Instance?.DayTurnPending == true) {
			GetTree().CreateTimer(0.1).Timeout += ShowDawnAutosave;
			return;
		}
		if (UIManager.Instance is { } ui) ui.RunWithDeskProgress("SAVING…", "Writing the morning autosave.", RunDawnAutosave);
		else RunDawnAutosave();
	}

	private void RunDawnAutosave() {
		autosaveQueued = false;
		if (Label == null || IsGameOver) return;
		using var timing = SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.DawnAutosave);
		var clock = Stopwatch.StartNew();
		bool ok = SaveGameService.Autosave(out string slot, out string message);
		lastAutosaveSeconds = clock.Elapsed.TotalSeconds;
		lastAutosaveTicksMs = Time.GetTicksMsec();
		GD.Print($"[Autosave] {(ok ? "wrote" : "FAILED")} {slot} in {lastAutosaveSeconds:F1}s -- next one no sooner than {AutosaveWaitSeconds(lastAutosaveSeconds):F0}s from now. {message}");
	}
}
