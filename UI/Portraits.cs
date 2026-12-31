using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Who sits for a portrait and how they are dressed. A person's Id carries the face, so an act's singer looks the same on
/// the sleeve, in the band room and across the table, and gets older with the calendar. Complexion follows the
/// background the name generator already gave the person's first name. Hair and clothes come from the music or the job.
///
/// Nothing here touches a random stream: every choice is a hash of a stable key.
/// </summary>
public static class Portraits {
	/// <summary>FNV-1a over a string: stable across runs and machines (string.GetHashCode is not).</summary>
	public static uint Hash(string text) {
		uint h = 2166136261u;
		foreach (char c in text ?? "") { h ^= c; h *= 16777619u; }
		return h;
	}

	/// <summary>A stable number in [0, 1) for one trait of one key.</summary>
	private static float Unit(string key, string trait) {
		uint h = Hash(key + "|" + trait);
		h ^= h >> 16; h *= 0x85ebca6bu; h ^= h >> 13; h *= 0xc2b2ae35u; h ^= h >> 16;
		return h / 4294967296f;
	}

	private static int Pick(int[] rows, string key, string trait) => rows[(int)(Unit(key, trait) * rows.Length)];
	private static int Year => TimeManager.Instance?.CurrentDate.year ?? 1960;

	// ---- the wardrobe: one-based rows of HAIR and OUTFITS in Portraits/portrait_dna.gd -----------------

	private const int Mop = 15, SilverSweep = 18, PorkPie = 20, Fedora = 21, StrawCowboy = 22, Newsboy = 23, Pillbox = 35, RanchHat = 36;
	private const int SportJacket = 5, KnitPolo = 6, Biker = 7, RibbonTie = 8;
	// Tight curls and waves read true on darker sitters where the straight cuts don't.
	private static readonly int[] CurlsAndWaves = { 10, 10, 11, 11, 8, 16, 17, 3, 14 };

	private sealed record Look(int[] MenHair, int[] MenWear, int[] WomenHair, int[] WomenWear, int Hat = 0, float HatShare = 0f, int WomanHat = 0, float WomanHatShare = 0f);

	private static readonly Look
		CountryLook = new(new[] { 7, 9, 12, 14, 19 }, new[] { 2, 3, RibbonTie }, new[] { 27, 30, 33 }, new[] { 9, 11 }, StrawCowboy, .55f, RanchHat, .35f),
		RockLook = new(new[] { 1, 1, 2, 3, 13, 16 }, new[] { 1, 3, SportJacket, Biker }, new[] { 26, 27, 30 }, new[] { 9, 12, 13 }),
		SurfLook = new(new[] { 2, 4, 5, 12, 13 }, new[] { 2, 4, KnitPolo }, new[] { 27, 30, 32 }, new[] { 9, 12 }),
		TeenLook = new(new[] { 2, 4, 5, 7, 13 }, new[] { 4, SportJacket, KnitPolo }, new[] { 26, 27, 28, 29, 32 }, new[] { 9, 12, 14 }),
		SoulLook = new(new[] { 1, 8, 14, 16, 17 }, new[] { 1, SportJacket, SportJacket, RibbonTie }, new[] { 24, 25, 26, 31, 34 }, new[] { 13, 14, 14 }),
		JazzLook = new(new[] { 7, 14, 16, 17 }, new[] { 3, SportJacket, KnitPolo }, new[] { 24, 31, 34 }, new[] { 13, 14 }, PorkPie, .35f),
		FolkLook = new(new[] { 5, 6, 13, 19 }, new[] { 3, 4, KnitPolo }, new[] { 30, 32, 37, 37 }, new[] { 11, 12, 13 }, Newsboy, .3f, 38, .2f),
		BritishLook = new(new[] { 5, 7, 13 }, new[] { 4, SportJacket }, new[] { 27, 32 }, new[] { 12, 13 }),
		PsychLook = new(new[] { 6, 13, Mop }, new[] { 1, 3, Biker }, new[] { 30, 37 }, new[] { 9, 13 }, 0, 0f, 38, .3f),
		SupperClubLook = new(new[] { 4, 7, 9, 14, 19 }, new[] { SportJacket, SportJacket, RibbonTie }, new[] { 24, 31, 33, 34 }, new[] { 10, 14 }, Fedora, .15f, Pillbox, .15f),
		GospelLook = new(new[] { 7, 8, 14, 17 }, new[] { SportJacket }, new[] { 24, 25, 34 }, new[] { 10, 14 }, 0, 0f, Pillbox, .3f),
		OfficeLook = new(new[] { 7, 9, 14, 17, 19 }, new[] { SportJacket }, new[] { 24, 27, 33, 34 }, new[] { 10 }, Fedora, .2f, Pillbox, .12f),
		CounterLook = new(new[] { 4, 6, 7, 9, 17 }, new[] { 3, 4, SportJacket, KnitPolo }, new[] { 24, 27, 33 }, new[] { 10, 12, 13 }, Newsboy, .15f),
		WorkLook = new(new[] { 7, 9, 12, 14 }, new[] { 2, 3 }, new[] { 27, 33 }, new[] { 11 }, Newsboy, .5f),
		JockLook = new(new[] { 1, 2, 7, 14, 16 }, new[] { 1, SportJacket, SportJacket, KnitPolo }, new[] { 26, 27 }, new[] { 10, 13 });

