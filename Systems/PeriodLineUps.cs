using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// --period-line-ups: who is in a new act follows its year and its music. Bands that only play (surf, rock and roll), classical
/// soloists who play instead of sing, organs when the combo organ came and saxophones until the guitars took over
/// (GroupComposition), bandmates of about one age, young acts that are young, and women leading the mixed vocal groups as often
/// as they did. Every draw is keyed on the world seed and the act, so nothing is taken from the population or global stream.
/// The shares and ages are judgement from the period's known acts, not a fitted count. Changes the AI world.
/// </summary>
public static class PeriodLineUps {
	public const string Switch = "--period-line-ups";
	public static readonly bool Enabled = SimulationArguments.Get().Contains(Switch);

	private enum Crowd { Youth, Rock, Adult }

	// Youth: still at school when they started (the Surfaris, the Chantels, the Belmonts). Rock: just out of it. Adult: working musicians.
	private static Crowd CrowdOf(Genre g) => g switch {
		Genre.SurfRock or Genre.GarageRock or Genre.DooWop or Genre.GirlGroup or Genre.TeenPop or Genre.Bubblegum or
			Genre.BritishBeat or Genre.BritishPop or Genre.BritishInvasion or Genre.ProtoPunk => Crowd.Youth,
		Genre.Jazz or Genre.BossaNova or Genre.Blues or Genre.Country or Genre.Gospel or Genre.EasyListening or Genre.TraditionalPop or
			Genre.LatinPop or Genre.TexMex or Genre.Classical or Genre.Comedy or Genre.Childrens => Crowd.Adult,
		_ => Crowd.Rock
	};

	/// <summary>Ages at formation, the front person first. Bandmates fall around one age: a few years either way among the young,
	/// more among working musicians, and now and then somebody much older.</summary>
	internal static int[] Ages(Genre genre, int size, Func<string, float> unit) {
		var (mean, reach, low, high, spread, older) = CrowdOf(genre) switch {
			Crowd.Youth => (18f, 4f, 15, 26, 2.5f, .02f),
			Crowd.Rock => (21f, 6f, 16, 34, 4f, .05f),
			_ => (28f, 11f, 18, 46, 8f, .05f)
		};
		// Two uniforms make a triangle: most acts sit near the middle.
		float Around(string salt) => unit(salt + "-a") + unit(salt + "-b") - 1f;
		float act = mean + reach * Around("age");
		var ages = new int[size];
		for (int i = 0; i < size; i++) {
			float age = act + (size == 1 ? 0f : spread * Around("age-" + i));
			if (i > 0 && unit("older-" + i) < older) age += 7f;
			ages[i] = Math.Clamp((int)MathF.Round(age), low, high);
		}
		return ages;
	}

	/// <summary>Gives a new act's people their ages. A grown-up's solo act keeps the age it was rolled, and so does a teen idol.</summary>
	internal static void SetAges(SimulatedArtist act, int year, Func<string, float> unit) {
		if (act.type == ArtistType.Orchestra || act.members.Count == 0) return;
		if (act.members.Count == 1 && (CrowdOf(act.primaryGenre) == Crowd.Adult || OpeningCareers.IsTeenIdolGenre(act.primaryGenre))) return;
		int together = Math.Max(0, year - act.formedYear);
		int[] ages = Ages(act.primaryGenre, act.members.Count, unit);
		for (int i = 0; i < ages.Length; i++) act.members[i].birthYear = Musician.BirthYearFor(act.members[i].personId, ages[i] + together, year);
	}

	/// <summary>What a pooled player loses in a band's eyes for being well away from its age.</summary>
	internal static float AgeGap(int age, int? bandAge) => !Enabled || bandAge is not { } around ? 0f : Math.Clamp((Math.Abs(age - around) - 4) * .1f, 0f, 2f);

	/// <summary>The middle age of the people in an act, or null when it has nobody.</summary>
	internal static int? BandAge(SimulatedArtist act, int year) {
		var ages = act.members.Where(m => m.isActive && m.birthYear > 0).Select(m => m.GetAge(year)).OrderBy(x => x).ToList();
		return ages.Count == 0 ? null : ages[ages.Count / 2];
	}

	/// <summary>The woman or man who leads a mixed vocal group: whoever holds the lead changes places with the chosen singer.</summary>
	internal static void SetMixedLead(SimulatedArtist act, Func<string, float> unit) {
		Musician lead = act.members.FirstOrDefault(m => m.isLeadVocalist);
		if (lead == null || act.members.All(m => m.isMale == lead.isMale)) return;
		bool woman = unit("woman-leads") < GroupComposition.WomanLeads(act.primaryGenre);
		if (woman != lead.isMale) return;
		Musician next = act.members.First(m => m.isMale != lead.isMale);
		(next.primaryRole, lead.primaryRole) = (lead.primaryRole, next.primaryRole);
		(next.isLeadVocalist, lead.isLeadVocalist) = (true, false);
		(next.isBandLeader, lead.isBandLeader) = (lead.isBandLeader, next.isBandLeader);
		if (next.stagePresence < lead.stagePresence) (next.stagePresence, lead.stagePresence) = (lead.stagePresence, next.stagePresence);
	}

	// Cliburn, Horowitz, Heifetz and Segovia against Callas, Price and Lanza; more of the women sang.
	private const float ManPlaysClassical = .78f, WomanPlaysClassical = .35f;

	/// <summary>A classical soloist is mostly a pianist or a violinist, and a classical duo two pianists.</summary>
	internal static void ConfigureClassical(SimulatedArtist act, Func<string, float> unit) {
		if (act.primaryGenre != Genre.Classical || act.instrumentalPerformance || act.members.Count is 0 or > 2) return;
		bool duo = act.members.Count == 2;
		if (!duo && unit("classical-plays") >= (act.members[0].isMale ? ManPlaysClassical : WomanPlaysClassical)) return;
		float part = unit("classical-part");
		act.instrumentalPerformance = true;
		foreach (Musician m in act.members) {
			m.primaryRole = duo || part < .62f ? MusicianRole.Piano : part < .93f ? MusicianRole.Violin : MusicianRole.LeadGuitar;
			m.isLeadVocalist = false;
		}
	}
}
