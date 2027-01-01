using System;
using System.Collections.Generic;
using System.Linq;

// ============================================================================================
// THE SET (SimTools/SigningExperienceAudit.md §3.2).
//
// The moment you hear an act, staged as a short scene instead of a toast: the room, the songs, what each voice made of
// it, and the act coming off the stand. Presentation only. Every line wraps evidence the notebook already holds (the
// fogged set reads, the room's blind spots, the crowd you saw, the ask they've stated, rival word that has reached
// you). Genre phrasing and occasional room incidents add atmosphere without changing or saving simulation state.
//
// The Ear gives a first verdict at 2 and adds detail at 4 and 5. The Fixer can flag received rival news at 2.
// A read is only as good as the fog draw behind it. While the first-week card is on its
// first two lines, the Ear also speaks a teaching verdict at any instinct (audit §5 decision 2), in its own register.
// ============================================================================================
public sealed class SetScene {
	public string ArtistId, ArtistName, RoomName, Crowd, SetSnapshot, TalkPrompt;
	public int Day, StartMinute, EndMinute;
	public float? Admission;
	/// <summary>Narration: the room as you saw it.</summary>
	public List<string> Room = new();
	/// <summary>The songs you heard, in order: (title, their own). Empty when you came in partway.</summary>
	public List<(string Title, bool Original, string Tag)> Songs = new();
	/// <summary>A note when the song list isn't whole (partway through, untitled songs).</summary>
	public string SongsNote;
	/// <summary>The voices, in order: Ear, Street, Suit, Fixer, then any teaching line.</summary>
	public List<CallLine> Reads = new();
	/// <summary>Narration: the act coming off the stand, and who talks for them.</summary>
	public string OffStage;
}

public partial class PlayerDesk {
	internal enum EarSetGrade { Weak, Unsettled, Capable, Promising, Strong }
	internal enum EarMove { Pass, Listen, TalkTerms, Rehearsal }
	internal readonly record struct EarAdvice(EarMove Move, ScoutingQuestion Focus, bool ComparedTwoSets);

	// The notebook's middle band spans everything from a shaky set to one worth a second visit.
	internal static EarSetGrade GradeSetMusic(float? vocals, float playing, float material) {
		float mean = vocals is float voice ? (voice + playing + material) / 3f : (playing + material) / 2f;
		return mean switch {
			>= ScoutingImpressionPhrases.High => EarSetGrade.Strong,
			>= .64f => EarSetGrade.Promising,
			>= .56f => EarSetGrade.Capable,
			>= ScoutingImpressionPhrases.Middle => EarSetGrade.Unsettled,
			_ => EarSetGrade.Weak
		};
	}

	internal static EarAdvice AdviseOnSet(int rank, ScenePerformanceSnapshot latest, ScenePerformanceSnapshot earlier = null) {
		EarMove FromGrade(ScenePerformanceSnapshot set) => GradeSetMusic(set.Vocals, set.Execution, set.Material) switch {
			EarSetGrade.Strong => EarMove.TalkTerms,
			EarSetGrade.Capable or EarSetGrade.Promising => EarMove.Listen,
			_ => EarMove.Pass
		};
		var move = FromGrade(latest);
		bool compared = rank >= 4 && earlier != null;
		if (compared && FromGrade(earlier) != move) move = EarMove.Listen;
		if (rank < 3 || !compared && move != EarMove.Listen) return new(move, ScoutingQuestion.None, compared);

		// Take the weakest current read unless the two nights disagree materially on a particular axis.
		var axes = new (ScoutingQuestion Question, float? Now, float? Before)[] {
			(ScoutingQuestion.Vocals, latest.Vocals, earlier?.Vocals),
			(ScoutingQuestion.Ensemble, latest.Execution, earlier?.Execution),
			(ScoutingQuestion.Material, latest.Material, earlier?.Material)
		};
		// A house band stays with the room, so its playing is no reason to sign or pass.
		var heard = axes.Where(axis => axis.Now.HasValue && !(axis.Question == ScoutingQuestion.Ensemble && latest.HouseBand));
		if (move != EarMove.Listen) {
			var shared = heard.Where(axis => axis.Before.HasValue);
			var reason = move == EarMove.TalkTerms
				? shared.MaxBy(axis => Math.Min(axis.Now.Value, axis.Before.Value))
				: shared.MinBy(axis => Math.Max(axis.Now.Value, axis.Before.Value));
			return new(move, reason.Question, compared);
		}
		var focus = heard.OrderBy(axis => axis.Now).First().Question;
		if (compared) {
			var swings = heard.Where(axis => axis.Before.HasValue)
				.Select(axis => (axis.Question, Gap: Math.Abs(axis.Now.Value - axis.Before.Value)))
				.OrderByDescending(axis => axis.Gap).First();
			if (swings.Gap >= .20f) focus = swings.Question;
		}
		return new(rank >= 5 && compared ? EarMove.Rehearsal : EarMove.Listen, focus, compared);
	}