	private static Look LookFor(Genre genre) => genre switch {
		Genre.Country or Genre.CountryRock or Genre.TexMex or Genre.RootsRock => CountryLook,
		Genre.RockAndRoll or Genre.GarageRock => RockLook,
		Genre.SurfRock => SurfLook,
		Genre.TeenPop or Genre.Bubblegum or Genre.GirlGroup or Genre.SunshinePop or Genre.PopRock => TeenLook,
		Genre.DooWop or Genre.RnB or Genre.Soul or Genre.Motown or Genre.Funk or Genre.Boogaloo or Genre.LatinPop => SoulLook,
		Genre.Jazz or Genre.Blues or Genre.BossaNova or Genre.BluesRock => JazzLook,
		Genre.Folk or Genre.ContemporaryFolk or Genre.SingerSongwriter or Genre.FolkRock => FolkLook,
		Genre.BritishBeat or Genre.BritishPop or Genre.BritishInvasion or Genre.BritishBlues or Genre.Skiffle => BritishLook,
		Genre.Psychedelic or Genre.PsychedelicRock or Genre.PsychedelicPop or Genre.AcidRock or Genre.ProgressiveRock
			or Genre.HardRock or Genre.ProtoPunk or Genre.ProtoMetal => PsychLook,
		Genre.Gospel => GospelLook,
		_ => SupperClubLook
	};

	/// <param name="wardrobe">Members of one act share this key, so a group turns out in matching clothes.</param>
	private static PortraitSitter Seat(string id, string wardrobe, bool female, int age, int melanin, Look look) {
		bool hat = Unit(id, "hat") < (female ? look.WomanHatShare : look.HatShare);
		int hair = hat ? female ? look.WomanHat : look.Hat
			: Pick(female ? look.WomenHair : melanin >= 56 ? CurlsAndWaves : look.MenHair, id, "hair");
		return new PortraitSitter(id, female, age, melanin, hair, Pick(female ? look.WomenWear : look.MenWear, wardrobe, "wear"));
	}

	/// <summary>The range of complexions in a family background, so a face agrees with its name. Unknown sits in between.</summary>
	private static (float Low, float High) Complexions(string background) => background switch {
		"black" or "jamaican" => (58f, 94f),
		"islander" or "brazilian" => (18f, 78f),
		"mexican" or "native" or "hawaiian" or "filipino" => (26f, 52f),
		"italian" or "greek" or "levantine" => (10f, 38f),
		"japanese" or "chinese" => (10f, 32f),
		null => (34f, 60f),
		_ => (3f, 34f)
	};
	private static int Melanin(string id, string background) {
		var (low, high) = Complexions(background);
		return Mathf.RoundToInt(Mathf.Lerp(low, high, Unit(id, "melanin")));
	}
	/// <summary>Whether a complexion is one its background has.</summary>
	internal static bool Agrees(int melanin, string background) => Complexions(background) is var (low, high) && melanin >= Mathf.RoundToInt(low) && melanin <= Mathf.RoundToInt(high);

	private static string Background(string name) {
		string[] parts = (name ?? "").Trim().Split(' ');
		return parts[0].Length == 0 ? null : People.Names.Guess(parts[0], parts.Length > 1 ? parts[^1] : null);
	}

	// ---- the acts ---------------------------------------------------------------------------------------

