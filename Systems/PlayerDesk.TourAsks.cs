using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>LiveTouringDirective.md §4.2 and §4.6: asking for a different route or a free date, and helping with the
/// costs. The label never charges the act silently: a gift is a gift, a loan is on paper.</summary>
public partial class PlayerDesk {
	/// <summary>How far off the route a town can be and still be asked for, and how close to home a free day has to be.</summary>
	public const double RouteReachMiles = 300, HomeDriveMiles = 250;
	/// <summary>Half of what a date clears goes against a road loan until it is paid.</summary>
	public const float LoanRepayShare = .5f;

	private readonly Dictionary<string, float> roadLoans = new(StringComparer.Ordinal);

	public float RoadLoanOwed(string artistId) => roadLoans.GetValueOrDefault(artistId);

	private static bool RouteCanChange(Tour t) => t.Kind is not (TourKind.TeenPackage or TourKind.CountryPackage or TourKind.TheatreWeek or TourKind.SupportSlot);

	/// <summary>Towns near enough to this route to be worth asking for.</summary>
	public IReadOnlyList<string> RouteChoices(Tour t) {
		if (t == null || !RouteCanChange(t) || t.Dates.Count == 0) return Array.Empty<string>();
		var booked = t.Dates.Select(d => d.PlaceId).ToHashSet(StringComparer.Ordinal);
		string country = ScenePlaceRegistry.Get(t.Dates[0].PlaceId)?.CountryCode;
		return ScenePlaceRegistry.All.Where(p => p.CountryCode == country && !booked.Contains(p.Id)
				&& t.Dates.Any(d => TourRules.Miles(d.PlaceId, p.Id) <= RouteReachMiles))
			.OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => p.Id).ToList();
	}

	private bool CanSay(Tour t, out string message) {
		if (t == null || t.Status != TourStatus.Offered) { message = "That offer has been answered."; return false; }
		if (t.Asked) { message = "You've had your say on this one."; return false; }
		return RequireMinutes(TourWordMinutes, out message);
	}

	public bool AskRoute(Tour t, string placeId, out string message) {
		if (!CanSay(t, out message)) return false;
		if (!RouteCanChange(t)) { message = "The route goes with the bill. There's nothing to move."; return false; }
		if (!RouteChoices(t).Contains(placeId)) { message = "That's too far out of the way to ask."; return false; }
		SpendMinutes(TourWordMinutes);
		t.Asked = true; t.Wish = TourWish.Route; t.AskPlaceId = placeId;
		message = $"You ask them to bring it through {TourTown(placeId)}.";
		Changed?.Invoke();
		return true;
	}

	public bool AskFreeDate(Tour t, int day, out string message) {
		if (!CanSay(t, out message)) return false;
		if (t.Dates.Count < 2 || t.Dates.All(d => d.Day != day)) { message = "There's no date that day to leave out."; return false; }
		SpendMinutes(TourWordMinutes);
		t.Asked = true; t.Wish = TourWish.FreeDate; t.AskDay = day;
		message = $"You ask them to leave {LocalSceneRoomService.Date(day).ToShortString()} free.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>What the agent grants, once the dates are settled. Routing and how much they listen decide it.</summary>
	private string GrantChanges(SimulatedArtist a, Tour t, float ear, RoadTemper temper) {
		string home = ScenePlaceRegistry.Get(a.geography?.basePlaceId)?.Id ?? ScenePlaceRegistry.Get(Label.homeCityId)?.Id;
		if (t.Wish == TourWish.Route && t.AskPlaceId != null) {
			string town = TourTown(t.AskPlaceId);
			if (!BandLife.Chance(t.Id + "|route", .25f + .4f * ear + .3f * temper.KnowHow)) return $" {town} can't be fitted in.";
			// The date whose swap adds the least driving.
			double Added(int i) {
				string before = i == 0 ? home : t.Dates[i - 1].PlaceId, after = i == t.Dates.Count - 1 ? home : t.Dates[i + 1].PlaceId;
				return TourRules.Miles(before, t.AskPlaceId) + TourRules.Miles(t.AskPlaceId, after)
					- TourRules.Miles(before, t.Dates[i].PlaceId) - TourRules.Miles(t.Dates[i].PlaceId, after);
			}
			int at = Enumerable.Range(0, t.Dates.Count).OrderBy(Added).First();
			var date = t.Dates[at];
			date.PlaceId = t.AskPlaceId;
			return $" They'll play {town} on {LocalSceneRoomService.Date(date.Day).ToShortString()}.";
		}
		if (t.Wish == TourWish.FreeDate) {
			string when = LocalSceneRoomService.Date(t.AskDay).ToShortString();
			int at = t.Dates.FindIndex(d => d.Day == t.AskDay);
			if (at < 0) return $" {when} is free: the dates stop short of it.";
			if (t.Dates.Count < 2 || !BandLife.Chance(t.Id + "|free", .3f + .5f * ear + .2f * temper.LongView)) return $" {when} stays booked.";
			// Near enough on either side and they drive home; otherwise it is a night off wherever they are.
			var near = new[] { at - 1, at + 1 }.Where(i => i >= 0 && i < t.Dates.Count).Select(i => t.Dates[i].PlaceId);
			t.HomeThatDay = near.Any(p => TourRules.Miles(p, home) <= HomeDriveMiles);
			t.FreeDay = t.AskDay;
			t.Dates.RemoveAt(at);
			return t.HomeThatDay ? $" {when} is free, and they can get home for it." : $" {when} is free, but they'll be too far out to get home.";
		}
		return "";
	}

	/// <summary>Rooms, food and gas for the dates still to play.</summary>
	public float RoadCosts(Tour t) {
		SimulatedArtist a = t == null ? null : ArtistManager.Instance?.GetArtist(t.ArtistId);
		if (a == null) return 0f;
		int people = a.members.Count(m => m.isActive && m.lifeState == MemberLifeState.Active);
		bool package = t.Kind is TourKind.TeenPackage or TourKind.CountryPackage;
		string at = t.LastPlace;
		double total = 0;
		foreach (var d in t.Dates.Where(d => !d.Played)) {
			total += (RoomPerHead + FoodPerHead) * people + (package ? 0 : TourRules.Miles(at, d.PlaceId) * TourGasPerMile);
			at = d.PlaceId;
		}
		return (float)Math.Ceiling(total);
	}

	/// <summary>Offer to carry the costs, as a gift or a loan. Before the answer it is a promise, paid only if they go.</summary>
	public bool HelpWithTour(Tour t, RoadHelp help, out string message) {
		SimulatedArtist a = t == null ? null : ArtistManager.Instance?.GetArtist(t.ArtistId);
		if (a == null || help == RoadHelp.None || t.Status is not (TourStatus.Offered or TourStatus.Booked)) { message = "There's no tour to help with."; return false; }
		if (t.Help != RoadHelp.None) { message = "You've already said what you'll cover."; return false; }
		float cost = RoadCosts(t);
		if (cost <= 0f) { message = "There's nothing left to pay for."; return false; }
		if (Label.cashReserves < cost) { message = $"That's ${cost:N0}, and you don't have it."; return false; }
		if (!RequireMinutes(TourErrandMinutes, out message)) return false;
		SpendMinutes(TourErrandMinutes);
		t.Help = help;
		if (t.Status == TourStatus.Booked) message = PayTheirWayNow(a, t);
		else message = help == RoadHelp.Gift ? $"You say you'll cover their rooms and gas, about ${cost:N0}."
			: $"You say you'll lend them the road money, about ${cost:N0}.";
		Changed?.Invoke();
		return true;
	}

	private string PayTheirWayNow(SimulatedArtist a, Tour t) {
		float cost = RoadCosts(t);
		if (Label.cashReserves < cost) { t.Help = RoadHelp.None; return "You can't find the road money you promised."; }
		Label.cashReserves -= cost;
		Label.monthlyExpenses += cost;
		t.Support = t.SupportPaid = cost;
		string text;
		if (t.Help == RoadHelp.Loan) {
			roadLoans[a.artistId] = RoadLoanOwed(a.artistId) + cost;
			text = $"You lend them ${cost:N0} for the road, to come back out of what they clear.";
		} else {
			foreach (var m in a.members.Where(m => m.isActive)) memberTrust[m.personId] = Math.Min(1f, memberTrust.GetValueOrDefault(m.personId, .5f) + .03f);
			text = $"You give them ${cost:N0} for rooms and gas.";
		}
		AddOfficePaper("Road money", $"{a.stageName}: {text}");
		return text;
	}

	private float RepayRoadLoan(SimulatedArtist a, float cleared) {
		float owed = RoadLoanOwed(a.artistId);
		if (owed <= 0f || cleared <= 0f) return 0f;
		float paid = Math.Min(owed, cleared * LoanRepayShare);
		roadLoans[a.artistId] = owed - paid;
		Label.cashReserves += paid;
		Label.monthlyRevenue += paid;
		return paid;
	}

	/// <summary>Money not spent on the road comes back, and off the loan if it was one.</summary>
	private void ReturnUnspent(SimulatedArtist a, Tour t) {
		if (t.Support <= 0f) return;
		float back = t.Help == RoadHelp.Loan ? Math.Min(t.Support, RoadLoanOwed(a.artistId)) : t.Support;
		if (t.Help == RoadHelp.Loan) roadLoans[a.artistId] = RoadLoanOwed(a.artistId) - back;
		Label.cashReserves += back;
		Label.monthlyExpenses -= back;
		t.Support = 0f;
	}
}
