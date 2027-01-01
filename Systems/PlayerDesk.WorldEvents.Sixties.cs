using System;
using System.Collections.Generic;
using System.Linq;

// ============================================================================================
// E6: 1962-1969 HISTORICAL SPINE (SimTools/WorldEventsDirective.md §4-§5).
//
// Consumes existing sim curves/tables rather than duplicating them:
//  - HardRoadRules.CivilRightsActDate + HardRoadRules.FactsFor (Civil Rights Act, 2 Jul 1964)
//  - PlayerDesk.ExciseRepealDate / SingleListPrice (22 Jun 1965)
//  - RadioEra.BossRadioAdoption (Boss Radio, 12 May 1965)
//  - RadioEra.FmViability (FM rule, 1 Jul 1964 / 1 Jan 1967)
//
// Home-city escalation: Watts (los_angeles), Newark (newark), Detroit (detroit) upgrade from
// Headline to SetPiece when the player's label is based there.
// Strictly player-only. Zero global RNG.
// ============================================================================================
public partial class PlayerDesk {
	private void DeliverCivilRightsActSituation(WorldEventDef def, GameDate date) {
		// Consume HardRoadRules directly rather than duplicating town segregation facts.
		string sampleTown = Label?.homeCityId ?? "detroit";
		PlaceRoadFacts homeFacts = HardRoadRules.FactsFor(sampleTown, date, ActRoadGroup.Black);
		PlaceRoadFacts southFacts = HardRoadRules.FactsFor("memphis", date, ActRoadGroup.Black);
		string cityName = DistanceModel.GetCityById(sampleTown)?.name ?? sampleTown;

		string body =
			$"The Civil Rights Act is signed today. {HardRoadRules.FactsLine(homeFacts, cityName)} " +
			$"Farther south, practice lags the statute: {HardRoadRules.FactsLine(southFacts, "Memphis")} " +
			"An act on the road says they won't play a roped hall. They're not asking permission — they want to know where you stand.";

		var choices = new List<WorldEventChoice> {
			new("back_act", "Back the act and drop the roped date"),
			new("lean_on_act", "Lean on them to finish the booking")
		};
		worldEvents.ActiveSituations[def.Id] = date;
		DeliverWorldEvent(def, null, choices, body);
	}

	private void DeliverExciseRepealVisit(WorldEventDef def, GameDate date) {
		float before = SingleListPrice(date.AddDays(-1));
		float after = SingleListPrice(date);
		string body = $"Public Law 89-44 repealed the ten-percent federal excise tax today. List price drops from ${before:F2} to ${after:F2}. Cut the counter price, or pocket the extra four cents?";
		var choices = new List<WorldEventChoice> {
			new("cut_price", "Pass the cut to buyers"),
			new("keep_margin", "Hold the wholesale price")
		};
		DeliverWorldEvent(def, null, choices, body);
	}

	private void DeliverCityUnrestEvent(WorldEventDef def, string affectedCityId) {
		bool isHome = string.Equals(Label?.homeCityId, affectedCityId, StringComparison.OrdinalIgnoreCase);
		if (!isHome) {
			DeliverWorldEvent(def);
			return;
		}
		string city = DistanceModel.GetCityById(affectedCityId)?.name ?? affectedCityId;
		var homeDef = def with {
			Size = WorldEventSize.SetPiece,
			Channel = WorldEventChannel.Desk,
			RequiresPlayerChoice = true,
			SlipVerbs = "Check local deliveries, close the front desk if needed, and ring your acts in town."
		};
		string body = $"This isn't a wire story — it's happening on your own street in {city}. Deliveries stop, phones stay busy, and the room down the block went dark.";
		var choices = new List<WorldEventChoice> {
			new("check_on_acts", "Ring every act in town and shut the desk early"),
			new("keep_desk_open", "Stay behind the desk until curfew")
		};
		DeliverWorldEvent(homeDef, null, choices, body);
	}

	private void DeliverFmRuleActiveVisit(WorldEventDef def, GameDate date) {
		float viability = RadioEra.FmViability(date.year, date.month);
		string body = $"After three years of delays, FM non-duplication is finally biting (viability {viability:P0}). A late-night jock with four empty hours calls and asks what else is on your LP.";
		var choices = new List<WorldEventChoice> {
			new("send_full_lp", "Send the whole LP and let him pick"),
			new("pitch_single_only", "Tell him to stick to the single")
		};
		DeliverWorldEvent(def, null, choices, body);
	}