	public static PortraitSitter Member(SimulatedArtist act, Musician member) {
		string id = member.personId ?? member.FullName;
		int year = Year;
		int age = member.birthYear > 0 ? member.GetAge(year) : 19 + (int)(Unit(id, "age") * 11f) + year - 1960;
		var sitter = Seat(id, act.artistId ?? act.stageName, !member.isMale, age, Melanin(id, People.BackgroundOf(member) ?? People.BackgroundOf(act)), LookFor(act.primaryGenre));
		// The fringe comes down once the British groups have shown the way.
		Look look = LookFor(act.primaryGenre);
		bool young = member.isMale && age < 32 && sitter.Melanin < 56;
		if (young && (look == BritishLook && year >= 1963 || year >= 1965 && look != CountryLook && look != SupperClubLook && look != JazzLook)
			&& Unit(id, "mop") < (look == BritishLook ? .75f : .35f)) sitter = sitter with { Hair = Mop };
		return sitter;
	}

	/// <summary>The act's publicity still, back row first: up to four working members with the leader in front.</summary>
	public static List<PortraitSitter> Act(SimulatedArtist act) {
		if (act == null) return new();
		var people = act.members.Where(m => m.isActive).ToList();
		if (people.Count == 0) people = act.members.ToList();
		return people.OrderByDescending(m => m.isBandLeader).ThenByDescending(m => m.isLeadVocalist).Take(4).Reverse().Select(m => Member(act, m)).ToList();
	}

	// ---- everybody else ---------------------------------------------------------------------------------

	private static PortraitSitter Worker(string id, string name, bool female, Look look, int youngest, int oldest, string background = null) {
		// Ages are set for 1960 and move with the calendar.
		int age = youngest + (int)(Unit(id, "age") * (oldest - youngest + 1)) + Year - 1960;
		string from = background ?? Background(name) ?? (Unit(id, "background") < .16f ? "black" : "anglo");
		var sitter = Seat(id, id, female, age, Melanin(id, from), look);
		return !female && age >= 56 && sitter.Hair < PorkPie && sitter.Melanin < 56 && Unit(id, "silver") < .4f ? sitter with { Hair = SilverSweep } : sitter;
	}

	/// <summary>Somebody behind a desk: a booker, a plugger, an engineer, a branch manager, an editor.</summary>
	public static PortraitSitter Businessman(string key, string name, bool female = false) => Worker(key, name, female, OfficeLook, 32, 58);
	/// <summary>A lien holder's lawyer: five written characters, not generated people.</summary>
	public static PortraitSitter Lawyer(string name) => Worker("lawyer:" + name, name, false, OfficeLook, 40, 58, "anglo");
	public static PortraitSitter Foreman(string key, string name) => Worker(key, name, false, WorkLook, 36, 60);
	// Keyed by name, so a typist keeps her face when she takes a desk in the back.
	public static PortraitSitter Staff(OfficeApplicant person) => Worker($"staff:{person.Name}", person.Name, person.Female, OfficeLook, 21, 46);
	public static PortraitSitter Crew(string name) => Staff(new OfficeApplicant { Name = name });
	// The runner and the promo men are never named.
	public static PortraitSitter Runner(string key) => Worker("runner:" + key, "", false, CounterLook, 19, 34);
	public static PortraitSitter PromoMan(string key) => Businessman("promo:" + key, "");

	public static PortraitSitter Announcer(string key, string name, DJArchetype archetype, StationFormat? format) => Worker("dj:" + key, name, false,
		format == StationFormat.Country || archetype == DJArchetype.Regional ? CountryLook : format is StationFormat.MOR or StationFormat.FullService ? OfficeLook : JockLook,
		24, 44, format is StationFormat.RnB or StationFormat.Gospel && Background(name) is null or "anglo" ? "black" : null);

	/// <summary>Whoever runs a shop, a jukebox route or a one-stop: the same face on their Rolodex card and at the counter.</summary>
	public static PortraitSitter Dealer(PlayerDesk.PlayerStop stop) {
		bool female = RolodexDirectory.DealerIsFemale(stop);
		Look look = stop.Kind != PlayerDesk.StopKind.Shop ? WorkLook : stop.Repertoire switch {
			PlayerDesk.ShopRepertoire.Country => CountryLook, PlayerDesk.ShopRepertoire.Folk => FolkLook,
			PlayerDesk.ShopRepertoire.Jazz => JazzLook, PlayerDesk.ShopRepertoire.Classical => OfficeLook, _ => CounterLook };
		var who = RolodexDirectory.Dealer(stop);
		return Worker("stop:" + stop.StopId, who.Full, female, look, 28, 62, who.Background);
	}

