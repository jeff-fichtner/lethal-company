using Live.Protocol;

namespace Save.Tools;

/// <summary>What an item's saved number means, for the kinds that have one.</summary>
public enum Detail
{
    /// <summary>The game saves no number for this kind.</summary>
    None,

    /// <summary>The game saves a number for this kind and gives it no meaning: always 0.</summary>
    Unused,

    /// <summary>Which of the game's names a radar booster has; -1 has the game pick one.</summary>
    BoosterName,

    /// <summary>Shells in a shotgun.</summary>
    Shells,

    /// <summary>How full a can is, in percent.</summary>
    Fill,

    /// <summary>The number of the item inside a gift.</summary>
    Contents,
}

public sealed record ItemKind(int Id, string Name, bool Scrap, Detail Detail = Detail.None, bool Loads = true);

/// <summary>Furniture, a ship upgrade or a suit. One that comes with the ship is there whatever the save says.</summary>
public sealed record Furnishing(int Id, string Name, bool ComesWithTheShip = false);

public sealed record Moon(int Id, string Name, bool Loads = true);

/// <summary>
/// The game's own lists, by their place in them: saves name things by that number. Mods can add to the
/// lists; what they add is not known here.
/// </summary>
public static class GameLists
{
    /// <summary>The game version the lists are from.</summary>
    public const int Version = 81;

    public static readonly IReadOnlyList<ItemKind> Items =
    [
        new(0, "Binoculars", false),
        new(1, "Boombox", false),
        new(2, "box", false, Loads: false),
        new(3, "Flashlight", false),
        new(4, "Jetpack", false),
        new(5, "Key", false),
        new(6, "Lockpicker", false),
        new(7, "Apparatus", true),
        new(8, "Mapper", false),
        new(9, "Pro-flashlight", false),
        new(10, "Shovel", false),
        new(11, "Stun grenade", false),
        new(12, "Extension ladder", false),
        new(13, "TZP-Inhalant", false),
        new(14, "Walkie-talkie", false),
        new(15, "Zap gun", false),
        new(16, "Magic 7 ball", true),
        new(17, "Airhorn", true),
        new(18, "Bell", true),
        new(19, "Big bolt", true),
        new(20, "Bottles", true),
        new(21, "Brush", true),
        new(22, "Candy", true),
        new(23, "Cash register", true),
        new(24, "Chemical jug", true),
        new(25, "Clown horn", true),
        new(26, "Large axle", true),
        new(27, "Teeth", true),
        new(28, "Dust pan", true),
        new(29, "Egg beater", true),
        new(30, "V-type engine", true),
        new(31, "Golden cup", true),
        new(32, "Fancy lamp", true),
        new(33, "Painting", true),
        new(34, "Plastic fish", true),
        new(35, "Laser pointer", true),
        new(36, "Gold bar", true),
        new(37, "Hairdryer", true),
        new(38, "Magnifying glass", true),
        new(39, "Metal sheet", true),
        new(40, "Cookie pan", true),
        new(41, "Mug", true),
        new(42, "Perfume bottle", true),
        new(43, "Old phone", true),
        new(44, "Jar of pickles", true),
        new(45, "Pill bottle", true),
        new(46, "Remote", true),
        new(47, "Ring", true),
        new(48, "Toy robot", true),
        new(49, "Rubber Ducky", true),
        new(50, "Red soda", true),
        new(51, "Steering wheel", true),
        new(52, "Stop sign", true),
        new(53, "Tea kettle", true),
        new(54, "Toothpaste", true),
        new(55, "Toy cube", true),
        new(56, "Hive", true),
        new(57, "Radar-booster", false, Detail.BoosterName),
        new(58, "Yield sign", true),
        new(59, "Shotgun", true, Detail.Shells),
        new(60, "Ammo", false, Detail.Unused),
        new(61, "Spray paint", false, Detail.Fill),
        new(62, "Homemade flashbang", true),
        new(63, "Gift", true, Detail.Contents),
        new(64, "Flask", true),
        new(65, "Tragedy", true),
        new(66, "Comedy", true),
        new(67, "Whoopie cushion", true),
        new(68, "Kitchen knife", true),
        new(69, "Easter egg", true),
        new(70, "Weed killer", false, Detail.Fill),
        new(71, "Soccer ball", true),
        new(72, "Control pad", true),
        new(73, "Garbage lid", true),
        new(74, "Plastic cup", true),
        new(75, "Toilet paper", true),
        new(76, "Clock", true),
        new(77, "Toy train", true),
        new(78, "Zed Dog", true),
        new(79, "Belt bag", false, Detail.Unused),
        new(80, "Egg", true),
        new(81, "Hand", true),
        new(82, "Bone", true),
        new(83, "Ribcage", true),
        new(84, "Ear", true),
        new(85, "Foot", true),
        new(86, "Knee", true),
        new(87, "Heart", true),
        new(88, "Tongue", true),
    ];