	private void DeliverMontereyVisit(WorldEventDef def, GameDate date) {
		string actName = Label?.roster?.FirstOrDefault()?.stageName ?? "your act";
		string body = $"A promoter calls about three days at the fairgrounds in Monterey. Little money up front, but every agent from both coasts will be watching {actName} in the grass.";
		var choices = new List<WorldEventChoice> {
			new("send_to_monterey", $"Send {actName} to Monterey"),
			new("pass_monterey", "Keep them on paying dates")
		};
		DeliverWorldEvent(def, null, choices, body);
	}

	private void DeliverWoodstockVisit(WorldEventDef def, GameDate date) {
		string actName = Label?.roster?.FirstOrDefault()?.stageName ?? "your act";
		string body = $"A promoter asks if {actName} will fly up to a farm in August. The roads are already choking and the stage runs on mud and promises.";
		var choices = new List<WorldEventChoice> {
			new("send_to_woodstock", $"Send {actName} to the farm"),
			new("pass_woodstock", "Skip the mud")
		};
		DeliverWorldEvent(def, null, choices, body);
	}

	private void DeliverRollingStoneVisit(WorldEventDef def, GameDate date) {
		string actName = Label?.roster?.FirstOrDefault()?.stageName ?? "your act";
		string body = $"A kid on the phone from San Francisco says he's starting a paper called Rolling Stone. He's never heard of your single and wants to talk about {actName}'s album.";
		var choices = new List<WorldEventChoice> {
			new("take_interview", "Talk to him for an hour"),
			new("brush_off_rs", "Send him a press bio and hang up")
		};
		DeliverWorldEvent(def, null, choices, body);
	}

	private void DeliverKingAssassinationSetPiece(WorldEventDef def, GameDate date) {
		LienHolder holder = lien?.Holder ?? LienHolder.Sawyer;
		string holderName = LienHolders.TryGetValue(holder, out var profile) ? profile.Name : "Your holder";
		string scene = holder switch {
			LienHolder.Sawyer =>
				$"The phone won't stop. {holderName} calls to say he's locking the club tonight — then asks if you'll still honor Friday's guarantee on the door.",
			LienHolder.Kubiak =>
				$"The phone won't stop. {holderName} rings round town before ten o'clock asking only one question: which of his jukeboxes burned.",
			LienHolder.Winters =>
				$"The phone won't stop. {holderName} calls from a payphone asking whether the memorial single rights are still open before someone else cuts one.",
			LienHolder.Floria =>
				$"The phone won't stop. A memo from {holderName}'s office advises cancelling weekend appearances \"pending insurance guidance.\"",
			LienHolder.Germain =>
				$"The phone won't stop. {holderName} calls to check what the Black stations are playing so his tribute copy doesn't sound behind the curve.",
			_ =>
				"The phone won't stop ringing. Black radio carries the night; shops and distributors close in some cities."
		};
		var choices = new List<WorldEventChoice> {
			new("listen_and_change", "Cancel the night's stops and listen"),
			new("keep_schedule", "Keep the appointments on the book")
		};
		DeliverWorldEvent(def, null, choices, scene);
	}

	private void DeliverApollo11SetPiece(WorldEventDef def, GameDate date) {
		LienHolder holder = lien?.Holder ?? LienHolder.Sawyer;
		string holderName = LienHolders.TryGetValue(holder, out var profile) ? profile.Name : "your holder";
		string body = "A Sunday night. Nobody wants anything from you. Nothing goes wrong. Pick where you watch them step onto the Moon.";
		var choices = new List<WorldEventChoice> {
			new("watch_bar", "At the corner bar"),
			new("watch_band", "At the band's house"),
			new("watch_office", "Alone at the office"),
			new("watch_holder", $"With {holderName}")
		};
		DeliverWorldEvent(def, null, choices, body);
	}

