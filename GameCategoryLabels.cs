using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace InstantReplay;

internal static partial class GameCategoryLabels
{
    private const int MaxLabelLength = 8;
    private const int MaxDistinctLabelLength = 14;

    private static readonly (string Series, string ShortName)[] NumberedSeries =
    [
        ("ace combat", "ac"), ("age of empires", "aoe"), ("anno", "anno"),
        ("armored core", "ac"), ("battlefield", "bf"), ("civilization", "civ"),
        ("company of heroes", "coh"), ("crusader kings", "ck"), ("dead space", "ds"),
        ("devil may cry", "dmc"), ("dragon quest", "dq"), ("earth defense force", "edf"),
        ("europa universalis", "eu"), ("fallout", "fo"), ("farming simulator", "fs"),
        ("final fantasy", "ff"), ("five nights at freddy's", "fnaf"), ("gears of war", "gow"),
        ("hearts of iron", "hoi"), ("just cause", "jc"), ("kerbal space program", "ksp"),
        ("left 4 dead", "l4d"), ("life is strange", "lis"), ("mass effect", "me"),
        ("metal gear solid", "mgs"), ("persona", "p"), ("resident evil", "re"),
        ("saints row", "sr"), ("serious sam", "ss"), ("simcity", "sc"),
        ("slay the spire", "sts"), ("state of decay", "sod"), ("street fighter", "sf"),
        ("the sims", "ts"), ("the witcher", "tw"), ("tomb raider", "tr"),
        ("torchlight", "tl"), ("unreal tournament", "ut"), ("watch dogs", "wd"),
        ("wolfenstein", "wolf"), ("wrc", "wrc"), ("yakuza", "y"),
    ];

