using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace InstantReplay;

internal static partial class GameCategoryLabels
{
    private const int MaxLabelLength = 8;

    internal static string GetFilterLabel(string category)
    {
        string name = ReplayItem.FormatCategoryLabel(category);
        string label = name switch
        {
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
            _ => name,
        };
        if (Fits(label)) return label;

        var words = WordParts().Matches(label).Select(word => word.Value).ToArray();
        if (words.Length > 1)
        {
            var initials = new StringBuilder();
            foreach (string word in words)
            {
                if (word is "a" or "an" or "and" or "for" or "in" or "of" or "the" or "to") continue;
                initials.Append(char.IsDigit(word[0]) || word is "ii" or "iii" or "iv" or "vi" or "vii" or "viii" or "ix" or "xi" or "xii" or "xiii" or "xiv" or "xv" or "xvi"
                    ? word : StringInfo.GetNextTextElement(word));
            }
            if (initials.Length >= 2 && Fits(initials.ToString())) return initials.ToString();
        }

        int[] positions = StringInfo.ParseCombiningCharacters(label);
        return $"{label[..positions[MaxLabelLength - 1]].TrimEnd()}…";
    }

    internal static string Disambiguate(string category, string label)
    {
        string name = ReplayItem.FormatCategory(category);
        if (label != "gta v") return name;

        if (name.EndsWith(" legacy", StringComparison.Ordinal)) return "gta v legacy";
        if (name.EndsWith(" enhanced", StringComparison.Ordinal)) return "gta v enhanced";
        return label;
    }

    private static bool Fits(string label) => StringInfo.ParseCombiningCharacters(label).Length <= MaxLabelLength;

    [GeneratedRegex(@"[\p{L}\p{M}]+(?:['’][\p{L}\p{M}]+)*|\p{Nd}+")]
    private static partial Regex WordParts();
}