	/// <summary>An act's manager, dressed for what they do. A relative takes after the member they're related to.</summary>
	public static PortraitSitter Manager(SimulatedArtist act, ManagerRead who) {
		// A booker who manages an act is the person already on the booker's card.
		if (who.Kind == ManagerKind.ClubBooker && SceneRoomCatalog.Get(who.RoomId) is { } room) return Businessman(room.ContactId, who.Name, who.Female);
		string id = "mgr:" + who.Name;
		switch (who.Kind) {
			case ManagerKind.Family:
				bool brother = who.Title.EndsWith("brother", StringComparison.Ordinal);
				var kin = act.members.FirstOrDefault(m => m.firstName?.Trim() == who.Member);
				var sitter = Worker(id, who.Name, who.Female, brother ? TeenLook : CounterLook, brother ? 23 : 42, brother ? 29 : 55, kin == null ? null : People.BackgroundOf(kin));
				return kin == null ? sitter : sitter with { Melanin = Math.Clamp(Member(act, kin).Melanin + (int)(Unit(id, "kin") * 11f) - 5, 0, 100) };
			case ManagerKind.Deejay: return Worker(id, who.Name, who.Female, JockLook, 24, 40);
			case ManagerKind.Songwriter: return Worker(id, who.Name, who.Female, BritishLook, 24, 42);
			case ManagerKind.JukeboxOperator: return Worker(id, who.Name, who.Female, WorkLook, 38, 60);
			case ManagerKind.Hustler: return Worker(id, who.Name, who.Female, RockLook, 25, 42);
			default: return Worker(id, who.Name, who.Female, OfficeLook, 34, 58);
		}
	}

	/// <summary>The people the player is likely to see next, likeliest first: the roster and its managers, the shops in town,
	/// the Rolodex, then the acts on the scouting pad. A read of what's there already, for painting ahead.</summary>
	public static IEnumerable<PortraitSitter> Likely(PlayerDesk desk) {
		if (desk?.Label == null) yield break;
		var roster = desk.Roster.Where(a => a != null).ToList();
		foreach (var act in roster) foreach (var sitter in Act(act)) yield return sitter;
		foreach (var act in roster) if (ManagerIdentity.Today(act) is { } who) yield return Manager(act, who);
		foreach (var stop in desk.StopsInCity(desk.CurrentCityId)) if (stop.Kind == PlayerDesk.StopKind.Shop) yield return Dealer(stop);
		foreach (var entry in desk.Rolodex)
			yield return PlayerDeskPanel.DjSitter(entry, ChartManager.Instance?.GetDeejay(entry.djId), ChartManager.Instance?.GetRadioStation(entry.stationId));
		foreach (RolodexRole role in Enum.GetValues<RolodexRole>())
			foreach (var card in RolodexDirectory.Cards(desk, role)) if (card.Sitter.Id != null) yield return card.Sitter;
		foreach (var note in desk.Notebook) if (note.Artist != null) foreach (var sitter in Act(note.Artist)) yield return sitter;
	}

	/// <summary>A plain painted backdrop for a color portrait, one per person.</summary>
	public static Color Backdrop(string key) => BackdropPaint[(int)(Unit(key, "backdrop") * BackdropPaint.Length)];
	private static readonly Color[] BackdropPaint = { new("7b929d"), new("b28658"), new("719b94"), new("8a9a78"), new("bd9960"), new("a88572") };
}

public enum PhotoFinish { Glossy, Color, Newsprint }

/// <summary>
/// A portrait on the page. Files, cards and sleeves carry a black and white glossy pasted on a cream mat with a hair of
/// tilt. The paper prints it through a dot screen. Somebody in the room with you is in color, in a plain dark frame.
/// Sitters fade in as the studio finishes them. Size is the outside of the mat or frame.
/// </summary>
public partial class PortraitPhoto : Control {
	private static Shader print;
	private readonly ShaderMaterial material;
	private readonly float[] shown = new float[4];
	private readonly Vector4[] place = new Vector4[4];
	private readonly ColorRect picture;
	private PhotoFinish finish;
	private IReadOnlyList<PortraitSitter> sitters = Array.Empty<PortraitSitter>();

	/// <summary>Who is in the picture, back row first.</summary>
	public IReadOnlyList<PortraitSitter> Sitters => sitters;
	public PhotoFinish Finish => finish;

