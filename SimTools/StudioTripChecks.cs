using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Out-of-town studio trips in every way of travelling: the hours, the money and the log must be what the booking sheet
/// quoted, and no booking may take the fare and then fail. Checks acts of one, four and more, the last bus, the cab's
/// range, an overnight trip through save and load, and a trip saved before the way of travelling was kept.
///   --headless --path . SimTools/StudioTripChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Prints STUDIO_TRIP_CHECKS_PASS / _FAIL.
/// </summary>
public partial class StudioTripChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private static bool Same(float a, float b) => Math.Abs(a - b) < .01f;

	public override async void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Studio Trips", "detroit", out string message), message);
			desk.DismissLienMorning();
			var label = desk.Label; var start = clock.CurrentDate;
			int today = LocalSceneRoomService.Day(start);

			int Size(SimulatedArtist a) => a.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).Select(m => m.personId).Distinct().Count();
			var free = ArtistManager.Instance.GetAllArtists().Where(a => a.labelId != null && a.lifecycleStatus == ArtistLifecycleStatus.Active && Size(a) > 0 &&
				LocalSceneRoomService.StudioParticipantsFree(label.labelId, a.members.Select(m => m.personId), start, 0, 1440) &&
				LocalSceneRoomService.StudioParticipantsFree(label.labelId, a.members.Select(m => m.personId), start.NextDay(), 0, 1440)).OrderBy(a => a.artistId, StringComparer.Ordinal).ToList();
			var acts = new[] { free.First(a => Size(a) == 1), free.First(a => Size(a) == 4), free.OrderByDescending(Size).First() };
			foreach (var a in acts) {
				ChartManager.Instance.GetLabelById(a.labelId)?.roster.Remove(a);
				a.labelId = label.labelId; label.roster.Add(a);
			}
			var song = new List<PlayerDesk.MaterialChoice> { new() { Kind = PlayerDesk.MaterialKind.Original, Title = "Trip Side", Detail = "their own" } };
			// Every specialist room knows the label: an earlier date there, so the doors are open and only the trip is in question.
			var clean = desk.CaptureState();
			clean.StudioVisits ??= new();
			int parts = Enum.GetValues<StudioSectionKind>().Length;
			foreach (var city in DistanceModel.GetCities().Where(c => StudioRoomCatalog.HasSpecialist(c.cityId, c.parentRegionId))) {
				string id = StudioRoomCatalog.SpecialistId(city.cityId);
				clean.StudioVisits.Add(new StudioVisit { SessionId = "intro:" + id, RoomId = id, RoomName = StudioRoomCatalog.ById(id, out _).Name, CityId = city.cityId, EngineerId = id + "|house",
					EngineerName = "Fixture", ArtistId = "intro-fixture", Date = start, FlaggedParts = new(new int[parts]) });
			}
			void Reset(string home, PlayerDesk.CarKind car, PlayerDesk.TransportMode mode, int hour) {
				if (!desk.RestoreState(clean, out string why)) throw new InvalidOperationException("reset: " + why);
				label = desk.Label;   // loading puts the saved home town back
				typeof(PlayerDesk).GetField("currentCityId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(desk, null);
				label.homeCityId = home; label.homeRegion = DistanceModel.GetCityById(home).parentRegionId;
				desk.SetCarForChecks(car);
				if (car == PlayerDesk.CarKind.Gone) desk.SetTransportMode(mode, out _);
				clock.RestoreClock(start, hour); label.cashReserves = 5000f;
			}
			SimulatedArtist Live(SimulatedArtist a) => ArtistManager.Instance.GetArtist(a.artistId);

			var ways = new (PlayerDesk.CarKind Car, PlayerDesk.TransportMode Mode)[] {
				(PlayerDesk.CarKind.Original, PlayerDesk.TransportMode.Car), (PlayerDesk.CarKind.Used, PlayerDesk.TransportMode.Car),
				(PlayerDesk.CarKind.Gone, PlayerDesk.TransportMode.Bus), (PlayerDesk.CarKind.Gone, PlayerDesk.TransportMode.Taxi) };
			var booked = new HashSet<string>(); var locks = new HashSet<string>();
			foreach (var way in ways) foreach (string home in new[] { "detroit", "philadelphia", "nashville" }) foreach (var act in acts) {
				Reset(home, way.Car, way.Mode, 9);
				int n = Size(act);
				foreach (var offer in desk.StudioRoomIds().Select(id => desk.StudioOffer(id, act.artistId)).Where(o => !o.Local).ToList()) {
					string trip = $"{way.Car}/{way.Mode} {home} to {offer.Room.CityId}, act of {n}";
					var real = desk.TravelQuote(home, offer.Room.CityId);
					int cabs = (n + 1 + 3) / 4;
					float band = way.Mode switch { PlayerDesk.TransportMode.Bus => 2 * n * real.Cost, PlayerDesk.TransportMode.Taxi => 2 * (cabs - 1) * real.Cost, _ => 0f };
					if (offer.Mode != way.Mode || offer.DriveHours != real.Hours || !Same(offer.Gas, real.Cost + band) || !Same(offer.BandFares, band)) throw new InvalidOperationException($"wrong quote, {trip}: {offer.DriveHours}h ${offer.Gas}");
					if (offer.NoRide != null) {
						if (way.Mode != PlayerDesk.TransportMode.Taxi || offer.Locked != offer.NoRide) throw new InvalidOperationException("only a cab has a range: " + trip);
						booked.Add("cab refused"); continue;
					}
					if (offer.Locked != null) { locks.Add(offer.Locked); continue; }
					// Every start of the day: a booking either takes exactly what it quoted and starts, or takes nothing.
					for (int hour = 9; hour <= 20; hour++) {
						Reset(home, way.Car, way.Mode, hour);
						float before = label.cashReserves;
						var quote = desk.StudioOffer(offer.Room.Id, act.artistId);
						bool ok = quote.Overnight ? desk.DriveUpForStudio(Live(act), offer.Room.Id, out message)
							: desk.StartSession(Live(act), song, quote.Tier, 3, out message, overrideRefusal: true, roomId: offer.Room.Id);
						if (!ok) {
							if (!Same(before, label.cashReserves) || !desk.AtHome || desk.InStudio || desk.ActiveStudioTrip != null) throw new InvalidOperationException($"refused after paying or leaving, {trip} at {hour}: {message}");
							continue;
						}
						float spent = before - label.cashReserves;
						if (quote.Overnight) {
							if (!Same(spent, quote.Gas) || clock.CurrentHour != hour + quote.DriveHours && clock.CurrentHour != (hour + quote.DriveHours) % 24) throw new InvalidOperationException($"trip up cost {spent}, quoted {quote.Gas}, {trip}");
						} else {
							var s = desk.Session;
							float rest = s.Cost;   // the room, and the house players the owner insists on
							if (!Same(spent, quote.Gas + rest) || s.StartMinute != (hour + quote.DriveHours) * 60) throw new InvalidOperationException($"date cost {spent}, quoted {quote.Gas + rest}, {trip}");
							string line = s.ActionLog.First(x => x.Contains("with the band"));
							bool says = way.Mode == PlayerDesk.TransportMode.Car ? line.StartsWith("Drove ") && line.Contains(" gas)") : line.StartsWith("Took ") && line.Contains(" in fares)");
							if (!says || !line.Contains($"{quote.DriveHours}h") || !line.Contains($"${quote.Gas:N0}")) throw new InvalidOperationException($"the log says \"{line}\", {trip}");
						}
						if (booked.Add($"{way.Mode} {(quote.Overnight ? "overnight" : "same day")}{(n > 3 ? " group" : "")}")) GD.Print($"STUDIO_TRIP {trip}: {quote.DriveHours}h ${quote.Gas:N0} (band ${quote.BandFares:N0})");
					}
				}
			}
			foreach (string why in locks.Take(6)) GD.Print("STUDIO_TRIP locked: " + why);
			GD.Print("STUDIO_TRIP covered: " + string.Join("; ", booked.OrderBy(b => b, StringComparer.Ordinal)));
			foreach (string must in new[] { "Car same day", "Car overnight", "Bus same day", "Bus same day group", "Bus overnight", "Bus overnight group", "cab refused" })
				Check(booked.Contains(must), $"covered: {must}, every start from 9 AM to 8 PM pays the quote or nothing");

			// The overnight bus trip, saved half way.
			var four = acts[1];
			string there = null, from = null;
			foreach (string home in new[] { "detroit", "philadelphia", "nashville" }) {
				Reset(home, PlayerDesk.CarKind.Gone, PlayerDesk.TransportMode.Bus, 9);
				there = desk.StudioRoomIds().Select(id => desk.StudioOffer(id, four.artistId)).FirstOrDefault(o => o.Overnight && o.Locked == null)?.Room.Id;
				if (there != null) { from = home; break; }
			}
			Check(there != null, "there is an overnight bus trip to take, from " + from);
			Check(desk.DriveUpForStudio(Live(four), there, out message), message);
			var saved = desk.CaptureState();
			Check(saved.StudioTrip.Mode == PlayerDesk.TransportMode.Bus && desk.RestoreState(saved, out message) && desk.ActiveStudioTrip.Mode == PlayerDesk.TransportMode.Bus, "the way of travelling is saved with the trip " + message);
			var old = System.Text.Json.JsonSerializer.Deserialize<StudioTrip>("{\"ArtistId\":\"a\",\"DriveHours\":4}", new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
			Check(old.Mode == PlayerDesk.TransportMode.Car, "an older trip with no way kept reads as the drive it was quoted as");
			var bad = desk.CaptureState(); bad.StudioTrip.Mode = (PlayerDesk.TransportMode)9;
			Check(!desk.RestoreState(bad, out message), "a damaged trip is refused: " + message);

			// The last bus, and money for only the player's own ticket.
			Reset(from, PlayerDesk.CarKind.Gone, PlayerDesk.TransportMode.Bus, clock.RegularWorkdayEndHour + 1);
			Check(!desk.DriveUpForStudio(Live(four), there, out message) && message.Contains("last bus") && desk.AtHome, "after the last bus: " + message);
			Reset(from, PlayerDesk.CarKind.Gone, PlayerDesk.TransportMode.Bus, 9);
			label.cashReserves = desk.StudioOffer(there, four.artistId).HomeCost + 1;
			float had = label.cashReserves;
			Check(!desk.DriveUpForStudio(Live(four), there, out message) && message.Contains("fares") && Same(had, label.cashReserves), "one ticket's money doesn't take a band: " + message);

			// What each home town can reach, by car and by bus.
			foreach (var way in new[] { ways[0], ways[2] }) {
				var thin = new List<string>();
				foreach (var city in DistanceModel.GetCities()) {
					Reset(city.cityId, way.Car, way.Mode, 9);
					int near = desk.ReachableCities().Count(c => desk.TravelQuote(city.cityId, c.cityId).Hours <= PlayerDesk.MaxOvernightDriveHours);
					var away = desk.StudioRoomIds().Select(id => desk.StudioOffer(id, four.artistId)).Where(o => !o.Local).ToList();
					if (near < 2 || away.Count == 0) thin.Add($"{city.cityId} ({near} towns, {away.Count} studios away)");
				}
				GD.Print($"STUDIO_TRIP by {way.Mode}, home towns with under two towns in a day or no studio away: " + string.Join(", ", thin));
			}

			GD.Print($"STUDIO_TRIP_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"STUDIO_TRIP_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