    internal static string GetShortLabel(string category)
    {
        string name = ReplayItem.FormatCategory(category);
        string label = name switch
        {
            "counter-strike global offensive" or "counter-strike: global offensive" => "cs:go",
            "counter-strike 2" => "cs2",
            "counter-strike source" or "counter-strike: source" => "cs:s",
            "counter-strike nexon" => "cs nexon",
            "grand theft auto v" or "grand theft auto 5" => "gta v",
            "playerunknown's battlegrounds" or "pubg battlegrounds" => "pubg",
            "tom clancy's rainbow six siege" or "rainbow six siege" => "r6 siege",
            "rainbow six extraction" or "tom clancy's rainbow six extraction" => "r6 ext",
            "league of legends" => "lol",
            "escape from tarkov" => "tarkov",
            "red dead redemption 2" => "rdr2",
            "world of warcraft" => "wow",
            "call of duty modern warfare" => "cod mw",
            "dead by daylight" => "dbd",
            "grand theft auto v enhanced" or "grand theft auto 5 enhanced" or "gta v enhanced"
                or "grand theft auto v legacy" or "grand theft auto 5 legacy" or "gta v legacy" => "gta v",
            "grand theft auto iii" or "grand theft auto 3" => "gta iii",
            "grand theft auto iv" or "grand theft auto 4" => "gta iv",
            "grand theft auto vi" or "grand theft auto 6" or "gta 6" => "gta vi",
            "grand theft auto episodes from liberty city" => "gta eflc",
            "grand theft auto san andreas" or "grand theft auto san andreas - the definitive edition" => "gta sa",
            "grand theft auto vice city" or "grand theft auto vice city - the definitive edition" => "gta vc",
            "zenless zone zero" => "zzz",
            "wuthering waves" => "wuwa",
            "ace combat 7 skies unknown" => "ac7",
            "age of empires definitive edition" => "aoe de",
            "age of empires ii definitive edition" => "aoe2 de",
            "age of empires ii hd edition" => "aoe2 hd",
            "age of empires iii definitive edition" => "aoe3 de",
            "age of empires iii complete collection" => "aoe3 cc",
            "age of empires iv" => "aoe4",
            "alien isolation" => "alien i",
            "apex legends" => "apex",
            "arma reforger" => "reforger",
            "assassin's creed" or "assassin's creed director's cut edition" => "ac",
            "assassin's creed ii" => "ac2",
            "assassin's creed iii" => "ac3",
            "assassin's creed iii remastered" => "ac3r",
            "assassin's creed iv black flag" => "ac4 bf",
            "assassin's creed brotherhood" => "acb",
            "assassin's creed mirage" => "ac mir",
            "assassin's creed odyssey" => "ac od",
            "assassin's creed origins" => "ac ori",
            "assassin's creed revelations" => "acr",
            "assassin's creed shadows" => "ac shad",
            "assassin's creed syndicate" => "ac syn",
            "assassin's creed unity" => "ac unity",
            "assassin's creed valhalla" => "ac val",
            "baldur's gate enhanced edition" => "bg ee",
            "baldur's gate ii enhanced edition" => "bg2 ee",
            "baldur's gate iii" or "baldur's gate 3" => "bg3",
            "battlefield 2042" => "bf2042",
            "battlefield 2142" => "bf2142",
            "battlefield 1" => "bf1",
            "battlefield 2" => "bf2",
            "battlefield 3" => "bf3",
            "battlefield 4" => "bf4",
            "battlefield 6" => "bf6",
            "battlefield v" => "bfv",
            "battlefield hardline" or "battlefield hardline ultimate edition" => "bfh",
            "battlefield bad company 2" => "bc2",
            "black myth wukong" => "wukong",
            "borderlands" => "bl",
            "borderlands 2" => "bl2",
            "borderlands 2 vr" => "bl2 vr",
            "borderlands 3" => "bl3",
            "borderlands 4" => "bl4",
            "borderlands the pre-sequel" => "bl tps",
            "call of duty black ops cold war" => "cod cw",
            "call of duty black ops ii" => "cod bo2",
            "call of duty black ops iii" => "cod bo3",
            "call of duty black ops 4" => "cod bo4",
            "call of duty black ops 6" => "cod bo6",
            "call of duty black ops 7" => "cod bo7",
            "call of duty black ops" => "cod bo",
            "call of duty modern warfare 2" or "call of duty modern warfare ii" => "cod mw2",
            "call of duty modern warfare 3" or "call of duty modern warfare iii" => "cod mw3",
            "call of duty modern warfare 4" => "cod mw4",
            "call of duty modern warfare remastered" => "cod mwr",
            "call of duty modern warfare 2 campaign remastered" => "mw2cr",
            "call of duty 4 modern warfare" => "cod4 mw",
            "call of duty world at war" => "cod waw",
            "call of duty wwii" => "cod wwii",
            "call of duty infinite warfare" => "cod iw",
            "call of duty advanced warfare" => "cod aw",
            "call of duty warzone" => "warzone",
            "cities skylines" => "csl",
            "cities skylines ii" or "cities skylines 2" => "csl2",
            "cyberpunk 2077" => "cp2077",
            "dark souls remastered" => "dsr",
            "dark souls ii" => "ds2",
            "dark souls iii" => "ds3",
            "deep rock galactic" => "drg",
            "death stranding" => "ds",
            "death stranding director's cut" => "ds dc",
            "devil may cry 4 special edition" => "dmc4 se",
            "devil may cry 5" => "dmc5",
            "dragon ball fighterz" => "dbfz",
            "dragon ball xenoverse 2" => "dbxv2",
            "dragon ball sparking! zero" => "dbsz",
            "dying light" => "dl",
            "dying light 2 stay human" => "dl2",
            "dying light the beast" => "dl beast",
            "ea sports fc 24" => "fc 24",
            "ea sports fc 25" => "fc 25",
            "ea sports fc 26" => "fc 26",
            "ea sports wrc" => "ea wrc",
            "elden ring" => "er",
            "escape from tarkov arena" => "efta",
            "final fantasy xiv" or "final fantasy xiv online" => "ffxiv",
            "final fantasy vii remake intergrade" => "ff7r",
            "final fantasy vii rebirth" => "ff7rb",
            "forza horizon 4" => "fh4",
            "forza horizon 5" => "fh5",
            "forza horizon 6" => "fh6",
            "forza motorsport" => "forza ms",
            "genshin impact" => "genshin",
            "half-life 2" => "hl2",
            "half-life alyx" => "hl alyx",
            "helldivers 2" => "hd2",
            "honkai star rail" => "hsr",
            "honkai impact 3rd" => "hi3",
            "left 4 dead 2" => "l4d2",
            "marvel rivals" => "rivals",
            "metal gear solid delta snake eater" => "mgs d",
            "metal gear solid v ground zeroes" => "mgsv gz",
            "metal gear solid v the phantom pain" => "mgsv tpp",
            "minecraft - badlion client" => "badlion",
            "minecraft - fast client" => "fast mc",
            "minecraft - feather client" => "feather",
            "minecraft - legacy launcher" => "mc leg",
            "minecraft - lunar client" => "lunar mc",
            "minecraft - silent client" => "mc sil",
            "minecraft - tlauncher" => "tl mc",
            "minecraft" => "mc",
            "monster hunter world" => "mhw",
            "monster hunter rise" => "mhr",
            "monster hunter wilds" => "mh wilds",
            "mortal kombat 1" => "mk1",
            "mortal kombat 11" => "mk11",
            "mortal kombat x" => "mkx",
            "mount & blade ii bannerlord" => "mb2",
            "mount & blade warband" => "mb wb",
            "need for speed carbon" => "nfs c",
            "need for speed heat" => "nfs heat",
            "need for speed hot pursuit" => "nfs hp",
            "need for speed most wanted" => "nfs mw",
            "need for speed payback" => "nfs pb",
            "need for speed unbound" => "nfs unb",
            "overwatch" => "ow",
            "overwatch 2" => "ow2",
            "path of exile" => "poe",
            "path of exile 2" => "poe2",
            "payday the heist" => "pdth",
            "red dead redemption" => "rdr",
            "resident evil 4 ultimate hd edition" => "re4 hd",
            "resident evil 7 biohazard" => "re7",
            "resident evil village" or "resident evil village gold edition" => "re8",
            "resident evil requiem" => "re9",
            "risk of rain 2" => "ror2",
            "rocket league" => "rl",
            "sea of thieves" => "sot",
            "sid meier's civilization iii complete" => "civ3",
            "sid meier's civilization iv" => "civ4",
            "sid meier's civilization v" => "civ5",
            "sid meier's civilization vi" => "civ6",
            "sid meier's civilization vii" => "civ7",
            "star wars battlefront ii" => "swbf2",
            "star wars jedi fallen order" => "jfo",
            "star wars jedi survivor" => "js",
            "star wars the old republic" => "swtor",
            "street fighter 6" => "sf6",
            "s.t.a.l.k.e.r. 2 heart of chornobyl" => "stalker2",
            "s.t.a.l.k.e.r. call of pripyat" or "s.t.a.l.k.e.r. call of prypiat - enhanced edition" => "st cop",
            "s.t.a.l.k.e.r. clear sky" or "s.t.a.l.k.e.r. clear sky - enhanced edition" => "st cs",
            "s.t.a.l.k.e.r. shadow of chernobyl" or "s.t.a.l.k.e.r. shadow of chornobyl - enhanced edition" => "st soc",
            "team fortress 2" => "tf2",
            "the elder scrolls online" => "eso",
            "the elder scrolls iii morrowind" => "tes iii",
            "the elder scrolls iv oblivion" => "oblivion",
            "the elder scrolls iv oblivion remastered" => "tes iv r",
            "the elder scrolls v skyrim" or "the elder scrolls v skyrim - special edition" => "skyrim",
            "the elder scrolls v skyrim vr" => "sky vr",
            "the last of us part i" => "tlou1",
            "the last of us part ii remastered" => "tlou2",
            "the witcher 3 wild hunt" => "tw3",
            "titanfall 2" => "titanf 2",
            "tom clancy's the division" => "division",
            "tom clancy's the division 2" => "td2",
            "total war warhammer iii" => "tww3",
            "warhammer 40,000 darktide" => "darktide",
            "warhammer 40,000 space marine 2" => "sm2",
            "war thunder" => "wt",
            "world of tanks" => "wot",
            "world of warcraft classic" => "wow cl",
            "world of warships" => "wows",
            "american truck simulator" => "ats",
            "batman arkham asylum - game of the year edition" => "baa",
            "batman arkham city - game of the year edition" => "bac",
            "batman arkham knight" => "bak",
            "batman arkham origins" => "bao",
            "batman arkham vr" => "arkhamvr",
            "bioshock infinite" => "bs inf",
            "bioshock 2 remastered" => "bs2r",
            "bioshock remastered" => "bsr",
            "call of juarez gunslinger" => "coj g",
            "command & conquer red alert 2 and yuri’s revenge" or "command & conquer red alert 2 and yuri's revenge" => "ra2 yr",
            "command & conquer red alert 3" => "ra3",
            "command & conquer remastered collection" => "c&c rem",
            "command & conquer tiberian sun and firestorm" => "c&c ts",
            "command & conquer 3 kane's wrath" => "c&c3 kw",
            "command & conquer 3 tiberium wars" => "c&c3 tw",
            "company of heroes" => "coh",
            "crusader kings" => "ck",
            "deus ex human revolution - director's cut" => "de hr dc",
            "deus ex mankind divided" => "de md",
            "dishonored" => "dh",
            "dishonored 2" => "dh2",
            "dishonored death of the outsider" => "dh doto",
            "dragon's dogma 2" => "dd2",
            "dyson sphere program" => "dsp",
            "elite dangerous" => "elite d",
            "euro truck simulator" => "ets",
            "euro truck simulator 2" => "ets2",
            "fallout 3 game of the year edition" => "fo3",
            "fallout 4 vr" => "fo4 vr",
            "fallout a post nuclear role playing game" => "fo1",
            "fallout new vegas" => "fnv",
            "five nights at freddy's" => "fnaf",
            "five nights at freddy's help wanted" => "fnaf hw",
            "five nights at freddy's help wanted 2" => "fnaf hw2",
            "five nights at freddy's security breach" => "fnaf sb",
            "five nights at freddy's sister location" => "fnaf sl",
            "hades ii" => "hades 2",
            "hogwarts legacy" => "hogwarts",
            "kerbal space program" => "ksp",
            "kingdom come deliverance" => "kcd",
            "kingdom come deliverance ii" => "kcd2",
            "life is strange" => "lis",
            "life is strange before the storm" => "lis bts",
            "life is strange double exposure" => "lis de",
            "life is strange true colors" => "lis tc",
            "magic the gathering arena" => "mtga",
            "mass effect" => "me",
            "mass effect andromeda - deluxe edition" => "me a",
            "mass effect legendary edition" => "me le",
            "microsoft flight simulator" => "msfs",
            "microsoft flight simulator 2024" => "msfs2024",
            "middle-earth shadow of mordor" => "som",
            "middle-earth shadow of war" => "sow",
            "no man's sky" => "nms",
            "ori and the blind forest" => "ori bf",
            "ori and the will of the wisps" => "ori wotw",
            "plants vs. zombies" => "pvz",
            "plants vs. zombies garden warfare 2 - deluxe edition" => "pvz gw2",
            "prince of persia the lost crown" => "pop tlc",
            "prince of persia the sands of time" => "pop sot",
            "project zomboid" => "pz",
            "sid meier's civilization beyond earth" => "civ be",
            "slay the spire" => "sts",
            "the binding of isaac" => "tboi",
            "the binding of isaac rebirth" => "tboi r",
            "the walking dead the final season" => "twd tfs",
            "the walking dead the telltale definitive series" => "twd tds",
            "tiny tina's wonderlands" => "ttw",
            "tomb raider i•ii•iii remastered" => "tr 1–3",
            "tomb raider iv•v•vi remastered" => "tr 4–6",
            "trackmania nations forever" => "tmnf",
            "trackmania united forever" => "tmuf",
            "warcraft iii reforged" => "wc3r",
            "watch dogs" => "wd",
            "watch dogs legion" => "wdl",
            "wolfenstein the new order" => "wtno",
            "wolfenstein ii the new colossus" => "w2 tnc",
            _ => Fits(name) ? name : GetNumberedSeriesLabel(name) ?? name,
        };
        if (Fits(label)) return label;

        var words = WordParts().Matches(label).Select(word => word.Value).ToArray();
        if (words.Length > 1)
        {
            var initials = new StringBuilder();
            foreach (string word in words)
            {
                if (word is "a" or "an" or "and" or "for" or "in" or "of" or "the" or "to") continue;
                initials.Append(char.IsDigit(word[0]) || (word.Length > 1 && GetInstallmentNumber(word) != null)
                    ? word : StringInfo.GetNextTextElement(word));
            }
            if (initials.Length >= 2 && Fits(initials.ToString())) return initials.ToString();
        }

        return Truncate(label, MaxLabelLength);
    }