	public PortraitPhoto() {
		material = new ShaderMaterial { Shader = print ??= GD.Load<Shader>("res://Portraits/portrait_print.gdshader") };
		picture = new ColorRect { Material = material, MouseFilter = MouseFilterEnum.Ignore };
		AddChild(picture);
		MouseFilter = MouseFilterEnum.Ignore;
	}

	public PortraitPhoto Set(PortraitSitter sitter, Vector2 size, PhotoFinish finish, string tiltKey = null, Color? backdrop = null) =>
		Set(new[] { sitter }, size, finish, tiltKey, backdrop);

	public PortraitPhoto Set(IReadOnlyList<PortraitSitter> people, Vector2 size, PhotoFinish finish, string tiltKey = null, Color? backdrop = null) {
		sitters = people;
		this.finish = finish;
		CustomMinimumSize = size;
		SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
		SizeFlagsVertical = SizeFlags.ShrinkBegin;
		if (!string.IsNullOrEmpty(tiltKey)) {
			PivotOffset = size / 2f;
			RotationDegrees = (Portraits.Hash(tiltKey) % 5u - 2f) * 0.55f;
		}
		float inset = finish == PhotoFinish.Color ? 2f : 5f;
		picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, (int)inset);
		material.SetShaderParameter("finish", (int)finish);
		material.SetShaderParameter("aspect", (size.X - 2f * inset) / (size.Y - 2f * inset));
		material.SetShaderParameter("backdrop", backdrop ?? new Color("a9a69f"));
		material.SetShaderParameter("grain_seed", people.Count == 0 ? 0f : Portraits.Hash(people[^1].Id) % 97u);
		for (int i = 0; i < 4; i++) {
			shown[i] = 0f;
			if (i >= people.Count) continue;
			place[i] = Pose(people.Count, i);
			if (PortraitStudio.Request(people[i], this) is { } ready) Seat(i, ready, 1f);
		}
		material.SetShaderParameter("place", place);
		material.SetShaderParameter("shown", shown);
		QueueRedraw();
		return this;
	}

	/// <summary>Where each sitter goes, back to front: center, top and height in frame heights. The last part is the row
	/// the bust ends on, which the finished print supplies.</summary>
	private static Vector4 Pose(int count, int index) => count switch {
		1 => new(0.5f, -0.10f, 1.25f, 0.9f),
		2 => index == 0 ? new(0.29f, 0.02f, 0.86f, 0.9f) : new(0.68f, 0.17f, 0.90f, 0.9f),
		3 => index switch { 0 => new(0.24f, 0.02f, 0.72f, 0.9f), 1 => new(0.76f, 0.04f, 0.72f, 0.9f), _ => new(0.5f, 0.30f, 0.80f, 0.9f) },
		_ => index switch { 0 => new(0.27f, 0.00f, 0.66f, 0.9f), 1 => new(0.73f, 0.02f, 0.66f, 0.9f),
			2 => new(0.22f, 0.40f, 0.70f, 0.9f), _ => new(0.70f, 0.38f, 0.72f, 0.9f) }
	};

	private void Seat(int index, PortraitStudio.Print ready, float amount) {
		material.SetShaderParameter("sitter_" + index, ready.Texture);
		place[index].W = ready.Foot;
		shown[index] = amount;
	}

	/// <summary>The studio has finished one of the sitters.</summary>
	internal void Develop(PortraitSitter sitter, PortraitStudio.Print ready) {
		for (int i = 0; i < Math.Min(4, sitters.Count); i++) {
			if (sitters[i] != sitter || shown[i] > 0f) continue;
			int index = i;
			Seat(index, ready, IsInsideTree() ? 0.01f : 1f);
			material.SetShaderParameter("place", place);
			material.SetShaderParameter("shown", shown);
			if (!IsInsideTree()) continue;
			CreateTween().TweenMethod(Callable.From<float>(amount => {
				shown[index] = amount;
				material.SetShaderParameter("shown", shown);
			}), 0.01f, 1f, 0.18);
		}
	}

	public override void _Draw() {
		var mat = new Rect2(Vector2.Zero, Size);
		// soft shadow, then the mat or the frame
		DrawRect(new Rect2(mat.Position + new Vector2(2, 3), mat.Size), new Color(0, 0, 0, 0.22f));
		if (finish == PhotoFinish.Color) { DrawRect(mat, new Color("584737")); return; }
		DrawRect(mat, new Color("f8f0d9"));
		DrawRect(mat, new Color("8a7048"), false, 1f);
		DrawRect(mat.Grow(-4f), new Color("2b2115", 0.55f), false, 1f);
	}
}
