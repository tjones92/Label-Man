using System;
using System.Collections.Generic;
using Godot;

/// <summary>--group-fandom-decay-check: the live group clock touches youth groups only, at the opening prewarm's rates.</summary>
public static class GroupFandomDecayChecks {
	public static void Run() {
		int checks = 0;
		void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
		static bool Near(double a, double b, double tolerance = 1e-3) => Math.Abs(a - b) <= tolerance * Math.Max(1, Math.Abs(b));
		ulong rng = GameRandom.State;
		bool wasEnabled = GroupFandomDecay.Enabled, wasOpening = OpeningCareers.GroupFandom;
		float wasMomentum = ArtistMomentumHalfLife.HalfLifeWeeks;
		try {
			var group = new SimulatedArtist { artistId = "g", type = ArtistType.VocalGroup, primaryGenre = Genre.DooWop };
			var solo = new SimulatedArtist { artistId = "s", type = ArtistType.SoloMale, primaryGenre = Genre.DooWop };
			var adultGroup = new SimulatedArtist { artistId = "a", type = ArtistType.VocalGroup, primaryGenre = Genre.TraditionalPop };
			var duo = new SimulatedArtist { artistId = "d", type = ArtistType.Duo, primaryGenre = Genre.DooWop };

			GroupFandomDecay.SetForChecks(false);
			Check(!GroupFandomDecay.Applies(group), "Off: no act is on the group clock");
			var offLoss = MediaFollowing.StandingLoss(true, false, 0f, 0f, GroupFandomDecay.Applies(group));
			var soloLoss = MediaFollowing.StandingLoss(true, false, 0f, 0f);
			Check(offLoss == soloLoss, "Off: following losses are the solo rates");
			Check(GroupFandomDecay.FanbaseHalfLife(104, group) == 104, "Off: fanbase half-life unchanged");

			GroupFandomDecay.SetForChecks(true);
			OpeningCareers.SetGroupFandomForChecks(false);
			Check(GroupFandomDecay.Applies(group), "On: a youth vocal group is on the group clock without the opening switch");
			Check(!GroupFandomDecay.Applies(solo) && !GroupFandomDecay.Applies(adultGroup) && !GroupFandomDecay.Applies(duo),
				"On: solo acts, adult-market groups and duos keep the solo clock");

			// Following: twice the annual drift and silence loss, so a silent young cohort keeps (1-0.37)(1-0.30) a year.
			var groupLoss = MediaFollowing.StandingLoss(true, false, 0f, 0f, true);
			double youngYear = Math.Pow(1 - groupLoss.Young, 52), soloYoungYear = Math.Pow(1 - soloLoss.Young, 52);
			Check(groupLoss.Young > soloLoss.Young && groupLoss.Adult > soloLoss.Adult, "Group following loses faster");
			Check(Near(youngYear, (1 - 0.44) * (1 - 0.30), 2e-2) && Near(soloYoungYear, (1 - 0.22) * (1 - 0.15), 2e-2),
				"Annual drift and silence double for a group");
			var switching = MediaFollowing.StandingLoss(false, false, 0f, 0.01f, true);
			Check(Near(switching.Young - MediaFollowing.StandingLoss(false, false, 0f, 0f, true).Young, 0.01f), "Switching is not doubled");
			var cold = MediaFollowing.StandingLoss(false, true, 0.02f, 0f, true);
			Check(Near(cold.AdultExtra, 0.02f) || cold.AdultExtra > 0.02f, "Cold rate still applies to a group");

			// Fanbase: half the half-life.
			Check(GroupFandomDecay.FanbaseHalfLife(104, group) == 52 && GroupFandomDecay.FanbaseHalfLife(104, solo) == 104, "Fanbase half-life halves for groups only");
			var data = new ArtistFanbaseData { lastDecayWeek = 0, regions = new() { ["r"] = new() { ["teen"] = 1000 } } };
			ArtistFanbase.Decay(data, 52, GroupFandomDecay.FanbaseHalfLife(104, group));
			Check(Near(ArtistFanbase.Heads(data), 500), "A group's fanbase halves in a year");

			// Recognition: 104-week half-life.
			Check(Near(Math.Pow(GroupFandomDecay.GroupRecognitionRetention, 104), 0.5), "Group recognition halves in two years");

			// Momentum: half the configured half-life.
			ArtistMomentumHalfLife.SetHalfLifeForChecks(52);
			float m = 1f; for (int w = 0; w < 26; w++) m = ArtistMomentumHalfLife.DecayGroup(m);
			Check(Near(m, 0.5f, 1e-2), "Group momentum halves in 26 weeks when the solo half-life is 52");
			ArtistMomentumHalfLife.SetHalfLifeForChecks(0);
			Check(ArtistMomentumHalfLife.DecayGroup(0.8f) == 0.8f, "Momentum decay stays off without --artist-momentum-half-life");

			Check(GameRandom.State == rng, "The group clock draws no RNG");
			GD.Print($"GROUP_FANDOM_DECAY_CHECK passed checks={checks}");
		} finally {
			GroupFandomDecay.SetForChecks(wasEnabled);
			OpeningCareers.SetGroupFandomForChecks(wasOpening);
			ArtistMomentumHalfLife.SetHalfLifeForChecks(wasMomentum);
		}
	}
}
