using System;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
	private void DrawPencilledErrand(PlayerDesk desk, PlayerDesk.PlayerStop stop) {
		var errand = desk.ErrandAt(stop.StopId);
		if (errand != null) {
			var date = LocalSceneRoomService.Date(errand.Day);
			Body($"Pencilled in for {date.DayName}, {date.ShortMonthName} {date.day}.");
		}
		var pencil = Btn(errand == null ? "PENCIL IN A VISIT…" : "MOVE PENCILLED VISIT…");
		pencil.Pressed += () => {
			var dialog = PaperModal.Open(this, $"VISIT {stop.DisplayName.ToUpperInvariant()}", 540);
			var days = Option();
			int today = desk.SceneDay;
			int end = Math.Min(today + PlayerDesk.ErrandPlanningDays - 1, LocalSceneRoomService.Day(GameDate.EndDate));
			for (int day = today; day <= end; day++) {
				var date = LocalSceneRoomService.Date(day);
				string prefix = day == today ? "Today · " : day == today + 1 ? "Tomorrow · " : "";
				days.AddItem($"{prefix}{date.DayName}, {date.ShortMonthName} {date.day}", day);
			}
			days.Select(Math.Clamp((errand?.Day ?? today) - today, 0, end - today));
			dialog.Body.AddChild(days);
			dialog.AddButton("CANCEL", null);
			dialog.AddButton("WRITE IN THE DIARY", () => {
				bool ok = desk.PencilErrand(stop.StopId, days.GetSelectedId(), out string message);
				Say(message, ok);
				RefreshKeepingScroll();
			}, PaperModal.ButtonKind.Primary);
		};
		content.AddChild(pencil);
	}

	private void DrawPromisedListens(PlayerDesk desk, PlayerDesk.PlayerStop station) {
		foreach (var entry in desk.Rolodex.Where(e => e.stationId == station.StationId && !string.IsNullOrEmpty(e.appointmentRecordId))) {
			string recordId = entry.appointmentRecordId;
			string title = desk.TitleForRecord(recordId);
			Body($"{entry.displayName} is expecting “{title}”.");
			if (desk.AcetatesFor(recordId) > 0) {
				var bring = Btn($"HAND OVER THE PROMISED ACETATE ({PlayerDesk.TaskTime(PlayerDesk.DeliverAcetateMinutes)})");
				bring.Pressed += () => Act(() => {
					bool ok = desk.DeliverAcetateToStation(recordId, station.StationId, out string message);
					Say(message, ok);
					return ok;
				});
				content.AddChild(bring);
			} else if (desk.StockFor(recordId)?.PromoRemaining > 0 && !desk.IsMasterOut(recordId)) {
				var bring = Btn($"WAIT WITH THE PROMISED COPY ({PlayerDesk.TaskTime(PlayerDesk.WaitForHimMinutes)})");
				bring.Pressed += () => {
					var call = desk.WaitForHimAtStation(station.StopId, recordId, out string message);
					Say(message, call != null);
					if (call != null) ShowStreetPage(StreetPage.StationCall);
				};
				content.AddChild(bring);
			}
		}
	}
}
