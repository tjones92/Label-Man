using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// The Set (SigningExperienceAudit §3.2): hears real sets through the desk, then builds the scene at Ear / Street / Suit /
/// Fixer 1, 2, 3 and 5 and checks that the Ear gives its first verdict at 2 and builds on it at higher ranks, that the
/// first-week teaching line speaks at any instinct and only while the card is on its first lines, that building the scene
/// is repeatable, and that the A&amp;R page stages it after a listen and lets the act go. Logs every scene's lines so the
/// prose can be read; windowed runs screenshot SimLogs/the-set-*.png.
///   --path . SimTools/TheSetChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Prints THE_SET_CHECKS_PASS / _FAIL.
/// </summary>
public partial class TheSetChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private static IEnumerable<Node> Nodes(Node root) {
		if (root.IsQueuedForDeletion()) yield break;
		yield return root;
		foreach (Node child in root.GetChildren()) foreach (var n in Nodes(child)) yield return n;
	}
	private async Task Frame(double settle = 0.1) {
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree().CreateTimer(settle), Timer.SignalName.Timeout);
	}
	private async Task Screenshot(string name) {
		if (DisplayServer.GetName() == "headless") return;
		await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath($"res://SimLogs/the-set-{name}.png"));
	}
	private static string Dump(SetScene s) => string.Join("\n", new[] { "  ROOM: " + string.Join(" / ", s.Room), "  SET: " + s.SetSnapshot,
		"  SONGS: " + string.Join(", ", s.Songs.Select(x => x.Title + (x.Original ? " (own)" : ""))) + (s.SongsNote != null ? " · " + s.SongsNote : "") }
		.Concat(s.Reads.Select(r => $"  {r.voice}: {r.text}")).Append("  OFF: " + s.OffStage));

	private void CheckEarAdvice() {
		var first = new ScenePerformanceSnapshot { Vocals = .50f, Execution = .62f, Material = .58f };
		var later = new ScenePerformanceSnapshot { Vocals = .85f, Execution = .74f, Material = .70f };
		Check(PlayerDesk.AdviseOnSet(2, first).Focus == ScoutingQuestion.None &&
			PlayerDesk.AdviseOnSet(3, first).Focus == ScoutingQuestion.Vocals, "Ear 3 gives a concrete question on a borderline first set");
		Check(PlayerDesk.AdviseOnSet(3, later, first).Move == PlayerDesk.EarMove.TalkTerms &&
			PlayerDesk.AdviseOnSet(4, later, first) == new PlayerDesk.EarAdvice(PlayerDesk.EarMove.Listen, ScoutingQuestion.Vocals, true),
			"Ear 4 weighs both sets and follows up on the biggest disagreement");
		Check(PlayerDesk.AdviseOnSet(5, later, first).Move == PlayerDesk.EarMove.Rehearsal &&
			PlayerDesk.AdviseOnSet(5, later).Move == PlayerDesk.EarMove.TalkTerms, "Ear 5 asks for a rehearsal when two sets leave a question");
		Check(PlayerDesk.AdviseOnSet(4, later, later) == new PlayerDesk.EarAdvice(PlayerDesk.EarMove.TalkTerms, ScoutingQuestion.Vocals, true) &&
			PlayerDesk.AdviseOnSet(4, new ScenePerformanceSnapshot { Execution = .32f, Material = .34f },
				new ScenePerformanceSnapshot { Execution = .37f, Material = .36f }) ==
				new PlayerDesk.EarAdvice(PlayerDesk.EarMove.Pass, ScoutingQuestion.Material, true),
			"Agreement names the strongest reason to talk terms or the lingering reason to pass");
	}

	private void CheckHouseBand() {
		var backed = new ScenePerformanceSnapshot { Vocals = .70f, Execution = .85f, Material = .73f, HouseBand = true };
		var alone = new ScenePerformanceSnapshot { Vocals = .70f, Execution = .85f, Material = .73f };
		Check(PlayerDesk.AdviseOnSet(4, alone, alone).Focus == ScoutingQuestion.Ensemble &&
			PlayerDesk.AdviseOnSet(4, backed, backed).Focus == ScoutingQuestion.Material, "The house band's playing is never the reason to sign");
		var rough = new ScenePerformanceSnapshot { Vocals = .60f, Execution = .30f, Material = .58f, HouseBand = true };
		Check(PlayerDesk.AdviseOnSet(3, rough).Focus != ScoutingQuestion.Ensemble, "A rough house band isn't the act's question to answer");
		var set = new ImpressionFacts { Key = "house", FullCoverage = true, Solo = true, Players = 1, SittingIn = 3, HouseBand = true, Vocals = .60f, Material = .62f, LeadSinger = "June" };
		foreach (float playing in new[] { .85f, .60f, .30f }) {
			set.Execution = playing;
			string line = ScoutingImpressionPhrases.Describe(set).First(x => x.Axis == "Playing").Read;
			Check(line.Contains("house band"), $"The notebook says whose playing it was at {playing}: {line}");
			GD.Print("   ear: " + PlayerDesk.EarShowDetail(set));
		}
		Check(ScenePerformanceService.InterpretAt(backed, "house-check", .1f, .1f, 1).HouseBand, "What the player hears keeps the house band");
	}

	private void CheckEarShowNotes() {
		var set = new ImpressionFacts { Key = "ear-show", FullCoverage = true, Vocals = .60f, LeadSinger = "June",
			SetSongs = 3, Originals = 1, OriginalTitle = "My Own Street", CoverTitle = "Old Standard" };
		Check(PlayerDesk.EarShowDetail(set).Contains("My Own Street"), "A mixed set names the original heard at the show");
		string songs = PlayerDesk.EarShowFollowUp(set, ScoutingQuestion.Material, SceneRoomKind.ListeningRoom);
		Check(songs.Contains("My Own Street") && songs.Contains("Old Standard"), "A material follow-up compares two songs the player actually heard");
		Check(PlayerDesk.EarShowFollowUp(set, ScoutingQuestion.Vocals, SceneRoomKind.ListeningRoom).Contains("June"), "A clear room lets the Ear name the lead singer in its follow-up");
		Check(PlayerDesk.EarShowFollowUp(set, ScoutingQuestion.Material, SceneRoomKind.Club).Contains("quieter room"), "A loud room changes the listening plan");
		set.SittingIn = 1;
		Check(PlayerDesk.EarShowDetail(set).Contains("sitting in") || PlayerDesk.EarShowDetail(set).Contains("guests"), "The Ear flags players who sat in");
		Check(PlayerDesk.EarShowFollowUp(set, ScoutingQuestion.Ensemble, SceneRoomKind.Coffeehouse).Contains("that lineup"), "A lineup question comes before blaming the room for the playing");
		set.SittingIn = 0;
		set.LeadVoices = 2;
		Check(PlayerDesk.EarShowFollowUp(set, ScoutingQuestion.Vocals, SceneRoomKind.ListeningRoom).Contains("who would sing"), "Shared leads prompt a first-side question");
		set.FullCoverage = false;
		Check(PlayerDesk.EarShowFollowUp(set, ScoutingQuestion.Material, SceneRoomKind.Club).Contains("whole set") &&
			!PlayerDesk.EarShowDetail(set).Contains("My Own Street"), "A partial set asks for complete coverage before using named songs");
	}

	private void CheckGigLines() {
		var facts = new Dictionary<string, string>();
		var names = new Dictionary<string, string>();
		int openingYear = GameDate.StartDate.year;
		foreach (var profile in GenreCatalog.All) {
			facts["genre"] = profile.Id;
			bool hasColor = GigLines.Pick("opening-set", "genre_color", facts, names) != null;
			Check(hasColor == GenreSupplyService.IsAvailableForNewSupply(profile.Genre, openingYear),
				$"{profile.Id}: genre color matches opening availability");
		}

		string[] DrawEvents(string reaction) {
			facts["crowd_reaction"] = reaction;
			return Enumerable.Range(0, 2000)
				.Select(i => GigLines.Pick("show-" + i, "room_event", facts, names)).ToArray();
		}
		var hooked = DrawEvents("hooked");
		var cold = DrawEvents("cold");
		Check(hooked.Where(line => line != null).Distinct().Count() == 2 && hooked.Count(line => line == null) > 1800,
			"Both room events appear, and most shows have neither");
		Check(cold.Where(line => line != null).Distinct().Count() == 1,
			"Only the pencil encounter is eligible when the crowd is cold");
		Check(hooked.SequenceEqual(DrawEvents("hooked")), "Room events are stable when a scene is rebuilt");
	}

	public override async void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			CheckGigLines();
			var grades = new[] { .47f, .48f, .56f, .64f, .72f }.Select(score => PlayerDesk.GradeSetMusic(null, score, score));
			Check(grades.SequenceEqual(Enum.GetValues<PlayerDesk.EarSetGrade>()), "An instrumental set uses the same five music grades");
			CheckEarAdvice();
			CheckEarShowNotes();
			CheckHouseBand();
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			string city = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--set-city="))?.Substring("--set-city=".Length) ?? "nashville";
			Check(desk.FoundLabel("The Set Checks", city, out string message), message);
			desk.DismissLienMorning();
			// Every set of the first day that can be heard before the hard stop, one act at a time.
			var bills = LocalSceneRoomService.Calendar(city, clock.CurrentDate)
				.Where(b => b.Status == SceneBillStatus.Scheduled).OrderBy(b => b.StartHour).ToList();
			var heard = new List<string>();
			foreach (var bill in bills) foreach (var slot in bill.Appearances.Where(a => a.EndHour <= clock.HardStopHour).OrderBy(a => a.StartHour)) {
				if (heard.Count >= 6) break;
				if (slot.StartHour < clock.CurrentHour) continue;
				clock.RestoreClock(LocalSceneRoomService.Date(bill.Day), slot.StartHour);
				if (desk.ListenSceneAppearance(bill.Id, ScenePerformanceService.EventId(bill, slot), out message)) heard.Add(slot.ArtistId);
			}
			Check(heard.Count >= 2, $"Heard {heard.Count} sets on the first day");
			Check(desk.FirstWeekCurrent == FirstWeekStep.Ask, "After a set the first-week card is on asking");

			var profile = desk.BaseInstinctProfile;
			var voices = new[] { ExecutiveVoice.Ear, ExecutiveVoice.Street, ExecutiveVoice.Suit, ExecutiveVoice.Fixer };
			void SetAll(int score) { profile.TheEar = score; profile.TheStreet = score; profile.TheSuit = score; profile.TheFixer = score; }
			foreach (string id in heard) {
				var scenes = new Dictionary<int, SetScene>();
				foreach (int score in new[] { 1, 2, 3, 5 }) {
					SetAll(score);
					var scene = desk.BuildSetScene(id);
					Check(scene != null && scene.Room.Count > 0 && !string.IsNullOrEmpty(scene.OffStage), $"{id}: a heard set builds a scene at {score}");
					GD.Print($"--- {scene.ArtistName} at {scene.RoomName}, every voice {score} ---\n" + Dump(scene));
					Check(Dump(desk.BuildSetScene(id)) == Dump(scene), $"{scene.ArtistName}: the scene is the same built twice");
					scenes[score] = scene;
				}
				var teach = scenes[1].Reads.Where(r => r.voice == ExecutiveVoice.Ear).ToList();
				Check(teach.Count == 1 && (teach[0].text.StartsWith("I can't tell you", StringComparison.Ordinal) || teach[0].text.Contains("spoken for", StringComparison.Ordinal)),
					"Ear 1: silent except the blunt first-week line");
				Check(scenes[1].Reads.All(r => r.voice == ExecutiveVoice.Ear), "Every voice at 1 is silent (teaching aside)");
				foreach (var v in voices.Skip(1)) {
					var low = scenes[3].Reads.Where(r => r.voice == v).Select(r => r.text).ToList();
					var high = scenes[5].Reads.Where(r => r.voice == v).Select(r => r.text).ToList();
					Check(low.Count <= 1 && high.Count == low.Count, $"{v}: one read at 3 and 5, or none at both");
					if (low.Count == 1 && v != ExecutiveVoice.Fixer) Check(high[0].StartsWith(low[0], StringComparison.Ordinal), $"{v}: the deep read builds on the hint");
				}
				var ear2 = scenes[2].Reads.Where(r => r.voice == ExecutiveVoice.Ear).ToList();
				var ear3 = scenes[3].Reads.Where(r => r.voice == ExecutiveVoice.Ear).ToList();
				var ear5 = scenes[5].Reads.Where(r => r.voice == ExecutiveVoice.Ear).ToList();
				Check(ear2.Count == 2 && ear2[0].text == ear3[0].text && !ear2[1].text.StartsWith("I can't tell you", StringComparison.Ordinal),
					"Ear 2 gives a first verdict without changing the stored hearing or contradicting its teaching line");
				Check(ear3.Count >= 2 && ear5.Count >= 2 && ear5[0].text.StartsWith(ear3[0].text, StringComparison.Ordinal),
					"Ear 3 gives a hint plus the teaching verdict; Ear 5 builds on the same hint");
				Check(!ear3.Last().text.StartsWith("I can't tell you", StringComparison.Ordinal), "A strong Ear's teaching line is a verdict, not a shrug");
			}

			// The teaching line goes with the first-week card.
			var savedCard = desk.CaptureFirstWeekForChecks();
			desk.PutAwayFirstWeek();
			SetAll(1);
			Check(desk.BuildSetScene(heard[0]).Reads.Count == 0, "Card away, every voice at 1: nobody speaks");
			desk.RestoreFirstWeekForChecks(savedCard);
			SetAll(5);   // the screenshot shows every voice

			// The A&R page stages the set, then lets the act go.
			AddChild(GD.Load<PackedScene>("res://MainMenu.tscn").Instantiate());
			await Frame();
			var panel = Nodes(this).OfType<PlayerDeskPanel>().Single();
			panel.OpenAtTab("A&R"); await Frame(0.5);
			void StageSet() => typeof(PlayerDeskPanel).GetMethod("OpenTheSet", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(panel, new object[] { desk });
			StageSet();
			panel.OpenAtTab("A&R"); await Frame(0.5);
			var staged = desk.BuildSetScene(desk.Slate.Last().Artist.artistId);
			bool Shows(string text) => Nodes(panel).OfType<Label>().Any(l => l.IsVisibleInTree() && l.Text.Contains(text, StringComparison.Ordinal));
			Button Visible(string text) => Nodes(panel).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text == text);
			Button Leave() => Visible("KEEP THE CARD") ?? Visible("LET THEM GO");
			Check(Shows(staged.ArtistName) && !Shows(staged.OffStage) && Leave() == null, "The first beat gives the room time before the choices");
			Check(Nodes(panel).OfType<Label>().Where(l => l.IsVisibleInTree() && l.Text is "ORIGINAL" or "COVER").All(l => l.AutowrapMode == TextServer.AutowrapMode.Off), "Setlist source labels do not wrap vertically");
			int afterListen = desk.NowMinute;
			Visible("LISTEN CLOSELY").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(desk.NowMinute == afterListen, "Revealing the second beat spends no simulation time");
			Check(Shows(staged.OffStage) && Shows(staged.ArtistName), "After a listen, the page is the set: the act comes off the stand");
			Check((Visible("TALK TO THEM") ?? Visible("SIT DOWN ON TERMS")) != null && Leave() != null, "Two things to do: talk to them or sort their card");
			await Frame(0.6);
			Check((Visible("TALK TO THEM") ?? Visible("SIT DOWN ON TERMS")).HasMeta("first_week_glow") && Leave().HasMeta("first_week_glow"),
				"First-week guidance presents both choices after the set");
			Check(Visible("FIND A SET") == null, "The scene takes the page; the finder waits");
			await Frame(0.4);
			await Screenshot("scene");
			Leave().EmitSignal(Button.SignalName.Pressed);
			await Frame(0.5);
			Check(Visible("FIND A SET") != null && !Shows(staged.OffStage), "Sorting the card puts the finder back");
			Check(desk.ScoutingDossiers.Any(d => d.ArtistId == staged.ArtistId), "The act keeps a card after you leave");
			// An act already looking for a deal goes straight to terms, on another page; this is about the talk, so nobody has asked this one yet.
			ArtistManager.Instance.GetArtist(staged.ArtistId).prospectMarketStatus = ProspectMarketStatus.Latent;
			StageSet();
			panel.OpenAtTab("A&R");
			await Frame();
			Visible("LISTEN CLOSELY").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			var liveVenue = panel.GetNode<Control>("LiveSet");
			Visible("TALK TO THEM").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			var talk = desk.BuildTalkScene(staged.ArtistId);
			Check(liveVenue.IsVisibleInTree() && Shows(talk.Setting) && Shows(staged.RoomName), "Talking keeps the stage and backdrop on screen");
			Check(!panel.GetNode<Control>("CityMapOverlay").IsVisibleInTree(), "The paper layout stays closed during the venue talk");
			var line = talk.Options.First(o => o.Enabled && o.Verb is TalkVerb.NextSet or TalkVerb.Watch or TalkVerb.Unwatch);
			Visible("▸  " + line.Line).EmitSignal(Button.SignalName.Pressed);
			await Frame();
			var updated = desk.BuildTalkScene(staged.ArtistId);
			Check(liveVenue.IsVisibleInTree() && updated.Lines.Count > talk.Lines.Count && Shows(updated.Lines.Last().text), "The reply appears inside the venue");
			var replyLabel = Nodes(liveVenue).OfType<Label>().First(l => l.Text == updated.Lines.Last().text);
			var dialogue = Nodes(liveVenue).OfType<ScrollContainer>().Single(s => s.Name == "SetDialogueTape");
			Check(dialogue.GetGlobalRect().Intersects(replyLabel.GetGlobalRect()), "The latest answer is in view after saying a line");
			await Screenshot("talk");
			Visible("END THE CONVERSATION").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(!liveVenue.IsVisibleInTree() && Visible("FIND A SET") != null, "Ending the conversation goes back to the act notebook");
			Check(desk.BuildTalkScene(staged.ArtistId).Lines.Count < updated.Lines.Count, "The ended transcript clears normally");
			GD.Print($"THE_SET_CHECKS_PASS ({checks} checks)");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr("THE_SET_CHECKS_FAIL: " + e.Message + "\n" + e.StackTrace);
			GetTree().Quit(1);
		}
	}
}
