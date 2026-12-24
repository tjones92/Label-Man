using System;
using System.Collections.Generic;

internal sealed partial class TownMapLayout {
	/// <summary>What each street on a city's sheet is called, in the order the sheet draws them, by the names they had in 1960.
	/// The sheets are schematic, so a name goes to the real street that runs that way through those districts; a line with no
	/// good match is left blank (null) and prints without a name.</summary>
	private static readonly Dictionary<string, string[]> Streets = new(StringComparer.Ordinal) {
		["detroit"] = new[] { "WOODWARD AVE.", "MICHIGAN AVE.", "GRAND RIVER AVE.", "GRATIOT AVE.", "JEFFERSON AVE.", "GRAND BLVD." },
		["chicago"] = new[] { "MICHIGAN AVE.", "HALSTED ST.", "WESTERN AVE.", "NORTH AVE.", "MADISON ST.", "ROOSEVELT RD.", "CERMAK RD." },
		["new_york"] = new[] { "BROADWAY", "SECOND AVE.", "HOUSTON ST.", "14TH ST.", "42ND ST.", "125TH ST." },
		["boston"] = new[] { "BOYLSTON ST.", "WASHINGTON ST.", "CAMBRIDGE ST.", "DORCHESTER AVE.", null, "MAIN ST." },
		["philadelphia"] = new[] { "MARKET ST.", "SOUTH ST.", "WASHINGTON AVE.", "BROAD ST.", null, "FIFTH ST.", "LANCASTER AVE.", "RIDGE AVE." },
		["baltimore"] = new[] { "CHARLES ST.", "BALTIMORE ST.", "NORTH AVE.", "PRATT ST.", "BROADWAY", "FREDERICK AVE.", "HANOVER ST." },
		["washington"] = new[] { "K ST.", null, "SEVENTH ST.", "NORTH CAPITOL ST.", "MASSACHUSETTS AVE.", "CONSTITUTION AVE.", "NEW YORK AVE." },
		["pittsburgh"] = new[] { "PENN AVE.", "FIFTH AVE.", null, null, null, "CARSON ST." },
		["cleveland"] = new[] { "SUPERIOR AVE.", "LORAIN AVE.", "EUCLID AVE.", null, "EAST 55TH ST.", "EAST 105TH ST." },
		["cincinnati"] = new[] { "LIBERTY ST.", "CENTRAL AVE.", "VINE ST.", "FIFTH ST.", "McMILLAN ST.", "GILBERT AVE.", "MADISON AVE." },
		["minneapolis"] = new[] { "WASHINGTON AVE.", null, null, "HENNEPIN AVE.", "NICOLLET AVE.", null, "LAKE ST.", "CEDAR AVE." },
		["st_louis"] = new[] { "EASTON AVE.", "OLIVE ST.", "CHOUTEAU AVE.", "JEFFERSON AVE.", "GRAND BLVD.", null, "ARSENAL ST." },
		["kansas_city"] = new[] { "MAIN ST.", "TROOST AVE.", "PROSPECT AVE.", "12TH ST.", "18TH ST.", "31ST ST.", "47TH ST." },
		["omaha"] = new[] { "DODGE ST.", "LEAVENWORTH ST.", "CENTER ST.", "24TH ST.", "13TH ST.", "42ND ST.", "AMES AVE." },
		["nashville"] = new[] { "CHARLOTTE AVE.", "BROADWAY", "EIGHTH AVE.", null, "JEFFERSON ST.", "WEDGEWOOD AVE." },
		["memphis"] = new[] { "MAIN ST.", "THIRD ST.", "POPLAR AVE.", "UNION AVE.", null, "BELLEVUE BLVD.", "COOPER ST.", "JACKSON AVE.", "McLEMORE AVE." },
		["atlanta"] = new[] { "PEACHTREE ST.", "DECATUR ST.", "MARIETTA ST.", null, "GEORGIA AVE.", "MORELAND AVE.", "TENTH ST.", "ASHBY ST." },
		["new_orleans"] = new[] { "ST. CHARLES AVE.", "CLAIBORNE AVE.", "CANAL ST.", "NAPOLEON AVE.", "ELYSIAN FIELDS AVE.", "GENTILLY BLVD.", "MAGAZINE ST." },
		["miami"] = new[] { "36TH ST.", "FLAGLER ST.", "S.W. 8TH ST.", "CORAL WAY", "MIAMI AVE.", "12TH AVE.", "27TH AVE." },
		["dallas"] = new[] { "ELM ST.", "ROSS AVE.", "LAMAR ST.", "COMMERCE ST.", "JEFFERSON BLVD.", "HASKELL AVE.", null },
		["houston"] = new[] { null, null, "MAIN ST.", "ELGIN ST.", "LOCKWOOD DR.", "LYONS AVE.", null },
		["san_antonio"] = new[] { "COMMERCE ST.", "DURANGO ST.", "FLORES ST.", "BROADWAY", null, "ZARZAMORA ST.", null },
		["phoenix"] = new[] { "THOMAS RD.", "McDOWELL RD.", "VAN BUREN ST.", "BUCKEYE RD.", "19TH AVE.", "7TH AVE.", "CENTRAL AVE.", "16TH ST.", "24TH ST.", null },
		["albuquerque"] = new[] { "CENTRAL AVE.", "LOMAS BLVD.", "COAL AVE.", "FOURTH ST.", "BROADWAY", "YALE BLVD.", "CARLISLE BLVD.", "INDIAN SCHOOL RD." },
		["denver"] = new[] { null, "17TH ST.", "WELTON ST.", null, "COLFAX AVE.", "DOWNING ST.", "COLORADO BLVD.", "ALAMEDA AVE.", "LARIMER ST." },
		["salt_lake_city"] = new[] { "SOUTH TEMPLE", "FOURTH SOUTH", "NINTH SOUTH", "21ST SOUTH", "THIRD WEST", "STATE ST.", "SEVENTH EAST", "13TH EAST", null, null },
		["billings"] = new[] { null, "MONTANA AVE.", null, null, "27TH ST.", null, null, null },
		["los_angeles"] = new[] { "BEVERLY BLVD.", "SUNSET BLVD.", "VENICE BLVD.", "SLAUSON AVE.", "LA BREA AVE.", "VERMONT AVE.", "CENTRAL AVE.", "WILSHIRE BLVD." },
		["san_francisco"] = new[] { "CALIFORNIA ST.", "GEARY BLVD.", "LINCOLN WAY", "19TH AVE.", "VAN NESS AVE.", "THIRD ST.", "MARKET ST.", "16TH ST." },
		["seattle"] = new[] { "FIRST AVE.", "DENNY WAY", "MADISON ST.", "JACKSON ST.", "23RD AVE.", "45TH ST.", null },
		["portland"] = new[] { "BURNSIDE ST.", "MORRISON ST.", "BROADWAY", "HAWTHORNE BLVD.", "UNION AVE.", "39TH AVE.", null, null }
	};

	/// <summary>One name per street on the sheet; null where it prints without one.</summary>
	internal IReadOnlyList<string> StreetNames { get; }
}