	internal static string EarShowDetail(ImpressionFacts set) {
		string Pick(string subject, params string[] lines) => Phrase.Pick(set.Key + "|ear-detail|" + subject, lines);
		if (!set.FullCoverage)
			return Pick("partial", "I only heard part of the set. I'd reserve judgment on the rest of their book.", "That's a read on the numbers we caught. I want to hear how they open and close a full set.");
		if (set.HouseBand)
			return set.Execution >= ScoutingImpressionPhrases.High
				? Pick("house-good", "Take the house band away and listen again in your head. They stay here when the act leaves.", "The house band made that easy for them. You'd be signing the voice and the songs.")
				: set.Execution >= ScoutingImpressionPhrases.Middle
				? Pick("house", "Those were the room's players. You'd need your own on a session.", "The band belongs to the room. Judge the voice and the songs.")
				: Pick("house-bad", "The house band did them no favors. I'd hear them with other players before I marked them down.", "Some of that trouble came from the house band. It isn't theirs to answer for.");
		if (set.SittingIn > 0)
			return Pick("backing", "Some of that sound came from the players sitting in. Find out who's actually in the act.", "Keep the guests in mind. That's the lineup we heard, and it may be different on a session date.");
		if (set.LeadVoices > 1)
			return Pick("shared-lead", "They passed the lead around. I'd want to know whose voice goes out on the first single.", "There's more than one lead in that act. The choice of singer will matter as much as the choice of side.");
		if (set.OriginalTitle != null && set.CoverTitle != null)
			return $"We heard their own material alongside a cover. Keep “{set.OriginalTitle}” and “{set.CoverTitle}” in mind when you ask what they'd record.";
		if (set.SetSongs > 0 && set.Originals == 0)
			return Pick("covers", "A set of covers tells you what they can do with somebody else's tune. Ask what they want to put on their own record.", "They showed us their arrangements. I'd still ask where the first side is supposed to come from.");
		if (set.Vocals == null)
			return Pick("instrumental", "Nobody sang lead. The playing and the tune would have to carry this side.", "It's the instruments doing the talking. Remember the tune when you're out on the pavement.");
		return null;
	}