	private bool ApplySixtiesChoice(string eventId, string choiceId, out string message) {
		switch (eventId) {
			case WorldEvents.CivilRightsAct1964Id:
				if (choiceId == "back_act") {
					Label.reputation = Math.Min(1f, Label.reputation + 0.02f);
					worldEvents.DeckMemories.Add("Backed your act and dropped a roped-hall date in July 1964.");
					message = "You backed the band and lost the guarantee. Word got round every dressing room on the circuit.";
				} else {
					Label.reputation = Math.Max(0.05f, Label.reputation - 0.025f);
					worldEvents.DeckMemories.Add("Leaned on your act to play a roped hall in July 1964.");
					message = "They played the set and barely spoke to you in the parking lot afterwards.";
				}
				return true;

			case WorldEvents.ExciseRepeal1965Id:
				worldEvents.ExcisePriceChoice = choiceId;
				if (choiceId == "cut_price") {
					BumpHomeStationRapport(0.02f, 2);
					message = "You passed the four-cent repeal along to the counters. Buyers noticed.";
				} else {
					Label.cashReserves += 25f;
					message = "You held your wholesale price and pocketed the repeal margin (+$25 on open orders).";
				}
				return true;

			case WorldEvents.Watts1965Id:
			case WorldEvents.Newark1967Id:
			case WorldEvents.Detroit1967Id:
				if (choiceId == "check_on_acts") {
					Label.reputation = Math.Min(1f, Label.reputation + 0.015f);
					message = "You reached everyone on the roster before dark and locked the front desk.";
				} else {
					message = "You stayed by the switchboard until the street went quiet.";
				}
				return true;

			case WorldEvents.FmRuleActive1967Id:
				if (choiceId == "send_full_lp") {
					Label.reputation = Math.Min(1f, Label.reputation + 0.015f);
					worldEvents.DeckMemories.Add("Handed a full LP to a late-night FM jock in January 1967.");
					message = "He played side two front to back at one in the morning. Kids rang asking what it was.";
				} else {
					message = "You kept him on the single. He sounded disappointed and played somebody else's LP.";
				}
				return true;

			case WorldEvents.Monterey1967Id:
				if (choiceId == "send_to_monterey") {
					Label.reputation = Math.Min(1f, Label.reputation + 0.025f);
					worldEvents.DeckMemories.Add("Sent an act to Monterey Pop in June 1967.");
					message = "No fee to speak of, three agents calling Monday morning.";
				} else {
					message = "You kept them on the paying club dates. Safe money, quiet summer.";
				}
				return true;

			case WorldEvents.Woodstock1969Id:
				if (choiceId == "send_to_woodstock") {
					Label.reputation = Math.Min(1f, Label.reputation + 0.02f);
					worldEvents.DeckMemories.Add("Sent an act upstate to Woodstock in August 1969.");
					message = "They came back muddy, tired, and famous to people who never bought singles.";
				} else {
					message = "You skipped the mud and booked a dry hall.";
				}
				return true;

			case WorldEvents.RollingStone1967Id:
				if (choiceId == "take_interview") {
					Label.reputation = Math.Min(1f, Label.reputation + 0.02f);
					worldEvents.DeckMemories.Add("Took the Rolling Stone interview in November 1967.");
					message = "He asked about the album tracks nobody else bothered reading off the sleeve.";
				} else {
					message = "You mailed a bio sheet and moved on to the next call.";
				}
				return true;

			case WorldEvents.KingAssassination1968Id:
				if (choiceId == "listen_and_change") {
					Label.reputation = Math.Min(1f, Label.reputation + 0.02f);
					worldEvents.DeckMemories.Add("Cleared the calendar on 4 April 1968 and listened to Black radio.");
					message = "You cleared the desk, cancelled the night, and kept the radio on until morning.";
				} else {
					Label.reputation = Math.Max(0.05f, Label.reputation - 0.03f);
					worldEvents.DeckMemories.Add("Kept appointments on 4 April 1968.");
					message = "Half the calls never picked up. The ones who did remembered.";
				}
				return true;

			case WorldEvents.Apollo11_1969Id:
				worldEvents.Apollo11WatchSpot = choiceId;
				worldEvents.DeckMemories.Add($"Watched Apollo 11 land ({choiceId.Replace("watch_", "")}).");
				message = choiceId switch {
					"watch_bar" => "The bar went completely silent, then somebody bought a round nobody asked for.",
					"watch_band" => "Everyone on the sofa watched the grey picture till the boot hit dust. Nobody mentioned work.",
					"watch_office" => "Just you, the little television on the filing cabinet, and the humming street outside.",
					_ => "Even your holder didn't bring up the ledger once all night."
				};
				return true;

			default:
				message = "Noted.";
				return false;
		}
	}
}