    private static string? GetNumberedSeriesLabel(string name)
    {
        foreach (var (series, shortName) in NumberedSeries)
        {
            if (name.Length <= series.Length + 1 || name[series.Length] != ' ' ||
                !name.StartsWith(series, StringComparison.Ordinal)) continue;
            string? number = GetInstallmentNumber(name[(series.Length + 1)..]);
            if (number != null) return shortName + number;
        }
        return null;
    }

    private static string? GetInstallmentNumber(string value) => value switch
    {
        "i" => "1", "ii" => "2", "iii" => "3", "iv" => "4", "v" => "5", "vi" => "6", "vii" => "7", "viii" => "8",
        "ix" => "9", "x" => "10", "xi" => "11", "xii" => "12", "xiii" => "13", "xiv" => "14", "xv" => "15", "xvi" => "16",
        _ => value.Length is > 0 and <= 4 && value.All(char.IsAsciiDigit) ? value : null,
    };

    internal static string Disambiguate(string category, string label, IEnumerable<string> otherCategories)
    {
        string name = ReplayItem.FormatCategory(category);
        if (label == "gta v")
        {
            if (name.EndsWith(" legacy", StringComparison.Ordinal)) return "gta v legacy";
            if (name.EndsWith(" enhanced", StringComparison.Ordinal)) return "gta v enhanced";
            return label;
        }

        var sharedWords = otherCategories.SelectMany(c => WordParts().Matches(c).Select(m => m.Value))
            .ToHashSet(StringComparer.Ordinal);
        string? qualifier = WordParts().Matches(name).Select(m => m.Value)
            .FirstOrDefault(word => word.Length > 1 && !sharedWords.Contains(word));
        return qualifier is null ? Truncate(name, MaxDistinctLabelLength)
            : $"{label} {Truncate(qualifier, MaxDistinctLabelLength - StringInfo.ParseCombiningCharacters(label).Length - 1)}";
    }

    private static bool Fits(string label) => StringInfo.ParseCombiningCharacters(label).Length <= MaxLabelLength;

    private static string Truncate(string value, int maxLength)
    {
        int[] positions = StringInfo.ParseCombiningCharacters(value);
        return positions.Length <= maxLength ? value : $"{value[..positions[maxLength - 1]].TrimEnd()}…";
    }

    [GeneratedRegex(@"[\p{L}\p{M}]+(?:['’][\p{L}\p{M}]+)*|\p{Nd}+")]
    private static partial Regex WordParts();
}
