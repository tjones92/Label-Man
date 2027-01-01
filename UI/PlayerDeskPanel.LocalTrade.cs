using Godot;

public partial class PlayerDeskPanel {
	private void DrawCounterTradeLeads(PlayerDesk desk, PlayerDesk.PlayerStop stop) {
		foreach (var lead in desk.CounterTradeLeads(stop)) DrawTradeLead(lead);
	}

	private void DrawTradeLead(PlayerDesk.LocalTradeLead lead) {
		Body(lead.Detail);
		var open = Btn($"OPEN {lead.DestinationName.ToUpperInvariant()}");
		open.Pressed += () => OpenSellingStop(lead.DestinationId, lead.RecordId);
		content.AddChild(open);
	}

	private void DrawRoomTrade(PlayerDesk desk, TimeManager time, SceneRoomProfile room) {
		string recordId = selectedTownShopSingleId;
		if (desk.TableTradeLead(room, recordId) is { } trade) {
			DrawTradeLead(trade);
			return;
		}
		if (!desk.CanAskAtTradeRoom(room, recordId)) return;
		Body($"Talk to {room.ContactName} about selling “{desk.TitleForRecord(recordId)}” at a record table. " +
			$"The room takes {PlayerDesk.RoomTableCut(room.Kind):P0}.");
		var ask = Btn($"ASK FOR A TABLE ({PlayerDesk.TaskTime(PlayerDesk.TableRightsMinutes)})");
		ask.Disabled = time.CurrentHour < PlayerDesk.BookerFromHour || time.CurrentHour >= desk.RoomCloseHour(room);
		if (ask.Disabled) Body($"{room.ContactName} is in from {Hour12(PlayerDesk.BookerFromHour)} to {Hour12(desk.RoomCloseHour(room))}.");
		ask.Pressed += () => Act(() => {
			bool ok = desk.AskForTableRights(room.Id, out string message);
			Say(message, ok);
			return ok;
		});
		content.AddChild(ask);
	}
}