	// An instruction for the next listen. Titles and lineup details come from this observation.
	internal static string EarShowFollowUp(ImpressionFacts set, ScoutingQuestion question, SceneRoomKind? room) {
		if (!set.FullCoverage)
			return "catch the whole set next time and stay long enough to hear what they close with";
		if (set.SittingIn > 0 && question == ScoutingQuestion.Ensemble)
			return "ask which players would make the session, then hear a number with that lineup";
		if (room.HasValue && SceneRoomCharacter.Masks(room.Value, question) != null)
			return $"hear them in {SceneRoomCharacter.BetterRoomFor(question)} and listen for {EarShowSubject(question)}";
		return question switch {
			ScoutingQuestion.Vocals when set.LeadVoices > 1 => "ask who would sing the first side and hear that singer take a whole number",
			ScoutingQuestion.Vocals when set.LeadSinger != null => $"ask to hear {set.LeadSinger} take a quieter number with less behind the voice",
			ScoutingQuestion.Vocals => "hear the lead on a quieter number with less behind the voice",
			ScoutingQuestion.Ensemble when set.Solo => "hear a number with just their own instrument and see how much of the arrangement they can carry",
			ScoutingQuestion.Ensemble => "ask them to run a number with a break in it and listen for how they come back in together",
			ScoutingQuestion.Material when set.OriginalTitle != null && set.CoverTitle != null =>
				$"hear “{set.OriginalTitle}” next to “{set.CoverTitle}” again and see which hook stays with you",
			ScoutingQuestion.Material when set.OriginalTitle != null => $"ask them to run “{set.OriginalTitle}” once more and listen for the line you'd remember on the way home",
			ScoutingQuestion.Material when set.CoverTitle != null => $"use “{set.CoverTitle}” as a yardstick and ask what else they'd bring to a session",
			_ => "ask which number they'd put on the first side and listen for a hook that could carry it"
		};
	}

	private static string EarShowSubject(ScoutingQuestion question) => question switch {
		ScoutingQuestion.Vocals => "the singing",
		ScoutingQuestion.Ensemble => "the playing",
		_ => "the material"
	};

	/// <summary>The scene for the last set heard by this act, or null when there's no heard set in the notebook.</summary>
	public SetScene BuildSetScene(string artistId) {
		var dossier = scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artistId);
		var performances = dossier == null ? Array.Empty<ScoutingObservation>() : ScoutingComparison.Performances(dossier);
		var last = performances.LastOrDefault();
		if (last?.Interpretation == null) return null;
		var act = ArtistManager.Instance?.GetArtist(artistId);
		var f = ImpressionFactsFor(last, act);
		var kind = SceneRoomCatalog.Get(last.RoomId)?.Kind;
		string key = artistId + "|" + (last.Id ?? last.EventId) + "|set";
		string V(string slot, params string[] wordings) => Phrase.Pick(key + "|" + slot, wordings);
		var scene = new SetScene {
			ArtistId = artistId, ArtistName = dossier.ArtistName ?? act?.stageName ?? "The act",
			RoomName = last.RoomName ?? SceneRoomCatalog.Get(last.RoomId)?.Name ?? "the room",
			Day = last.OccurredDay ?? last.AcquiredDay, StartMinute = last.StartMinute, EndMinute = last.EndMinute, Admission = last.BillAdmissionQuote,
		};

		// ── The room ──
		int? present = last.SetPresent ?? last.BillAttendance;
		int capacity = last.BillCapacity;
		string crowdSize = present.HasValue && capacity > 0
			? present.Value / (float)capacity >= .85f ? "packed"
			: present.Value / (float)capacity >= .35f ? "half" : "sparse"
			: null;
		scene.Crowd = crowdSize switch {
			"packed" => "Packed", "half" => "About half full", "sparse" => "Sparse crowd", _ => null
		};
		var facts = new Dictionary<string, string> { ["crowd"] = crowdSize, ["hop"] = kind == SceneRoomKind.TeenHop ? "true" : null };
		var names = new Dictionary<string, string> { ["act"] = scene.ArtistName, ["venue"] = scene.RoomName };
		string Line(string slot) => GigLines.Pick(key, slot, facts, names);
		string kindName = kind.HasValue ? SceneRoomCharacter.KindName(kind.Value) : null;
		string crowd = present is int p && capacity > 0
			? p <= 15 ? V("thin", $"{Phrase.Capitalize(Phrase.Number(p))} people in a room that holds {capacity}.", $"{Phrase.Capitalize(Phrase.Number(p))} people, and room for {capacity}.")
			: (float)p / capacity >= .85f ? V("full", "Nearly full. You stood.", "Every table taken and people along the wall.")
			: (float)p / capacity >= .6f ? V("busy", "Busy, a few chairs empty.", "A good crowd, a few spaces at the back.")
			: (float)p / capacity >= .35f ? V("half", "About half full.", "Half the chairs taken.")
			: V("quiet", "Plenty of empty chairs.", "A quiet night; more chairs than people.")
			: null;
		// "Woodward Coffeehouse, a coffeehouse" says it twice: the kind only when the name doesn't.
		bool named = kindName == null || scene.RoomName.Contains(kindName, StringComparison.OrdinalIgnoreCase);
		scene.Room.Add((kind != SceneRoomKind.TradeEvent ? Line("room") : null) ?? ($"{scene.RoomName}{(named ? "" : ", a " + kindName)}. " + (crowd ?? "")).TrimEnd());
		if (VisitorLine(artistId, SceneRoomCatalog.Get(last.RoomId)?.PlaceId, scene.Day) is { } visiting) scene.Room.Add(visiting);
		if (!f.FullCoverage) scene.Room.Add(f.SetSongs > 0 ? $"You came in partway through their {Phrase.Number(f.SetSongs)}-song set." : "You came in partway through their set.");