    public static readonly IReadOnlyList<Furnishing> Furnishings =
    [
        new(0, "Orange suit", ComesWithTheShip: true),
        new(1, "Green suit"),
        new(2, "Hazard suit"),
        new(3, "Pajama suit"),
        new(4, "Cozy lights"),
        new(5, "Teleporter"),
        new(6, "Television"),
        new(7, "Cupboard", ComesWithTheShip: true),
        new(8, "File Cabinet", ComesWithTheShip: true),
        new(9, "Toilet"),
        new(10, "Shower"),
        new(11, "Light switch", ComesWithTheShip: true),
        new(12, "Record player"),
        new(13, "Table"),
        new(14, "Romantic table"),
        new(15, "Bunkbeds", ComesWithTheShip: true),
        new(16, "Terminal", ComesWithTheShip: true),
        new(17, "Signal translator"),
        new(18, "Loud horn"),
        new(19, "Inverse Teleporter"),
        new(20, "JackOLantern"),
        new(21, "Welcome mat"),
        new(22, "Goldfish"),
        new(23, "Plushie pajama man"),
        new(24, "Purple Suit"),
        new(25, "Bee Suit"),
        new(26, "Bunny Suit"),
        new(27, "Disco Ball"),
        new(28, "Microwave"),
        new(29, "Sofa chair"),
        new(30, "Fridge"),
        new(31, "Classic painting"),
        new(32, "Electric chair"),
        new(33, "Dog house"),
    ];

    /// <summary>44 Liquidation is in the list, but the game has no scene for it to land in.</summary>
    public static readonly IReadOnlyList<Moon> Moons =
    [
        new(0, "41 Experimentation"),
        new(1, "220 Assurance"),
        new(2, "56 Vow"),
        new(3, "71 Gordion"),
        new(4, "61 March"),
        new(5, "20 Adamance"),
        new(6, "85 Rend"),
        new(7, "7 Dine"),
        new(8, "21 Offense"),
        new(9, "8 Titan"),
        new(10, "68 Artifice"),
        new(11, "44 Liquidation", Loads: false),
        new(12, "5 Embrion"),
    ];

    public static ItemKind? Item(int id)
    {
        return id >= 0 && id < Items.Count ? Items[id] : null;
    }

    public static ItemKind FindItem(string name)
    {
        var item = Items.FirstOrDefault(i => Same(i.Name, name))
            ?? throw new ToolException($"The game has no item named {name}; names lists them");
        return item.Loads
            ? item
            : throw new ToolException($"{item.Name} has nothing the game could load: it is an unused entry in its list");
    }

    public static string ItemName(int id)
    {
        return Item(id)?.Name ?? $"unknown item {id}";
    }

    public static string FurnishingName(int id)
    {
        return id >= 0 && id < Furnishings.Count ? Furnishings[id].Name : $"unknown furniture {id}";
    }

    public static Furnishing FindFurnishing(string name)
    {
        return Furnishings.FirstOrDefault(f => Same(f.Name, name))
            ?? throw new ToolException($"The game has no furniture, upgrade or suit named {name}; names lists them");
    }

    public static string MoonName(int id)
    {
        return id >= 0 && id < Moons.Count ? Moons[id].Name : $"unknown moon {id}";
    }

    /// <summary>A moon by its full name (41 Experimentation) or without its number.</summary>
    public static Moon FindMoon(string name)
    {
        var moon = Moons.FirstOrDefault(m => Same(m.Name, name) || Same(m.Name[(m.Name.IndexOf(' ') + 1)..], name))
            ?? throw new ToolException($"The game has no moon named {name}; names lists them");
        return moon.Loads
            ? moon
            : throw new ToolException($"{moon.Name} is in the game's list, but the game has no scene for it: the ship could not land");
    }

    private static bool Same(string a, string b)
    {
        return string.Equals(a, b.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
