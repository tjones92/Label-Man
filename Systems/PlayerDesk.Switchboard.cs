using System;
using System.Linq;

/// <summary>The telephones past the second line (PlayerStaffingAndOfficeOperationsDirective.md §4): extra business lines up
/// to what the building takes, the attendant's board in the suite, a caller kept on hold, and what long distance costs.
/// Player-side only; nothing here draws from the RNG.</summary>
public partial class PlayerDesk {
	/// <summary>A caller on hold hangs up after this long.</summary>
	public const int HoldPatienceMinutes = 3;
	/// <summary>A town within this many road miles is billed at the near rate.</summary>
	public const float NearTollMiles = 150f;

	/// <summary>Colleagues whose desk has an extension, in the order the board tries them.</summary>
	private static readonly OfficeRole[] ExtensionRoles =
		{ OfficeRole.Distribution, OfficeRole.Publishing, OfficeRole.NationalPromo, OfficeRole.ShippingClerk };

	public static int PremisesLines(int level) => level switch { 0 => 1, 1 => 2, 2 => 4, _ => 6 };
	public int OfficeLineLimit => PremisesLines(OfficePremisesLevel);
	public int OfficeLines => OfficeSecondLine ? 2 + Office.ExtraLines : 1;
	public bool OfficeBoard => Office.Services.HasFlag(OfficePhoneService.Board);

	/// <summary>The services in words, for order forms and papers.</summary>
	public static string ServiceNames(OfficePhoneService services) {
		var names = new (OfficePhoneService Service, string Name)[] {
			(OfficePhoneService.Extension, "back-room extension"), (OfficePhoneService.SecondLine, "second number"),
			(OfficePhoneService.ExtraLine, "another business line"), (OfficePhoneService.KeySet, "key set"),
			(OfficePhoneService.Hunting, "busy-line hunting"), (OfficePhoneService.Board, "attendant's board")
		}.Where(n => services.HasFlag(n.Service)).Select(n => n.Name).ToList();
		return names.Count == 0 ? "included rotary set" : string.Join(", ", names);
	}

	// ---- answering --------------------------------------------------------------------------------------------------

	/// <summary>Everybody but the owner who might take a ringing line: the front desk, the relief, a colleague the board can
	/// reach, or the front desk holding the plant to take a shop's message.</summary>
	private bool TryStaffAnswer(PendingRing ring, int instant, int minute, int line) =>
		TrySecretaryAnswer(ring, minute, line) || TryReliefAnswer(ring, minute, line) ||
		TryBoardTransfer(ring, instant, minute, line) || TryOfficeHoldForOrder(ring, instant, line);

	/// <summary>With the front desk at the board, a call they can't take themselves rings through to a free extension.</summary>
	private bool TryBoardTransfer(PendingRing ring, int instant, int minute, int line) {
		if (!OfficeBoard || line <= 0 || ring.Kind == RingKind.Visit || !SecretaryShiftAt(ring.Day, minute, out _)) return false;
		var colleague = ExtensionRoles.Select(OfficeCrew)
			.FirstOrDefault(m => m != null && m.BusyUntil <= instant && CrewOnShift(m, ring.Day, minute));
		if (colleague == null) return false;
		CaptureOfficeCall(ring, minute, colleague.Name);
		colleague.BusyUntil = instant + PickUpMinutes;
		OccupyOfficeLine(line, colleague.BusyUntil);
		return true;
	}

	private void StartOwnerCall(int line, int until) {
		Office.OwnerBusyUntil = until;
		Office.OwnerCallUntil = until;
		OccupyOfficeLine(line, until);
	}

	/// <summary>The owner is talking and another line rings. With a key set they ask the new caller to hold, one at a time,
	/// and get to them when they hang up. Too long a wait and the caller is gone.</summary>
	private bool TryOwnerHold(PendingRing ring, int instant, int minute, int line) {
		if (!OfficeKeySet || Office.OwnerCallUntil <= instant || Office.OwnerHoldUntil > instant) return false;
		int free = Office.OwnerCallUntil;
		if (free - instant > HoldPatienceMinutes) {
			Office.OwnerHoldUntil = instant + HoldPatienceMinutes;
			OccupyOfficeLine(line, Office.OwnerHoldUntil);
			Note($"You left a caller holding on No. {line} while you finished talking. After {HoldPatienceMinutes} minutes they hung up.");
			return false;
		}
		Office.OwnerHoldUntil = free;
		StartOwnerCall(line, free + PickUpMinutes);
		AnswerRing(ring, answeredMinute: minute);
		return true;
	}

	// ---- long distance ----------------------------------------------------------------------------------------------

	public static float OfficeNearToll(int minutes) => Money(.45f + .15f * Math.Max(0, minutes - 3));

	/// <summary>What the call costs from the home town: nothing across town, else the near or the far rate.</summary>
	public float OfficeTollTo(string cityId, int minutes) {
		if (cityId == Label?.homeCityId) return 0f;
		bool near = DistanceModel.GetCityById(cityId) != null &&
			DistanceModel.GetRoadMilesBetween(Label?.homeCityId, cityId) is > 0f and <= NearTollMiles;
		return near ? OfficeNearToll(minutes) : OfficeFarToll(minutes);
	}

	public static string TollRateCard =>
		$"Long distance, first three minutes and each one after: nearby towns ${OfficeNearToll(3):F2} and {(OfficeNearToll(4) - OfficeNearToll(3)) * 100f:F0}¢, " +
		$"farther off ${OfficeFarToll(3):F2} and {(OfficeFarToll(4) - OfficeFarToll(3)) * 100f:F0}¢.";
}