		// ── The songs ──
		if (f.FullCoverage) {
			foreach (var song in last.Set ?? new List<SceneSetSong>())
				if (!string.IsNullOrEmpty(song.Title)) scene.Songs.Add((song.Title, song.Original, LocalSceneRoomService.SetSongTag(song, LocalSceneRoomService.Date(scene.Day).year)));
			int untitled = (last.Set?.Count ?? 0) - scene.Songs.Count;
			if (untitled > 0) scene.SongsNote = $"and {Plural.Of(untitled, "song")} you couldn't put a name to";
		}

		// ── The voices ──
		void Read(ExecutiveVoice voice, string hint, string clear, string deep) {
			if (IsVoiceSilenced(voice)) return;
			int score = EffectiveInstinct(voice);
			string text = score >= 5 ? deep ?? clear ?? hint : score >= 4 ? clear ?? hint : score >= 3 ? hint : null;
			if (!string.IsNullOrEmpty(text)) scene.Reads.Add(new CallLine { beat = RolodexSceneBeat.PassiveRead, voice = voice, text = text });
		}

		// THE EAR: the snob. The music reads, the best and worst of them, and what the room hid.
		var axes = new List<(string Name, float Value, ScoutingQuestion Q)> {
			(f.Solo ? "the playing" : "the band", f.Execution, ScoutingQuestion.Ensemble),
			("the songs", f.Material, ScoutingQuestion.Material),
		};
		if (f.Vocals.HasValue) axes.Insert(0, (f.LeadSinger != null ? f.LeadSinger + "'s voice" : "the singing", f.Vocals.Value, ScoutingQuestion.Vocals));
		float sceneMean = (axes.Sum(a => a.Value) + f.Communication) / (axes.Count + 1);
		EarSetGrade grade = GradeSetMusic(f.Vocals, f.Execution, f.Material);
		// The best and worst of the act are its voice and its songs. The house band is spoken of on its own.
		if (f.HouseBand) axes.RemoveAll(a => a.Q == ScoutingQuestion.Ensemble);
		var best = axes.OrderByDescending(a => a.Value).First();
		var worst = axes.OrderBy(a => a.Value).First();
		bool spread = best.Value - worst.Value >= .08f;
		string AxisKey(ScoutingQuestion axis) => axis switch {
			ScoutingQuestion.Vocals => "vocals", ScoutingQuestion.Ensemble when !f.Solo => "band",
			ScoutingQuestion.Material => "songs", _ => null
		};
		facts["best_stat"] = spread ? AxisKey(best.Q) : null;
		facts["worst_stat"] = spread ? AxisKey(worst.Q) : null;
		facts["overall"] = sceneMean >= ScoutingImpressionPhrases.High ? "strong" : sceneMean >= ScoutingImpressionPhrases.Middle ? "mid" : "weak";
		facts["ear_grade"] = grade.ToString().ToLowerInvariant();
		facts["strong_playing_weak_vocals"] = !f.HouseBand && f.Execution >= ScoutingImpressionPhrases.High && f.Vocals is < ScoutingImpressionPhrases.Middle ? "true" : null;
		facts["crowd_reaction"] = f.Stayed is float stayedShare
			? stayedShare >= .75f ? "hooked" : stayedShare >= .5f ? "warm" : "cold" : null;
		facts["draw"] = f.Arrivals is >= 8 and < 20 && f.Stayed is >= .5f and < .75f ? "budding" : null;
		if (act != null) {
			var genre = GenreCatalog.MapLegacy(act.primaryGenre, LocalSceneRoomService.Date(scene.Day).year);
			if (GenreCatalog.TryGet(genre, out var profile)) facts["genre"] = profile.Id;
		}
		facts["standout_original"] = f.FullCoverage && f.Material >= ScoutingImpressionPhrases.High && f.OriginalTitle != null ? "true" : null;
		names["standout_song"] = f.OriginalTitle;
		names["lead"] = f.LeadSinger;
		names["instrument"] = f.SoloInstrument;
		if (f.FullCoverage && last.Set?.FirstOrDefault() is { Title.Length: > 0 } first) {
			names["first_song"] = first.Title;
			facts["has_originals"] = (f.Originals > 0).ToString();
			facts["first_original"] = first.Original.ToString();
			scene.SetSnapshot = Line("set_snapshot");
		}
		if (Line("genre_color") is { } genreColor)
			scene.SetSnapshot = scene.SetSnapshot == null ? genreColor : scene.SetSnapshot + "\n\n" + genreColor;
		string earHint = grade switch {
			EarSetGrade.Strong => V("ear-strong", "That's an act I'd want to hear on tape.", "Good enough that I'd make room for them at a session."),
			EarSetGrade.Promising => V("ear-promising", "There's enough there for a second listen. I'd come back.", "Worth another set. I want to hear if they can do it again."),
			EarSetGrade.Capable => V("ear-capable", "Competent. Every bar in town has competent.", "Professional enough. I didn't hear anything I'd rush to put on tape."),
			EarSetGrade.Unsettled => V("ear-unsettled", "They have pieces of it. I wouldn't bet a session on them yet.", "There's a start up there, but they haven't got it together."),
			_ => V("ear-weak", "Not ready. I'd keep looking.", "They're a long way from a record.")
		};
		// Every rank that gets a verdict hears when the room's players lifted it.
		if (f.HouseBand && f.Vocals is float sung && GradeSetMusic(sung, (sung + f.Material) / 2, f.Material) < grade)
			earHint += " " + V("ear-house", "Some of that was the house band.", "The house band helped them there.");
		// "the songs were", "the band was".
		string Was(string axis) => axis == "the songs" ? "were" : "was";
		string Is(string axis) => axis == "the songs" ? "are" : "is";
		string earClear = !spread
			? earHint + " " + V("ear-even", "Even all the way through: nothing carries them, nothing sinks them.", "No one thing stands out, good or bad.")
			: best.Value >= ScoutingImpressionPhrases.High
			? earHint + " " + V("ear-spread", $"{Phrase.Capitalize(best.Name)} {Is(best.Name)} the reason to come back; {worst.Name} {Is(worst.Name)} the reason to worry.",
				$"{Phrase.Capitalize(best.Name)} {Was(best.Name)} the best of it. {Phrase.Capitalize(worst.Name)} {Was(worst.Name)} the worst.")
			: earHint + " " + V("ear-thin", $"{Phrase.Capitalize(best.Name)} {Was(best.Name)} the best of it, and that's not saying much. {Phrase.Capitalize(worst.Name)} {Was(worst.Name)} the worst.",
				$"Nothing up there was strong. {Phrase.Capitalize(worst.Name)} {Was(worst.Name)} the weakest.");
		int earRank = EffectiveInstinct(ExecutiveVoice.Ear);
		if (earRank >= 4 && EarShowDetail(f) is { } detail) earClear += " " + detail;
		string deep = f.FullCoverage ? Line("the_ear") : null;
		if (earRank == 2 && !IsVoiceSilenced(ExecutiveVoice.Ear)) scene.Reads.Add(new CallLine { beat = RolodexSceneBeat.PassiveRead, voice = ExecutiveVoice.Ear, text = earHint });
		else Read(ExecutiveVoice.Ear, earHint, earClear, deep == null ? null : earClear + " " + deep);
		ScoutingQuestion detailedFollowUp = ScoutingQuestion.None;
		if (earRank >= 3 && act?.lifecycleStatus == ArtistLifecycleStatus.Active && string.IsNullOrEmpty(act.labelId)) {
			var earlier = last.Coverage >= .9f ? performances.LastOrDefault(o => o.Coverage >= .9f && o.Interpretation != null &&
				o.OccurredDay < last.OccurredDay)?.Interpretation : null;
			var advice = AdviseOnSet(earRank, last.Interpretation, earlier);
			string focus = advice.Focus switch {
				ScoutingQuestion.Vocals => "listen for whether the lead can carry a quieter number",
				ScoutingQuestion.Ensemble => "listen for whether the band stays together when the arrangement opens up",
				ScoutingQuestion.Material => "ask what they'd put on a record and listen for a hook",
				_ => null
			};
			if (earRank >= 5 && (!advice.ComparedTwoSets || advice.Move == EarMove.Rehearsal))
				detailedFollowUp = advice.Focus != ScoutingQuestion.None ? advice.Focus : advice.Move == EarMove.TalkTerms ? best.Q : worst.Q;
			string specificFollowUp = detailedFollowUp != ScoutingQuestion.None ? EarShowFollowUp(f, detailedFollowUp, kind) : null;
			string subject = EarShowSubject(advice.Focus);
			string next = advice.Move switch {
				EarMove.Listen when advice.ComparedTwoSets => $"I'd leave the offer in your pocket. If you go back, {focus}.",
				EarMove.Listen => $"If you go back, {specificFollowUp ?? focus}.",
				EarMove.Rehearsal => $"Ask to hear them rehearse before you offer anything. When you get there, {specificFollowUp}.",
				EarMove.TalkTerms when advice.ComparedTwoSets => $"Of what I heard both nights, I'd put the most stock in {subject}. Ask what they want for a record.",
				EarMove.Pass when advice.ComparedTwoSets => $"After both nights, I'd still have doubts about {subject}. I'd spend the next night on another act.",
				EarMove.TalkTerms when specificFollowUp != null => $"Before you set a date, {specificFollowUp}.",
				EarMove.Pass when specificFollowUp != null => $"If you still want to give them a chance, {specificFollowUp}.",
				_ => null
			};
			if (next != null && !IsVoiceSilenced(ExecutiveVoice.Ear)) scene.Reads.Add(new CallLine { beat = RolodexSceneBeat.PassiveRead, voice = ExecutiveVoice.Ear, text = next });
		}
		// The room's blind spot, where it falls on a weak read: that's the read the room may have done to them.
		var hidden = kind.HasValue ? axes.Where(a => a.Value < ScoutingImpressionPhrases.Middle && SceneRoomCharacter.Masks(kind.Value, a.Q) != null)
			.OrderBy(a => a.Value).Cast<(string Name, float Value, ScoutingQuestion Q)?>().FirstOrDefault() : null;
		if (hidden is { } h && (h.Q != detailedFollowUp || !f.FullCoverage || f.SittingIn > 0 && h.Q == ScoutingQuestion.Ensemble))
			Read(ExecutiveVoice.Ear, null,
				$"Mind the room: {SceneRoomCharacter.Masks(kind.Value, h.Q)}. Before I believed that about {h.Name}, I'd hear them in {SceneRoomCharacter.BetterRoomFor(h.Q)}.",
				null);

		// THE STREET: the gossip. Who stayed, who came in for them, who called for songs. Only what you saw.
		bool paying = f.Room != HeardRoom.TradeEvent;
		if (paying && f.Stayed.HasValue) {
			float stayed = f.Stayed.Value;
			string held = stayed >= .75f ? V("st-held", "They held the room start to finish.", "The room stayed put for them.")
				: stayed >= .5f ? V("st-half", kind == SceneRoomKind.TeenHop ? "Half the floor kept dancing; the other half went to find a soda."
					: "Half the room stayed with them; the other half found the bar.", "They kept about half the room.")
				: V("st-lost", "They lost the room before the end.", "The room drifted off while they played.");
			int arrived = f.Arrivals ?? 0;
			string came = arrived <= 0 ? V("st-none", "Nobody came through the door for them. The crowd was the room's, not theirs.", "Nobody I could see came in for them.")
				: arrived < 8 ? V("st-few", "A handful came in for their set. It's a start.", "A few came in just for them.")
				: arrived < 20 ? V("st-dozen", "A dozen or so walked in for their set. That's the start of a following.", "About a dozen came in for them. Small, but it's theirs.")
				: V("st-many", "A good crowd came in for them. Somebody in this town already knows their name.", "People came in for this act. That's a following, not a night out.");
			string calls = (f.Requests ?? 0) > 0 ? " " + V("st-calls", "And they were calling out for songs by name. Nobody does that for a house band.", "People shouted for their songs by name.") : "";
			string streetColor = Line("the_street");
			Read(ExecutiveVoice.Street, held, held + " " + came, held + " " + came + calls + (streetColor == null ? "" : " " + streetColor));
		}

		// THE SUIT: the accountant. Only when there's a figure to read: their ask, their paper, your roster.
		var prospect = Slate.FirstOrDefault(p => p.Artist?.artistId == artistId);
		if (act != null && !string.IsNullOrEmpty(act.labelId) && act.labelId != Label?.labelId) {
			string label = ChartManager.Instance?.GetLabelName(act.labelId) ?? "another label";
			Read(ExecutiveVoice.Suit, $"They're under paper with {label}. Whatever you heard, it isn't for sale.", null, null);
		} else if (prospect != null && act != null && CanTalkTerms(prospect)) {
			float ask = prospect.AskingAdvance;
			string verdict = "";
			if (SceneRoomCatalog.Get(last.RoomId) is { } room) {
				var (low, high) = TypicalAsk(room.Category);
				float mid = (low + high) / 2f;
				verdict = ask > mid * 1.4f ? $" Rich, for an act out of a {kindName ?? "room like that"}."
					: ask < mid * 0.7f ? " Cheap. Acts are usually cheap for a reason."
					: $" About what a {kindName ?? "room like that"} act asks.";
			}
			string askLine = $"They're asking ${ask:N0} up front.{verdict}";
			float cash = Label?.cashReserves ?? 0f;
			string money = cash > 0 ? ask >= cash ? " That's more than you have." : $" That's {Math.Max(1, (int)Math.Round(ask / cash * 100f))}% of the cash on hand." : "";
			string roster = Label == null ? "" : Label.HasRosterSpace
				? $" They'd be act {Label.CurrentRosterSize + 1} of {Label.maxRosterSize} on the roster."
				: $" And the roster's full: {Label.CurrentRosterSize} of {Label.maxRosterSize}. Somebody would have to go.";
			Read(ExecutiveVoice.Suit, askLine, askLine + money, askLine + money + roster);
		}

		AddFixerRivalRead(artistId, scene.Reads);

		// First-time teaching (the first-week card's first two lines): the Ear's honest verdict, at any instinct.
		if (FirstWeekLooking) {
			bool spokenFor = act != null && !string.IsNullOrEmpty(act.labelId) && act.labelId != Label?.labelId;
			bool roomHidWorst = hidden is { } hw && hw.Q == worst.Q;
			string teach = spokenFor
				? "Whatever I heard, they're spoken for. Hear somebody who isn't."
				: earRank < 2
				? "I can't tell you if they're any good. Ask somebody who can, or hear enough acts that you start to know."
				: earRank == 2
				? "One set gives you a lead. Another night tells you what they can do twice."
				: grade == EarSetGrade.Strong
				? "If you want them, go and talk to them now, while they're still packing up."
				: grade is EarSetGrade.Promising or EarSetGrade.Capable
				? "One night leaves questions. Hear them again, or talk to them if you want to know where they stand."
				: roomHidWorst
				? $"I can't judge {worst.Name} in a room like that. Hear them somewhere else, or hear somebody else, before you ask."
				: spread
				? $"{Phrase.Capitalize(worst.Name)} {Was(worst.Name)} the weak link. Hear somebody else before you ask anybody anything."
				: "Hear somebody else before you ask anybody anything.";
			if (!IsVoiceSilenced(ExecutiveVoice.Ear))
				scene.Reads.Add(new CallLine { beat = RolodexSceneBeat.PassiveRead, voice = ExecutiveVoice.Ear, text = teach });
		}

		// ── Off the stand ──
		var meeting = PreviewScoutingBusinessMeeting(artistId);
		string off = f.Solo ? $"{scene.ArtistName} comes off the stand." : $"{scene.ArtistName} come off the stand.";
		if (meeting?.SourceName is { Length: > 0 } speaker && speaker != scene.ArtistName) off += $" {speaker} does the talking for them.";
		names["lead"] = meeting?.SourceName ?? f.LeadSinger ?? (f.Solo ? scene.ArtistName : null);
		names["npc"] = AfterSetDrinkCompanion(artistId, AfterSetCompanion.Booker);
		facts["npc_present"] = names["npc"] != null ? "true" : null;
		scene.OffStage = (!f.Solo && kind != SceneRoomKind.TradeEvent ? Line("room_hook") : null) ?? off;
		if (paying && present > 0 && Line("room_event") is { } roomEvent)
			scene.OffStage += "\n\n" + roomEvent;
		scene.TalkPrompt = Line("choice_talk");
		return scene;
	}

	/// <summary>The Set, Talk and Table interpret rival news the player has received.</summary>
	private void AddFixerRivalRead(string artistId, List<CallLine> lines) {
		if (IsVoiceSilenced(ExecutiveVoice.Fixer)) return;
		int score = EffectiveInstinct(ExecutiveVoice.Fixer);
		if (score < 2) return;
		var offer = rivalOffers.Where(o => o.ArtistId == artistId && o.Status == RivalOfferStatus.Pending && o.Disclosure != RivalOfferDisclosure.Unknown)
			.OrderBy(o => o.KnownDay).LastOrDefault();
		var courtship = rivalCourtships.Where(c => c.ArtistId == artistId && CourtshipLive(c) && c.Known.Any(k => k.Delivered)).LastOrDefault();
		string text;
		if (offer != null) {
			string deadline = LocalSceneRoomService.Date(offer.DecisionDay).ToHeadlineString();
			text = score switch {
				2 => "Word is there's paper on the table. Find out when they have to answer.",
				3 => "Somebody else has an offer in front of them. Don't dawdle.",
				4 => $"{offer.RivalLabelName} has an offer on the table. They answer by {deadline}.",
				_ when offer.Disclosure == RivalOfferDisclosure.Disclosed =>
					$"{offer.RivalLabelName} has an offer on the table: {RivalTermsText(offer.Terms)}. They answer by {deadline}. That's your number to beat, and your deadline.",
				_ => $"{offer.RivalLabelName} has an offer on the table. They answer by {deadline}. Ask what they were offered before you put more money down."
			};
		} else if (courtship != null) {
			var word = courtship.Known.Where(k => k.Delivered).OrderBy(k => k.Day).Last();
			text = score switch {
				2 => "Somebody's looking at them. Ask if any paper's changed hands.",
				3 => "You're not the only one sniffing around this act.",
				4 => $"{courtship.RivalLabelName} has been asking about them. You're not the only one in the room.",
				_ => $"{courtship.RivalLabelName} has been asking about them. You heard it from {word.SourceName ?? "the street"}. " +
					(word.Stage == RivalCourtshipStage.Meeting ? "They've already sat down together." : "No sit-down as far as anybody's said.")
			};
		} else return;
		lines.Add(new CallLine { beat = RolodexSceneBeat.PassiveRead, voice = ExecutiveVoice.Fixer, text = text });
	}
}
