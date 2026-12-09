using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using GamesByMalcs.Melvor2;
using GamesByMalcs.Melvor2.Components.CombatFood;
using GamesByMalcs.Melvor2.Components.Equipment;
using GamesByMalcs.Melvor2.Components.Experience;
using GamesByMalcs.Melvor2.Components.ItemBurying;
using GamesByMalcs.Melvor2.Components.Inventories;
using GamesByMalcs.Melvor2.Components.Toolbelt;
using GamesByMalcs.Melvor2.Data.Items;
using GamesByMalcs.Melvor2.Entities;
using GamesByMalcs.Melvor2.Entities.Bank;
using Godot;
using MelvorModLoader;

namespace BankOrganizer;

// Tested against: Melvor Idle 2 v0.11.7 (NOT yet play-tested).
// Mods menu / F9: preview -> confirm -> create/rename tabs, route every item, move existing stacks.
// Does NOT change the bank sort mode and does NOT touch tag affinities.
public sealed class BankOrganizerMod : IMod
{
    private const string Ns = "MelvorBase:";
    private const int Inbox = 0, Melee = 1, Ranged = 2, MagicGear = 3, Combat = 4, Skilling = 5, Ores = 6, Wood = 7, Food = 8, Craft = 9, Farm = 10, MagicTab = 11, Collect = 12, Tools = 13, Hunt = 14, Junk = 15;

    private static readonly (string Name, string? Legacy)[] Tabs =
    {
        ("Inbox", null), ("Melee Gear", null), ("Ranged Gear", null), ("Magic Gear", null), ("Combat Gear", null),
        ("Skilling Gear", null), ("Ores & Bars", null), ("Wood & Seeds", null), ("Fish & Food", null),
        ("Craft & Fletch", null), ("Farm & Herbs", null), ("Magic", null), ("Collectables", "Sell Pile"),
        ("Tools & Potions", null), ("Hunting & Drops", null), ("Junk", null),
    };

    // Explicit id lists (carried over from Easy Bank Setup, typo fixed). Rank = list order.
    private static readonly Dictionary<int, string[]> Lists = new()
    {
        [Ores] = "Stone Clay CopperOre IronOre SilverOre Coal MithrilOre GoldOre AdamantiteOre RuniteOre DawnsteelOre MeteoriteOre DenseCoal DragoniteOre Sulfur CopperBar IronBar SilverBar SteelBar MithrilBar GoldBar AdamantiteBar RuniteBar DawnsteelBar IronsteelBar MeteoriteBar RefinedMeteoriteBar DragoniteBar DragonruneBar".Split(' '),
        [Wood] = "NormalLog OakLog WillowLog TeakLog MapleLog MahoganyLog YewLog MagicLog AshenLog HardOakLog RedwoodLog BlessedLog BlessedOakLog BlessedWillowLog OakTreeSeed WillowTreeSeed TeakTreeSeed MapleTreeSeed MahoganyTreeSeed YewTreeSeed MagicTreeSeed AshenTreeSeed HardOakTreeSeed RedwoodTreeSeed BirdNest EagleNest Ash".Split(' '),
        [Food] = "RawShrimp RawSardine RawHerring RawPerch RawTrout RawMackerel RawPike RawMoonlightMinnow RawSalmon RawLobster RawGlowfin RawSeaBream RawCod RawSeaBass RawStripedMullet RawLionfish RawGlowingJellyfish RawTuna RawShark RawGlowingSquid RawGiantEel RawMantaRay RawWhale RawSoulfin RawBeef RawChicken RawGriffinSteak RawMeat Shrimp Sardine Herring Perch Trout Mackerel Pike MoonlightMinnow Salmon Lobster Glowfin SeaBream Cod SeaBass StripedMullet Lionfish GlowingJellyfish Tuna Shark GlowingSquid GiantEel MantaRay Whale Beef Chicken GriffinSteak ReliefRationsMeat ReliefRationsSeafood ReliefRationsVeggie Flour Sugar Cheese Bread BasicDough SweetDough CakeBase SoupBase SushiBase MinnowPie BeefSandwich ChickenSandwich LobsterSandwich TunaSandwich BananaPancake ApplePancake CherryPancake MangoPancake StrawberryCake CarrotCake OrangeCake ApplePie CherryPie PumpkinPie SalmonSoup SeaBreamSoup LionfishSoup SharkSoup VegetableSoup TroutSushi SalmonSushi CodSushi GlowingSushi TunaSharkSushi VegetableSushi Cheeseburger Lasagna MulletStew CombinationPizza GlowingSoup BasicBait MackerelBait GlowfinBait GiantFishBait SeedBait VegeBait HoneyBarkBait MeatBait BonemealBait SparklingBait".Split(' '),
        [Craft] = "Flax String Bowstring ReinforcedString FortifiedString Rope Feathers ArrowShaft HeadlessArrows HeadlessBolts StoneArrowtips CopperArrowtips IronArrowtips SteelArrowtips MithrilArrowtips AdamantArrowtips RuneArrowtips DawnsteelArrowtips DragonArrowtips CopperJavelinHeads IronJavelinHeads SteelJavelinHeads MithrilJavelinHeads AdamantJavelinHeads RuneJavelinHeads DawnsteelJavelinHeads DragonJavelinHeads IronCrossbowHead SteelCrossbowHead MithrilCrossbowHead AdamantCrossbowHead RuneCrossbowHead DawnsteelCrossbowHead DragonCrossbowHead SteelSpearHead MithrilSpearHead AdamantSpearHead RuneSpearHead DawnsteelSpearHead DragonSpearHead ElkHide StripedHyenaHide CaribouHide ToragHide SandWurmHide StormLynxHide GreenDragonhide BlueDragonhide RedDragonhide BlackDragonhide StormDragonhide Leather ElkLeather StripedHyenaLeather CaribouLeather ToragLeather SandWurmLeather StormLynxLeather GreenDragonhideLeather BlueDragonhideLeather RedDragonhideLeather BlackDragonhideLeather StormDragonhideLeather UncutTopaz UncutSapphire UncutRuby UncutEmerald UncutDiamond UncutJadestone Topaz Sapphire Ruby Emerald Diamond Jadestone MoltenGlass GlassJar EmptyVial UnpoweredOrb".Split(' '),
        [Farm] = "Compost SuperCompost Coalmpost UltraCompost PenrilHerb SourweedHerb MantalymeHerb NomelHerb OxilymeHerb SporlyleHerb LarxHerb BarrentoeHerb Potato Onion Wheat Lettuce Sugarcane Strawberry Sunflower Garlic Corn Marigold Nightreed Watermelon SnapeGrass Nasturtium Tomato Rosemary Carrot Pumpkin WhiteLily Cabbage Chamomile Cauliflower Banana Apple Cherry Peach Orange Mango PenrilHerbSeed SourweedHerbSeed MantalymeHerbSeed NomelHerbSeed OxilymeHerbSeed SporlyleHerbSeed LarxHerbSeed BarrentoeHerbSeed HerbSeedPackI HerbSeedPackII PotatoSeed OnionSeed WheatSeed LettuceSeed StrawberrySeed SunflowerSeed GarlicSeed CornSeed MarigoldSeed NightreedSeed WatermelonSeed SnapeGrassSeed NasturtiumSeed TomatoSeed RosemarySeed CarrotSeed PumpkinSeed WhiteLilySeed CabbageSeed ChamomileSeed CauliflowerSeed BlackGrapeSeed BananaTreeSeed AppleTreeSeed CherryTreeSeed PeachTreeSeed OrangeTreeSeed MangoTreeSeed BlackGrape Rivergrass Baarley".Split(' '),
        [MagicTab] = "RuneEssence PureEssence AttunedEssence BloodEssence StormEssence AirRune MindRune WaterRune EarthRune FireRune ChaosRune BodyRune DeathRune DecayRune AstralRune BloodRune SoulRune VolatileFireRune MistRune DustRune MudRune SmokeRune SteamRune LavaRune".Split(' '),
        [Collect] = "RainbowCoral DeepSeaGlowstone PearlClam TornAncientSailcloth RustyAncientDagger Junk EmptyBirdNest EmptyEagleNest EmptyDrakeNest TreasureChest GoldenStardust".Split(' '),
    };

    // Product-tag fallback, checked in this order (most specific first).
    private static readonly (string Tag, int Tab)[] TagOrder =
    {
        ("Woodcutting", Wood), ("Mining", Ores), ("Fishing", Food), ("Farming", Farm), ("Hunting", Hunt), ("Ranching", Farm),
        ("Cooking", Food), ("Herblore", Farm), ("Smithing", Ores), ("Crafting", Craft), ("Fletching", Craft),
        ("Runecrafting", MagicTab), ("Beastcrafting", Hunt), ("Firemaking", Wood), ("Magic", MagicTab),
    };

    private ModContext _ctx = null!;
    private Dictionary<string, (int Tab, int Rank)>? _explicit;
    private CanvasLayer? _dialog;

    public void OnLoad(ModContext ctx)
    {
        _ctx = ctx;
        LoadSettings();
        // Listed in the loader's Mods menu (F1 / top-bar "Mods"); key can be changed there.
        ctx.AddWindow("Bank Organizer", Preview, Key.F9);
        ctx.Frame += OnFrame;
        ctx.Log("Loaded. Open the Mods menu (F1) > Bank Organizer, or press F9.");
    }

    // Auto-route: once Apply has run (auto.on exists), every ~1s move classified stacks out of Inbox.
    // Needed because runtime-created items (e.g. "OsR..." gear) are not in the registry at Apply time.
    private int _frames;
    private bool _busy;

    private void OnFrame()
    {
        if (++_frames % 60 != 0 || _busy) return;
        try
        {
            if (!File.Exists(Path.Combine(_ctx.Directory, "auto.on"))) return;
            if (GameAccess.IsComputingOffline || !TryGetBank(out var bank)) return;
            var inv = bank.Inventory;
            var inbox = inv.InventoryTabs.FirstOrDefault(t => string.Equals(t.Label, Tabs[Inbox].Name, StringComparison.OrdinalIgnoreCase));
            if (inbox == null || inbox.Stacks.Count == 0) return;
            // OneStyle can change an item in place (Make Rare, Reroll keep its id): read its affixes afresh each time.
            _osCache.Clear();
            var tabs = new BankTabInventory[TabCount];
            for (int i = 0; i < TabCount; i++)
            {
                var (name, legacy) = Tabs[i];
                tabs[i] = inv.InventoryTabs.FirstOrDefault(t => string.Equals(t.Label, name, StringComparison.OrdinalIgnoreCase) ||
                    (legacy != null && string.Equals(t.Label, legacy, StringComparison.OrdinalIgnoreCase)))!;
                if (tabs[i] == null) return;
            }
            _busy = true;
            // A locked stack never goes to Junk (as in Apply): OneStyle's Ember enchant puts the new item in the bank and
            // locks it right away, so without this a freshly enchanted item could be moved to Junk. It stays in Inbox.
            var pending = inbox.Stacks.Where(st => { int t = Classify(st.Item); return t > 0 && tabs[t] != inbox && !(t == Junk && st.IsLocked); }).ToArray();
            if (pending.Length == 0) return;
            var selected = inv.SelectedTab;
            int inboxIdx = inv.InventoryTabs.IndexOf(inbox);
            int moved = 0;
            var touched = new HashSet<int>();
            try
            {
                foreach (var st in pending)
                {
                    int target = Classify(st.Item);
                    int idx = IndexOf(inbox, st);
                    if (idx < 0 || (target == Junk && st.IsLocked)) continue;
                    inv.DefaultItemTabs[st.Item] = tabs[target];
                    if (inv.SelectedTab != inbox) inv.SelectTabAt(inboxIdx);
                    inv.MoveStackToTab(idx, inv.InventoryTabs.IndexOf(tabs[target]));
                    moved++;
                    touched.Add(target);
                }
                foreach (int ti in touched) SortTab(inv, tabs[ti], ti);
            }
            finally
            {
                if (selected != null && inv.SelectedTab != selected) inv.SelectTabAt(inv.InventoryTabs.IndexOf(selected));
            }
            if (moved > 0)
            {
                GameAccess.FindNode<BankInventoryComponentView>()?.Update();
                _ctx.Log($"Auto-routed {moved} new stack(s) out of Inbox.");
            }
        }
        catch (Exception ex) { _ctx.Log("Auto-route failed (disabled until restart): " + ex); try { File.Delete(Path.Combine(_ctx.Directory, "auto.on")); } catch { } }
        finally { _busy = false; }
    }

    private Dictionary<string, (int Tab, int Rank)> Explicit()
    {
        if (_explicit != null) return _explicit;
        var d = new Dictionary<string, (int, int)>();
        foreach (var (tab, ids) in Lists)
            for (int i = 0; i < ids.Length; i++) d.TryAdd(Ns + ids[i], (tab, i));
        return _explicit = d;
    }

    /// <summary>Returns target tab index, or -1 to leave the item where it is.</summary>
    private int Classify(Item item)
    {
        string id = item.Id;
        var caps = item.Capabilities;
        // Openables (chests, nests, seaweed...) live in Inbox so they can be opened.
        if (caps.Contains<OpenableCapability>()) return Inbox;
        if (Explicit().TryGetValue(id, out var e)) return e.Tab;
        if (caps.TryGet<EquipmentCapability>(out var eq))
        {
            // Stackable equipment (arrows, bolts, javelins, throwing weapons) is ammunition: keep it with fletching.
            if (caps.Contains<ToolbeltCapability>() && caps.Contains<WeaponCapability>()) return Skilling; // e.g. Farmer's Scythe
            if (eq.CanEquipQuantity && (eq.Type.Id == Ns + "Ammo" || caps.Contains<WeaponCapability>())) return Craft;
            if (IsSkillingGear(item, eq)) return Skilling;
            int style = CombatStyle(item, eq);
            return OneStyleFilter(item, eq, style);
        }
        if (caps.Contains<FoodCapability>()) return Food;
        if (caps.TryGet<ToolbeltCapability>(out var tb) && tb != null)
        {
            string lid = id.Contains(':') ? id[(id.IndexOf(':') + 1)..] : id;
            if (lid.EndsWith("Key") || lid.Contains("ChestKey")) return Collect;
            // Reusable worn tools/gloves/hats/pickaxes (not stackable, not consumed) = skilling gear; potions, scarecrows, charms etc. stay in Tools & Potions.
            if (!tb.CanEquipQuantity && (tb.ConsumesOn?.Count ?? 0) == 0)
                return tb.FitsInSlot.Id.StartsWith(Ns + "Combat") ? Combat : Skilling;
            return Tools;
        }
        if (caps.Contains<HuntingTrapCapability>() || caps.Contains<BuryCapability>()) return Hunt;
        if (caps.Contains<FishingBaitCapability>()) return Food;
        if (caps.Contains<CompostCapability>()) return Farm;
        if (caps.Contains<OpenableCapability>()) return Collect;
        if (string.Equals(item.Description?.Text?.Trim(), "Valuable item to be sold.", StringComparison.OrdinalIgnoreCase)) return Collect;
        string local = id.Contains(':') ? id[(id.IndexOf(':') + 1)..] : id;
        if (local.EndsWith("Key") || local.Contains("ChestKey") || local.Contains("KeyHalf")) return Collect;
        if (local.EndsWith("Rune")) return MagicTab;
        var productTags = item.BankTags.Where(t => t.IsProduct).Select(t => t.BankTag.Id).ToHashSet();
        foreach (var (tag, tab) in TagOrder)
            if (productTags.Contains(Ns + tag)) return tab;
        return -1;
    }

    // Skilling gear = equipment with no combat stats/ratings, not a weapon, not ammo, and no Combat tag.
    // Anything doubtful stays Combat Gear. Review preview.txt (lines marked SKILLING) before applying.
    private static bool IsSkillingGear(Item item, EquipmentCapability eq)
    {
        if (item.Capabilities.Contains<WeaponCapability>()) return false;
        if (eq.Type.Id == Ns + "Ammo") return false;
        if (eq.Stats.Stats.Count > 0 || eq.Stats.PowerRatings.Count > 0 || eq.Stats.ProtectionRatings.Count > 0) return false;
        if (item.BankTags.Any(t => t.BankTag.Id == Ns + "Combat")) return false;
        return true;
    }

    // Combat style from stat profile (damage type is always "Normal", so style lives in the stats):
    // melee = Stab/Slash/Crush/Block, ranged = Accurate/Powerful/LongRange, magic = Offensive/Defensive (+MagicDamage).
    // Plate has no Offensive/Defensive; wizard gear is Offensive/Defensive-heavy; leather/hide is ~balanced.
    // Unclear or hybrid gear goes to the general Combat Gear tab.
    private static int CombatStyle(Item item, EquipmentCapability eq)
    {
        if (eq.Type.Id == Ns + "Ammo") return Ranged;
        // Light-source gear (lanterns, pumpkins) is generic, not a style.
        if (item.Id.Contains("Lantern") || item.Id.Contains("Pumpkin")) return Combat;
        // Name override: some mage gear (e.g. SnakeskinMageShield) has melee-only stats.
        if (!item.Capabilities.Contains<WeaponCapability>() && (item.Id.Contains("Mage") || item.Id.Contains("Wizard"))) return MagicGear;
        var st = new Dictionary<string, double>();
        foreach (var v in eq.Stats.Stats) st[v.Stat.Id.Replace(Ns, "")] = v.Value;
        double G(string n) => st.TryGetValue(n, out var d) ? d : 0;
        string[] melee = { "Stab", "Slash", "Crush", "Block" }, rng = { "Accurate", "Powerful", "LongRange" }, mag = { "Offensive", "Defensive" };
        double Sum(string[] g, string suf) => g.Sum(n => G(n + suf));
        double am = Sum(melee, "AttackBonus"), ar = Sum(rng, "AttackBonus"), ag = Sum(mag, "AttackBonus");
        double m = am + Sum(melee, "DefenceBonus"), r = ar + Sum(rng, "DefenceBonus"), g = ag + Sum(mag, "DefenceBonus");
        double ms = G("MeleeStrengthBonus"), rs = G("RangedStrengthBonus"), md = G("MagicDamageBonus");

        if (item.Capabilities.TryGet<WeaponCapability>(out var wc) && wc != null)
        {
            string wt = wc.Type.Id.Replace(Ns, "");
            if (wc.RequiredAmmoType != null || wt is "Javelin" or "Boomerang" or "ThrowHammer" or "Bow" or "Crossbow" or "Crossbow2H") return Ranged;
            if (wt is "Staff" or "Wand") return MagicGear;
            if (md > 0 || (ag > 0 && ag >= am && ag >= ar)) return MagicGear;
            if (ar > am) return Ranged;
            if (am > 0) return Melee;
            return Combat;
        }
        int votes = (ms > 0 ? 1 : 0) + (rs > 0 ? 1 : 0) + (md > 0 ? 1 : 0);
        if (votes >= 2) return Combat;
        // Capes/rings/amulets that give stats in all three styles (no single-style strength bonus) are generic.
        bool jewelryOrCape = eq.Type.Id == Ns + "Ring" || eq.Type.Id == Ns + "Amulet" || eq.Type.Id == Ns + "Cape";
        if (jewelryOrCape && votes == 0 && m > 0 && r > 0 && g > 0) return Combat;
        if (ms > 0) return Melee;
        if (rs > 0) return Ranged;
        if (md > 0) return MagicGear;
        double max = Math.Max(m, Math.Max(r, g));
        if (max <= 0) return Combat;
        if (m == 0 && r == 0 && g <= 10 && md <= 0) return Combat; // tiny Offensive/Defensive-attack-only bonus (light sources)
        if (g > 1.4 * Math.Max(m, r)) return MagicGear;
        if (g > 0 && Math.Min(m, Math.Min(r, g)) >= 0.85 * max) return Ranged; // leather / hide: balanced
        if (g == 0) return r > m ? Ranged : Melee;
        return m >= r ? Melee : Ranged;
    }

    private static bool TryGetBank(out BankEntity bank)
    {
        bank = null!;
        Game? g = GameAccess.CurrentGame;
        if (g == null || !g.IsSaveLoaded) return false;
        if (!g.Entities.TryGetObjectById("MelvorBase:Bank", out GameEntity? e) || e is not BankEntity b) return false;
        bank = b;
        return true;
    }

    private void Preview()
    {
        _osCache.Clear();
        _osSeen.Clear();
        try
        {
            if (GameAccess.IsComputingOffline || !TryGetBank(out var bank)) { _ctx.Log("Load a character first."); return; }
            var inv = bank.Inventory;
            var counts = new int[Tabs.Length];
            int stay = 0, move = 0;
            var sb = new StringBuilder();
            for (int t = 0; t < inv.InventoryTabs.Count; t++)
                foreach (var st in inv.InventoryTabs[t].Stacks)
                {
                    int target = Classify(st.Item);
                    if (target < 0) { stay++; sb.AppendLine($"UNCLASSIFIED (stays in tab {t}): {st.Item.Id}"); continue; }
                    counts[target]++;
                    if (target != t) { move++; sb.AppendLine($"MOVE {st.Item.Id}: tab {t} -> {target} ({Tabs[target].Name})"); }
                    if (target == Skilling) sb.AppendLine($"  SKILLING: {st.Item.Id}");
                    if (st.Item.Id.Contains("OsR") && st.Item.Capabilities.TryGet<EquipmentCapability>(out var se))
                    {
                        string? sn = NaturalStyle(st.Item, se);
                        if (sn != null) _osSeen.Add((sn, Local2(se.Type.Id)));
                    }
                    if (st.Item.Id.Contains("OsR") && _cfg.Enabled)
                    {
                        var inf = OneStyleStats(st.Item);
                        string slotName = st.Item.Capabilities.TryGet<EquipmentCapability>(out var qe) ? Local2(qe.Type.Id) : "(no equipment)";
                        sb.AppendLine($"  OSR {st.Item.Id} tab={t} -> {Tabs[target].Name} slot={slotName} rarity={inf.Rarity} ilvl={inf.ILvl} affixes={(inf.Affixes == null ? "UNREADABLE" : string.Join(",", inf.Affixes.Select(a => a.Id + ":T" + a.Tier)))}");
                    }
                }
            File.WriteAllText(Path.Combine(_ctx.Directory, "preview.txt"), sb.ToString());
            _ctx.Log($"Preview: {move} stack(s) to move, {stay} unclassified. See preview.txt");
            ShowDialog($"{move} stack(s) will move, {stay} stay put. Sort mode is never changed. New items are auto-routed after Apply (delete mods\\BankOrganizer\\auto.on to stop). Details: preview.txt", Tabs.Select(x => x.Name).ToArray(), counts, move);
        }
        catch (Exception ex) { _ctx.Log("Preview failed: " + ex); }
    }

    // ---------------- OneStyle junk filter ----------------
    private sealed class StyleRule
    {
        // One block per item type. An item of that type must satisfy one of the blocks for its type. Types with no block are not filtered.
        public List<TypeRule> Rules { get; set; } = new();
        public int MinTier { get; set; } = 5; // 5 = any tier, 1 = T1 only
        // Old formats, migrated on load.
        public List<string> Slots { get; set; } = new();
        public List<Term> Terms { get; set; } = new();
        public List<string> Affixes { get; set; } = new();
        public bool And { get; set; }
    }

    private sealed class TypeRule
    {
        public string Slot { get; set; } = "";   // "" = not chosen yet, "*" = every item type
        // Terms read top to bottom. Or = true joins a term to the previous one with OR, false with AND (AND binds tighter).
        public List<Term> Terms { get; set; } = new();
    }

    private sealed class Term
    {
        public string Id { get; set; } = "";
        public bool Or { get; set; }
    }

    private sealed class Settings
    {
        public bool Enabled { get; set; }
        public Dictionary<string, StyleRule> Rules { get; set; } = new() { ["Melee"] = new(), ["Ranged"] = new(), ["Magic"] = new() };
    }

    private Settings _cfg = new();
    // The Junk tab only exists while the OneStyle filter is switched on.
    private int TabCount => (_cfg.Enabled && OneStyleReady) ? Tabs.Length : Tabs.Length - 1;
    private static readonly string[] Styles = { "Melee", "Ranged", "Magic" };
    private string SettingsFile() => Path.Combine(_ctx.Directory, "settings.json");

    private void LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsFile())) _cfg = JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsFile())) ?? new Settings();
        }
        catch (Exception ex) { _ctx.Log("settings.json unreadable, using defaults: " + ex.Message); _cfg = new Settings(); }
        foreach (var st in Styles) if (!_cfg.Rules.ContainsKey(st)) _cfg.Rules[st] = new StyleRule();
        foreach (var r in _cfg.Rules.Values)
        {
            if (r.Terms.Count == 0 && r.Affixes.Count > 0)
            {
                for (int i = 0; i < r.Affixes.Count; i++) r.Terms.Add(new Term { Id = r.Affixes[i], Or = i > 0 && !r.And });
                r.Affixes.Clear();
            }
            if (r.Rules.Count == 0 && r.Terms.Any(t => t.Id != ""))
            {
                foreach (var slot in r.Slots)
                    r.Rules.Add(new TypeRule { Slot = slot, Terms = r.Terms.Select(t => new Term { Id = t.Id, Or = t.Or }).ToList() });
                r.Slots.Clear(); r.Terms.Clear();
            }
        }
    }

    private void SaveSettings()
    {
        try { File.WriteAllText(SettingsFile(), JsonSerializer.Serialize(_cfg, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception ex) { _ctx.Log("Could not save settings: " + ex.Message); }
    }

    private string AffixFile() => Path.Combine(Path.GetDirectoryName(_ctx.Directory.TrimEnd('\\', '/')) ?? "", "OneStyle", "data", "affixes.json");

    private sealed record AffixDef(string Id, string Name, string Text, string[] Slots);
    private List<AffixDef>? _affixDefs;

    private List<AffixDef> Affixes()
    {
        if (_affixDefs != null) return _affixDefs;
        var list = new List<AffixDef>();
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(AffixFile()));
            foreach (var e in doc.RootElement.EnumerateArray())
                list.Add(new AffixDef(e.GetProperty("Id").GetString() ?? "", e.GetProperty("Name").GetString() ?? "", e.GetProperty("Text").GetString() ?? "",
                    e.GetProperty("Slots").EnumerateArray().Select(x => x.GetString() ?? "").ToArray()));
        }
        catch (Exception ex) { _ctx.Log("Could not read OneStyle affixes: " + ex.Message); }
        return _affixDefs = list.OrderBy(a => a.Name).ToList();
    }

    private StyleRule? RuleForTab(int tab) => tab switch
    {
        Melee => _cfg.Rules["Melee"], Ranged => _cfg.Rules["Ranged"], MagicGear => _cfg.Rules["Magic"], _ => null,
    };

    // Rolled (non-unique) OneStyle gear whose slot is ticked for its style and that lacks the required affixes goes to Junk.
    // Style of rolled gear before filtering ("Melee"/"Ranged"/"Magic"), or null for generic/skilling gear.
    private string? NaturalStyle(Item item, EquipmentCapability eq)
    {
        if (IsSkillingGear(item, eq)) return null;
        int t = CombatStyle(item, eq);
        return t == Melee ? "Melee" : t == Ranged ? "Ranged" : t == MagicGear ? "Magic" : null;
    }

    private static List<Term> ActiveTerms(TypeRule r) => r.Terms.Where(t => !string.IsNullOrEmpty(t.Id)).ToList();

    private static IEnumerable<TypeRule> RulesFor(StyleRule rule, string slot) =>
        rule.Rules.Where(r => (r.Slot == slot || r.Slot == "*") && ActiveTerms(r).Count > 0);

    private static bool Satisfies(TypeRule r, HashSet<string> have)
    {
        var terms = ActiveTerms(r);
        bool any = false, group = true;
        for (int i = 0; i < terms.Count; i++)
        {
            if (i > 0 && terms[i].Or) { any |= group; group = true; }
            group &= have.Contains(terms[i].Id);
        }
        return any | group;
    }

    private int OneStyleFilter(Item item, EquipmentCapability eq, int styleTab)
    {
        // (OneStyleReady as for TabCount: without it there is no Junk tab to send anything to)
        if (!_cfg.Enabled || !item.Id.Contains("OsR") || !OneStyleReady) return styleTab;
        var rule = RuleForTab(styleTab);
        if (rule == null) return styleTab;
        var matching = RulesFor(rule, Local2(eq.Type.Id)).ToList();
        if (matching.Count == 0) return styleTab; // no rule for this item type
        var info = OneStyleStats(item);
        if (info.Affixes == null || info.Rarity >= 4) return styleTab; // not readable, or Unique: never filtered
        var have = info.Affixes.Where(a => a.Tier <= rule.MinTier).Select(a => a.Id).ToHashSet();
        return matching.Any(r => Satisfies(r, have)) ? styleTab : Junk;
    }

    // Better tiers of the chosen affixes sort first (T1 = 5 points ... T5 = 1 point per matched affix).
    private int RuleScore(StyleRule rule, Item item)
    {
        var info = OneStyleStats(item);
        if (info.Affixes == null || !item.Capabilities.TryGet<EquipmentCapability>(out var eq)) return 0;
        var ids = RulesFor(rule, Local2(eq.Type.Id)).SelectMany(r => ActiveTerms(r)).Select(t => t.Id).ToHashSet();
        if (ids.Count == 0) return 0;
        int score = 0;
        foreach (var (id, tier) in info.Affixes) if (ids.Contains(id)) score += Math.Max(0, 6 - tier);
        return score;
    }

    // ---------------- UI ----------------
    private static readonly Color Gold = new(0.90f, 0.75f, 0.35f), Muted = new(0.56f, 0.59f, 0.64f), CardBg = new(0.086f, 0.102f, 0.125f), Ink = new(0.9f, 0.9f, 0.92f);
    private string _activeStyle = "Melee";
    private readonly List<(string Style, string Slot)> _osSeen = new(); // rolled gear in the bank, for "items affected" counts

    private static StyleBoxFlat Box(Color bg, Color? border = null, int left = 0, int radius = 8, float margin = 12f)
    {
        var st = new StyleBoxFlat { BgColor = bg, BorderColor = border ?? bg };
        if (border != null) st.SetBorderWidthAll(1);
        if (left > 0) st.BorderWidthLeft = left;
        st.SetCornerRadiusAll(radius); st.SetContentMarginAll(margin);
        return st;
    }

    private static PanelContainer Card(Color? accent = null, Color? bg = null, int left = 0, float margin = 14f)
    {
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel", Box(bg ?? CardBg, accent ?? new Color(0.14f, 0.16f, 0.2f), left, 8, margin));
        return card;
    }

    private static Label Text(string text, int size = 13, Color? color = null, bool wrap = false)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? Ink);
        if (wrap) l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return l;
    }

    private static Color StyleColor(string style) => style switch
    {
        "Melee" => new Color(0.85f, 0.42f, 0.36f), "Ranged" => new Color(0.44f, 0.75f, 0.45f), _ => new Color(0.42f, 0.61f, 0.88f),
    };

    private static Button Flat(string text, Vector2 size, bool danger = false)
    {
        var b = new Button { Text = text, CustomMinimumSize = size, FocusMode = Control.FocusModeEnum.None };
        var n = Box(new Color(0.11f, 0.13f, 0.16f), new Color(0.18f, 0.2f, 0.25f), 0, 6, 6f);
        var h = Box(new Color(0.16f, 0.18f, 0.22f), new Color(0.3f, 0.34f, 0.4f), 0, 6, 6f);
        b.AddThemeStyleboxOverride("normal", n); b.AddThemeStyleboxOverride("hover", h); b.AddThemeStyleboxOverride("pressed", h);
        b.AddThemeColorOverride("font_color", danger ? new Color(0.78f, 0.45f, 0.42f) : new Color(0.7f, 0.74f, 0.8f));
        b.AddThemeFontSizeOverride("font_size", 12);
        return b;
    }

    // Segmented control: one toggle button per label, exactly one selected.
    private static Control Seg(string[] labels, int selected, Action<int> changed, Color? on = null, int width = 44)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 0);
        var group = new ButtonGroup();
        for (int i = 0; i < labels.Length; i++)
        {
            int idx = i;
            var b = new Button { Text = labels[i], ToggleMode = true, ButtonGroup = group, ButtonPressed = i == selected, CustomMinimumSize = new Vector2(width, 28), FocusMode = Control.FocusModeEnum.None };
            b.AddThemeStyleboxOverride("normal", Box(new Color(0.11f, 0.13f, 0.16f), new Color(0.18f, 0.2f, 0.25f), 0, 4, 6f));
            b.AddThemeStyleboxOverride("hover", Box(new Color(0.15f, 0.17f, 0.21f), new Color(0.18f, 0.2f, 0.25f), 0, 4, 6f));
            var sel = Box(on ?? new Color(0.2f, 0.23f, 0.28f), on ?? new Color(0.3f, 0.34f, 0.4f), 0, 4, 6f);
            b.AddThemeStyleboxOverride("pressed", sel); b.AddThemeStyleboxOverride("hover_pressed", sel);
            b.AddThemeColorOverride("font_color", new Color(0.55f, 0.58f, 0.64f));
            b.AddThemeColorOverride("font_pressed_color", on != null ? new Color(0.1f, 0.08f, 0.04f) : Colors.White);
            b.AddThemeColorOverride("font_hover_pressed_color", on != null ? new Color(0.1f, 0.08f, 0.04f) : Colors.White);
            b.AddThemeFontSizeOverride("font_size", 12);
            b.Pressed += () => changed(idx);
            row.AddChild(b);
        }
        return row;
    }

    private Control Chip(string name, int count, bool junk)
    {
        var chip = Card(junk ? new Color(0.48f, 0.23f, 0.2f) : new Color(0.14f, 0.16f, 0.2f), junk ? new Color(0.14f, 0.09f, 0.09f) : new Color(0.094f, 0.11f, 0.133f), 0, 5f);
        chip.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var row = new HBoxContainer();
        var n = Text(name, 12, junk ? new Color(0.9f, 0.63f, 0.59f) : new Color(0.72f, 0.75f, 0.8f));
        n.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(n); row.AddChild(Text(count.ToString(), 12, Colors.White));
        chip.AddChild(row);
        return chip;
    }

    private int Affected(string style, TypeRule tr) => _osSeen.Count(x => x.Style == style && (tr.Slot == "*" || tr.Slot == x.Slot));

    private string Summary(TypeRule tr)
    {
        var defs = Affixes();
        var terms = ActiveTerms(tr);
        if (terms.Count == 0) return "Nothing chosen yet: this rule filters nothing.";
        var groups = new List<List<string>> { new() };
        for (int i = 0; i < terms.Count; i++)
        {
            if (i > 0 && terms[i].Or) groups.Add(new());
            groups[^1].Add(defs.FirstOrDefault(d => d.Id == terms[i].Id)?.Name ?? terms[i].Id);
        }
        return "Keep if it has " + string.Join("  OR  ", groups.Select(g => string.Join(" + ", g))) + ".  Otherwise Junk.";
    }

    // Searchable dropdown: a button that opens a small panel with an inline search box and a scrolling list.
    private Button SearchPick(string[] labels, int selected, Action<int> chosen, float width)
    {
        var btn = Flat("", new Vector2(width, 34));
        btn.Alignment = HorizontalAlignment.Left;
        btn.ClipText = true;
        btn.Text = labels[selected] + "";
        btn.AddThemeColorOverride("font_color", selected == 0 ? Muted : Ink);
        btn.AddThemeFontSizeOverride("font_size", 14);
        btn.Pressed += () => OpenPicker(btn, labels, selected, chosen);
        return btn;
    }

    private void OpenPicker(Control anchor, string[] labels, int selected, Action<int> chosen)
    {
        if (_dialog == null) return;
        var overlay = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        overlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        overlay.GuiInput += ev => { if (ev is InputEventMouseButton mb && mb.Pressed) overlay.QueueFree(); };
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(Math.Max(anchor.Size.X, 420), 0) };
        panel.AddThemeStyleboxOverride("panel", Box(new Color(0.05f, 0.06f, 0.08f), Gold, 0, 8, 10f));
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 6);
        var search = new LineEdit { PlaceholderText = "Type to search...", CustomMinimumSize = new Vector2(0, 30) };
        col.AddChild(search);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 240), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(list);
        col.AddChild(scroll);
        var count = Text($"{labels.Length - 1} to choose from", 12, Muted);
        col.AddChild(count);
        var buttons = new List<Button>();
        for (int i = 0; i < labels.Length; i++)
        {
            int idx = i;
            var b = new Button { Text = labels[i], Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(0, 26), FocusMode = Control.FocusModeEnum.None, ClipText = true };
            b.AddThemeStyleboxOverride("normal", Box(i == selected ? new Color(0.28f, 0.23f, 0.1f) : new Color(0f, 0f, 0f, 0f), null, 0, 5, 6f));
            b.AddThemeStyleboxOverride("hover", Box(new Color(0.18f, 0.21f, 0.27f), null, 0, 5, 6f));
            b.AddThemeStyleboxOverride("pressed", Box(new Color(0.24f, 0.28f, 0.35f), null, 0, 5, 6f));
            b.AddThemeColorOverride("font_color", i == 0 ? Muted : Ink);
            b.AddThemeFontSizeOverride("font_size", 14);
            b.Pressed += () => { overlay.QueueFree(); chosen(idx); };
            list.AddChild(b); buttons.Add(b);
        }
        search.TextChanged += q =>
        {
            int shown = 0;
            for (int i = 1; i < buttons.Count; i++)
            {
                bool vis = string.IsNullOrWhiteSpace(q) || buttons[i].Text.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase);
                buttons[i].Visible = vis; if (vis) shown++;
            }
            buttons[0].Visible = string.IsNullOrWhiteSpace(q);
            count.Text = $"{shown} to choose from";
        };
        panel.AddChild(col);
        overlay.AddChild(panel);
        _dialog.AddChild(overlay);
        var r = anchor.GetGlobalRect();
        float h = 30 + 240 + 20 + 36;
        float y = r.End.Y + 2;
        float vh = _ctx.Tree.Root.Size.Y;
        if (y + h > vh) y = Math.Max(4, r.Position.Y - h - 2);
        panel.Position = new Vector2(r.Position.X, y);
        search.GrabFocus();
    }

    private void RebuildBlocks(VBoxContainer blocks, string style, StyleRule rule)
    {
        var accent = StyleColor(style);
        foreach (var ch in blocks.GetChildren()) ch.QueueFree();
        if (rule.Rules.Count == 0) rule.Rules.Add(new TypeRule { Terms = { new Term() } });
        int n = 0;
        foreach (var tr in rule.Rules.ToArray())
        {
            n++;
            if (tr.Terms.Count == 0) tr.Terms.Add(new Term());
            var card = Card(new Color(0.14f, 0.16f, 0.2f), new Color(0.07f, 0.086f, 0.106f), 0, 0f);
            card.AddThemeStyleboxOverride("panel", Box(new Color(0.07f, 0.086f, 0.106f), accent, 4, 8, 0f));
            var block = new VBoxContainer();
            block.AddThemeConstantOverride("separation", 0);
            // header strip
            var headCard = Card(accent, new Color(0.09f, 0.11f, 0.133f), 0, 7f);
            headCard.AddThemeStyleboxOverride("panel", Box(new Color(0.09f, 0.11f, 0.133f), new Color(0.09f, 0.11f, 0.133f), 0, 0, 7f));
            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", 10);
            head.AddChild(Text($"RULE {n}", 12, accent));
            var typePick = new OptionButton { CustomMinimumSize = new Vector2(190, 28) };
            typePick.AddItem("(choose item type)"); typePick.AddItem("All item types");
            foreach (var g in GearSlots) typePick.AddItem(g);
            typePick.Selected = tr.Slot == "" ? 0 : tr.Slot == "*" ? 1 : Array.IndexOf(GearSlots, tr.Slot) + 2;
            typePick.ItemSelected += k => { tr.Slot = k == 0 ? "" : k == 1 ? "*" : GearSlots[(int)k - 2]; SaveSettings(); RebuildBlocks(blocks, style, rule); RefreshTabCaptions(); };
            head.AddChild(typePick);
            head.AddChild(Text(tr.Slot == "" ? "" : $"{Affected(style, tr)} item(s) in your bank", 12, Muted));
            head.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            var captured = tr;
            var del = Flat("Remove rule", new Vector2(100, 26), true);
            del.Pressed += () => { rule.Rules.Remove(captured); SaveSettings(); RebuildBlocks(blocks, style, rule); RefreshTabCaptions(); };
            head.AddChild(del);
            headCard.AddChild(head);
            block.AddChild(headCard);
            // body
            var body = new MarginContainer();
            body.AddThemeConstantOverride("margin_left", 10); body.AddThemeConstantOverride("margin_right", 10);
            body.AddThemeConstantOverride("margin_top", 8); body.AddThemeConstantOverride("margin_bottom", 6);
            var rows = new VBoxContainer();
            rows.AddThemeConstantOverride("separation", 5);
            body.AddChild(rows);
            block.AddChild(body);
            BuildTermRows(rows, blocks, style, rule, tr);
            // summary
            var sum = Card(null, new Color(0.05f, 0.063f, 0.078f), 0, 6f);
            sum.AddThemeStyleboxOverride("panel", Box(new Color(0.05f, 0.063f, 0.078f), new Color(0.05f, 0.063f, 0.078f), 0, 0, 6f));
            sum.AddChild(Text(Summary(tr), 12, Muted, true));
            block.AddChild(sum);
            card.AddChild(block);
            blocks.AddChild(card);
        }
    }

    private void BuildTermRows(VBoxContainer rows, VBoxContainer blocks, string style, StyleRule rule, TypeRule tr)
    {
        var defs = Affixes();
        for (int i = 0; i < tr.Terms.Count; i++)
        {
            var term = tr.Terms[i];
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", 8);
            if (i > 0) line.AddChild(Seg(new[] { "AND", "OR" }, term.Or ? 1 : 0, k => { term.Or = k == 1; SaveSettings(); RebuildBlocks(blocks, style, rule); }, null, 40));
            else { var lead = Text("has", 13, Muted); lead.CustomMinimumSize = new Vector2(80, 28); lead.VerticalAlignment = VerticalAlignment.Center; lead.HorizontalAlignment = HorizontalAlignment.Right; line.AddChild(lead); }
            var labels = new string[defs.Count + 1];
            labels[0] = "(choose an affix)";
            int sel = 0;
            for (int k = 0; k < defs.Count; k++)
            {
                labels[k + 1] = $"{defs[k].Name}  -  {defs[k].Text.Replace("{v}", "X")}";
                if (defs[k].Id == term.Id) sel = k + 1;
            }
            var pick = SearchPick(labels, sel, k => { term.Id = k == 0 ? "" : defs[k - 1].Id; SaveSettings(); RebuildBlocks(blocks, style, rule); }, 440);
            line.AddChild(pick);
            if (tr.Terms.Count > 1)
            {
                var x = Flat("x", new Vector2(28, 28), true);
                var captured = term;
                x.Pressed += () => { tr.Terms.Remove(captured); SaveSettings(); RebuildBlocks(blocks, style, rule); };
                line.AddChild(x);
            }
            rows.AddChild(line);
        }
        var add = Flat("+ Add affix", new Vector2(100, 26));
        add.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        add.Pressed += () => { tr.Terms.Add(new Term()); SaveSettings(); RebuildBlocks(blocks, style, rule); };
        var addRow = new HBoxContainer();
        addRow.AddChild(new Control { CustomMinimumSize = new Vector2(88, 0) });
        addRow.AddChild(add);
        rows.AddChild(addRow);
    }

    private Button[] _styleTabs = Array.Empty<Button>();
    private string RuleCaption(string style)
    {
        int n = _cfg.Rules[style].Rules.Count(r => ActiveTerms(r).Count > 0);
        return $"{style}   {(n == 0 ? "no rules" : n == 1 ? "1 rule" : n + " rules")}";
    }
    private void RefreshTabCaptions() { for (int i = 0; i < _styleTabs.Length && i < Styles.Length; i++) _styleTabs[i].Text = RuleCaption(Styles[i]); }

    private Control BuildStylePage(string style)
    {
        var rule = _cfg.Rules[style];
        var page = new VBoxContainer();
        page.AddThemeConstantOverride("separation", 8);
        page.AddChild(Text($"Rolled {style.ToLower()} gear of a type below must match its rule or it goes to Junk. Types with no rule are left alone.", 12, Muted, true));
        var blocks = new VBoxContainer();
        blocks.AddThemeConstantOverride("separation", 8);
        page.AddChild(blocks);
        RebuildBlocks(blocks, style, rule);
        var addType = Flat("+ Add item type rule", new Vector2(0, 32));
        addType.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        addType.Pressed += () => { rule.Rules.Add(new TypeRule { Terms = { new Term() } }); SaveSettings(); RebuildBlocks(blocks, style, rule); };
        page.AddChild(addType);
        var tierRow = new HBoxContainer();
        tierRow.AddThemeConstantOverride("separation", 10);
        tierRow.AddChild(Text("An affix counts when its tier is", 12, Muted));
        tierRow.AddChild(Seg(new[] { "Any", "T4+", "T3+", "T2+", "T1" }, 5 - Math.Clamp(rule.MinTier, 1, 5), i => { rule.MinTier = 5 - i; SaveSettings(); }, Gold, 46));
        page.AddChild(tierRow);
        return page;
    }

    private Control BuildOneStyleSection()
    {
        var card = Card(new Color(0.14f, 0.16f, 0.2f), CardBg, 0, 12f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        card.AddChild(box);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 14);
        var sw = new Button { ToggleMode = true, ButtonPressed = _cfg.Enabled, Text = _cfg.Enabled ? "ON" : "OFF", CustomMinimumSize = new Vector2(62, 30), FocusMode = Control.FocusModeEnum.None, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        sw.AddThemeStyleboxOverride("normal", Box(new Color(0.13f, 0.15f, 0.19f), new Color(0.24f, 0.27f, 0.33f), 0, 19, 6f));
        sw.AddThemeStyleboxOverride("hover", Box(new Color(0.17f, 0.19f, 0.24f), new Color(0.3f, 0.34f, 0.4f), 0, 19, 6f));
        sw.AddThemeStyleboxOverride("pressed", Box(Gold, Gold, 0, 19, 6f));
        sw.AddThemeStyleboxOverride("hover_pressed", Box(new Color(0.96f, 0.82f, 0.45f), Gold, 0, 19, 6f));
        sw.AddThemeColorOverride("font_color", new Color(0.6f, 0.63f, 0.69f));
        foreach (var c in new[] { "font_pressed_color", "font_hover_pressed_color" }) sw.AddThemeColorOverride(c, new Color(0.08f, 0.07f, 0.04f));
        sw.AddThemeFontSizeOverride("font_size", 15);
        sw.Toggled += on => { _cfg.Enabled = on; SaveSettings(); _osCache.Clear(); Preview(); };
        head.AddChild(sw);
        var titles = new VBoxContainer();
        titles.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        titles.AddChild(Text("OneStyle junk filter", 16));
        titles.AddChild(Text("Rolled gear that misses your rules moves to Junk. Uniques and locked stacks are never touched. Nothing is sold.", 12, Muted, true));
        head.AddChild(titles);
        box.AddChild(head);
        if (!_cfg.Enabled) return card;
        var pageHolder = new VBoxContainer();
        void Show(string style)
        {
            _activeStyle = style;
            foreach (var c in pageHolder.GetChildren()) c.QueueFree();
            pageHolder.AddChild(BuildStylePage(style));
        }
        var tabRow = new HBoxContainer();
        tabRow.AddThemeConstantOverride("separation", 8);
        var group = new ButtonGroup();
        _styleTabs = new Button[Styles.Length];
        for (int i = 0; i < Styles.Length; i++)
        {
            string st = Styles[i];
            var color = StyleColor(st);
            var b = new Button { Text = RuleCaption(st), ToggleMode = true, ButtonGroup = group, ButtonPressed = st == _activeStyle, CustomMinimumSize = new Vector2(0, 34), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None };
            b.AddThemeStyleboxOverride("normal", Box(new Color(0.11f, 0.13f, 0.16f), new Color(0.15f, 0.17f, 0.21f), 0, 8, 8f));
            b.AddThemeStyleboxOverride("hover", Box(new Color(0.14f, 0.16f, 0.2f), new Color(0.2f, 0.23f, 0.28f), 0, 8, 8f));
            var on = Box(new Color(0.13f, 0.15f, 0.19f), color, 0, 8, 8f);
            b.AddThemeStyleboxOverride("pressed", on); b.AddThemeStyleboxOverride("hover_pressed", on);
            b.AddThemeColorOverride("font_color", new Color(0.6f, 0.63f, 0.69f));
            b.AddThemeColorOverride("font_pressed_color", Colors.White); b.AddThemeColorOverride("font_hover_pressed_color", Colors.White);
            b.AddThemeFontSizeOverride("font_size", 14);
            b.Pressed += () => Show(st);
            _styleTabs[i] = b;
            tabRow.AddChild(b);
        }
        box.AddChild(tabRow);
        box.AddChild(pageHolder);
        Show(_activeStyle);
        return card;
    }

    private void ShowDialog(string headline, string[] tabNames, int[] tabCounts, int moves)
    {
        CloseDialog();
        _dialog = new CanvasLayer { Layer = 120 };
        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        bool os = OneStyleReady;
        var vp = _ctx.Tree.Root.Size;
        float panelH = Math.Min(os ? 760 : 480, vp.Y - 40), panelW = Math.Min(os ? 900 : 640, vp.X - 40);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(panelW, panelH) };
        panel.AddThemeStyleboxOverride("panel", Box(new Color(0.06f, 0.07f, 0.09f, 0.99f), new Color(0.43f, 0.35f, 0.16f), 0, 12, 18f));
        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 8);
        var title = new HBoxContainer();
        title.AddThemeConstantOverride("separation", 12);
        title.AddChild(Text("Bank Organizer", 22, Gold));
        title.AddChild(Text("v0.3.0", 12, new Color(0.43f, 0.46f, 0.51f)));
        col.AddChild(title);
        col.AddChild(Text(headline, 12, Muted, true));
        var inner = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        inner.AddThemeConstantOverride("separation", 10);
        // Compact one-paragraph tab summary (the 16-chip grid cost too much vertical space).
        var sumCard = Card(new Color(0.14f, 0.16f, 0.2f), new Color(0.094f, 0.11f, 0.133f), 0, 8f);
        var sumRow = new HBoxContainer();
        sumRow.AddThemeConstantOverride("separation", 12);
        var names = new List<string>();
        for (int i = 0; i < tabNames.Length; i++) if (tabNames[i] != "Junk") names.Add($"{tabNames[i]} {tabCounts[i]}");
        var sumText = Text(string.Join("   |   ", names), 12, new Color(0.72f, 0.75f, 0.8f), true);
        sumText.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        sumRow.AddChild(sumText);
        if (TabCount == Tabs.Length) sumRow.AddChild(Text($"Junk {tabCounts[^1]}", 13, new Color(0.9f, 0.55f, 0.5f)));
        sumCard.AddChild(sumRow);
        inner.AddChild(sumCard);
        if (os) inner.AddChild(BuildOneStyleSection());
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(panelW - 40, panelH - 150), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        scroll.AddChild(inner);
        col.AddChild(scroll);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        var note = Text("Item types without a rule are left alone.", 12, new Color(0.43f, 0.46f, 0.51f));
        note.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(note);
        var ok = new Button { Text = $"Apply ({moves} moves)", CustomMinimumSize = new Vector2(160, 38), FocusMode = Control.FocusModeEnum.None };
        ok.AddThemeStyleboxOverride("normal", Box(Gold, Gold, 0, 8, 8f));
        ok.AddThemeStyleboxOverride("hover", Box(new Color(0.96f, 0.82f, 0.45f), Gold, 0, 8, 8f));
        ok.AddThemeStyleboxOverride("pressed", Box(new Color(0.8f, 0.66f, 0.3f), Gold, 0, 8, 8f));
        ok.AddThemeColorOverride("font_color", new Color(0.08f, 0.07f, 0.04f)); ok.AddThemeColorOverride("font_hover_color", new Color(0.08f, 0.07f, 0.04f)); ok.AddThemeColorOverride("font_pressed_color", new Color(0.08f, 0.07f, 0.04f));
        ok.AddThemeFontSizeOverride("font_size", 14);
        var no = Flat("Close", new Vector2(90, 38));
        ok.Pressed += Apply;
        no.Pressed += CloseDialog;
        row.AddChild(ok); row.AddChild(no);
        col.AddChild(row);
        panel.AddChild(col); center.AddChild(panel); _dialog.AddChild(center);
        _ctx.Tree.Root.AddChild(_dialog);
    }

    private void CloseDialog()
    {
        if (_dialog != null && GodotObject.IsInstanceValid(_dialog)) _dialog.QueueFree();
        _dialog = null;
    }

    private void Apply()
    {
        CloseDialog();
        _osCache.Clear();
        try
        {
            if (GameAccess.IsComputingOffline || !TryGetBank(out var bank)) { _ctx.Log("Cancelled: no character or offline progress running."); return; }
            var inv = bank.Inventory;
            var tabs = ConfigureTabs(inv);
            if (tabs == null) return;
            RouteAllItems(inv, tabs);
            MoveStacks(inv, tabs);
            for (int i = 1; i < tabs.Length; i++) SortTab(inv, tabs[i], i);
            GameAccess.FindNode<BankInventoryComponentView>()?.Update();
            File.WriteAllText(Path.Combine(_ctx.Directory, "auto.on"), "Delete this file to stop auto-routing new items out of Inbox.");
            _ctx.Log("Organize finished. Auto-routing of new items is on.");
        }
        catch (Exception ex) { _ctx.Log("Organize failed: " + ex); }
    }

    private BankTabInventory[]? ConfigureTabs(BankInventoryComponent inv)
    {
        var claimed = new HashSet<BankTabInventory>();
        for (int i = 0; i < TabCount; i++)
        {
            var (name, legacy) = Tabs[i];
            var tab = inv.InventoryTabs.FirstOrDefault(t => !claimed.Contains(t) &&
                (string.Equals(t.Label, name, StringComparison.OrdinalIgnoreCase) ||
                 (legacy != null && string.Equals(t.Label, legacy, StringComparison.OrdinalIgnoreCase))));
            if (tab == null)
            {
                int before = inv.InventoryTabs.Count;
                inv.AddNewTab();
                if (inv.InventoryTabs.Count <= before) { _ctx.Log($"Max tabs reached before '{name}'. Aborting; nothing moved."); return null; }
                tab = inv.InventoryTabs[^1];
                _ctx.Log($"Created tab: {name}");
            }
            int cur = inv.InventoryTabs.IndexOf(tab);
            if (cur != i && i < inv.InventoryTabs.Count) { inv.MoveTab(cur, i); tab = inv.InventoryTabs[i]; }
            tab.Label = name;
            claimed.Add(tab);
        }
        return Enumerable.Range(0, TabCount).Select(i => inv.InventoryTabs[i]).ToArray();
    }

    // Auto-routing for new drops: AddQuantity consults DefaultItemTabs when no tag affinity matches.
    private void RouteAllItems(BankInventoryComponent inv, BankTabInventory[] tabs)
    {
        int n = 0;
        foreach (var item in inv.ItemRegistry.GetAllObjects())
        {
            int t = Classify(item);
            // Never Junk as an item's default tab: the game puts an item there when it comes back to the bank, also one the
            // player is wearing now, past Inbox and the lock check. (Junk moved by Apply gets it from MoveStackToTab anyway.)
            if (t < 0 || t == Junk) continue;
            inv.DefaultItemTabs[item] = tabs[t];
            n++;
        }
        _ctx.Log($"Routed {n} item(s) for future drops.");
    }

    // Fish & Food sub-groups, in display order; within a group, highest stack gold value (sell price x quantity) first.
    private static readonly HashSet<string> CookedFish = "Shrimp Sardine Herring Perch Trout Mackerel Pike MoonlightMinnow Salmon Lobster Glowfin SeaBream Cod SeaBass StripedMullet Lionfish GlowingJellyfish Tuna Shark GlowingSquid GiantEel MantaRay Whale Soulfin".Split(' ').ToHashSet();
    private static readonly HashSet<string> RawIngredients = "RawBeef RawChicken RawGriffinSteak RawMeat".Split(' ').ToHashSet();
    private static readonly HashSet<string> BasicIngredients = "Flour Sugar Cheese BasicDough SweetDough CakeBase SoupBase SushiBase".Split(' ').ToHashSet();

    private static int FoodGroup(Item item)
    {
        string l = item.Id.Contains(':') ? item.Id[(item.Id.IndexOf(':') + 1)..] : item.Id;
        if (l.EndsWith("Bait")) return 0;
        if (RawIngredients.Contains(l)) return 3;
        if (l.StartsWith("Raw")) return 1;
        if (CookedFish.Contains(l)) return 2;
        if (BasicIngredients.Contains(l)) return 4;
        if (item.Capabilities.Contains<FoodCapability>()) return 5;
        return 6;
    }

    private static string Local(Item item) => item.Id.Contains(':') ? item.Id[(item.Id.IndexOf(':') + 1)..] : item.Id;
    private static bool Has(string l, string suffix) => l.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);

    private static readonly string[] GearSlots = { "Weapon", "Offhand", "Helmet", "Torso", "Legs", "Boots", "Gloves", "Cape", "Ring", "Amulet" };
    private static readonly string[] SkillOrder = { "Mining", "Woodcutting", "Fishing", "Farming", "Thieving", "Hunting", "Cooking", "Smithing", "Crafting", "Fletching", "Runecrafting", "Herblore", "Firemaking", "Agility", "Astrology", "Ranching", "Beastcrafting" };
    private static readonly string[] SkillParts = { "Tool", "Gloves", "Helmet", "Torso", "Legs", "Boots", "Cape" };
    private static readonly HashSet<string> Fruit = "Banana Apple Cherry Peach Orange Mango".Split(' ').ToHashSet();
    private static readonly HashSet<string> CutGems = "Topaz Sapphire Ruby Emerald Diamond Jadestone".Split(' ').ToHashSet();
    private static readonly HashSet<string> Elemental = "AirRune WaterRune EarthRune FireRune".Split(' ').ToHashSet();
    private static readonly HashSet<string> ComboRunes = "MistRune DustRune MudRune SmokeRune SteamRune LavaRune".Split(' ').ToHashSet();

    // Sub-group inside a tab (lower = earlier). Gear/ammo then sort by game tier order, everything else by stack gold value.
    private int Group(int tab, Item item)
    {
        string l = Local(item);
        var caps = item.Capabilities;
        switch (tab)
        {
            case Melee: case Ranged: case MagicGear: case Combat: case Junk:
                if (caps.TryGet<EquipmentCapability>(out var eq))
                {
                    int k = Array.IndexOf(GearSlots, Local2(eq.Type.Id));
                    return k < 0 ? GearSlots.Length : k;
                }
                return 99;
            case Skilling:
            {
                string slot = null!;
                if (caps.TryGet<ToolbeltCapability>(out var tb) && tb != null) slot = Local2(tb.FitsInSlot.Id);
                else if (caps.TryGet<EquipmentCapability>(out var e2)) slot = "Other" + Local2(e2.Type.Id);
                if (slot == null) return 9999;
                int skill = SkillOrder.Length, part = SkillParts.Length;
                for (int s = 0; s < SkillOrder.Length; s++) if (slot.StartsWith(SkillOrder[s])) { skill = s; break; }
                string rest = skill < SkillOrder.Length ? slot[SkillOrder[skill].Length..] : slot;
                for (int p = 0; p < SkillParts.Length; p++) if (rest == SkillParts[p]) { part = p; break; }
                return skill * 10 + part;
            }
            case Ores:
                if (l == "Stone" || l == "Clay") return 0;
                if (Has(l, "Bar")) return 2;
                return 1;
            case Wood:
                if (Has(l, "TreeSeed")) return 1;
                if (Has(l, "Log")) return 0;
                return 2;
            case Food: return FoodGroup(item);
            case Craft:
                if (caps.TryGet<EquipmentCapability>(out _)) return 8;
                if (Has(l, "Arrowtips") || Has(l, "JavelinHeads") || Has(l, "CrossbowHead") || Has(l, "SpearHead")) return 1;
                if (Has(l, "Leather")) return 3;
                if (Has(l, "hide")) return 2;
                if (l.StartsWith("Uncut")) return 4;
                if (CutGems.Contains(l)) return 5;
                if (l == "MoltenGlass" || l == "GlassJar" || l == "EmptyVial" || l == "UnpoweredOrb") return 6;
                return 0;
            case Farm:
                if (caps.Contains<CompostCapability>() || Has(l, "Compost") || l == "Coalmpost") return 0;
                if (Has(l, "HerbSeed") || l.StartsWith("HerbSeedPack")) return 2;
                if (Has(l, "TreeSeed")) return 6;
                if (Has(l, "Seed")) return 4;
                if (Has(l, "Herb")) return 1;
                if (Fruit.Contains(l)) return 5;
                return 3;
            case MagicTab:
                if (Has(l, "Essence")) return 0;
                if (Elemental.Contains(l)) return 1;
                if (ComboRunes.Contains(l)) return 2;
                return 3;
            case Collect:
                if (Has(l, "Key") || l.Contains("KeyHalf")) return 0;
                return Explicit().ContainsKey(item.Id) ? 1 : 2;
            case Tools:
                if (caps.TryGet<ToolbeltCapability>(out var t2) && t2 != null)
                {
                    string sl = Local2(t2.FitsInSlot.Id);
                    if (Has(sl, "Potion")) return 0;
                    if (Has(sl, "Utility")) return 1;
                    if (Has(sl, "Catalyst")) return 2;
                }
                return 3;
            case Hunt:
                if (caps.Contains<HuntingTrapCapability>()) return 0;
                if (caps.Contains<BuryCapability>()) return 1;
                return 2;
        }
        return 0;
    }

    private static string Local2(string id) => id.Contains(':') ? id[(id.IndexOf(':') + 1)..] : id;

    // Optional: OneStyle (rare/magic gear) keeps each generated item's "item level" in its own records.
    // Read it by reflection so this mod works without OneStyle installed.
    private static System.Reflection.MethodInfo? _recordOf;
    private static System.Reflection.PropertyInfo? _ilvl, _rarity, _affixes, _tier, _affixId;
    private static bool _osLooked;
    private readonly Dictionary<string, OsInfo> _osCache = new();

    private readonly record struct OsInfo(int ILvl, int Rarity, int Quality, List<(string Id, int Tier)>? Affixes);

    private static void EnsureOs()
    {
        if (_osLooked) return;
        _osLooked = true;
        try
        {
            foreach (var alc in System.Runtime.Loader.AssemblyLoadContext.All)
                foreach (var asm in alc.Assemblies)
                    if (asm.GetName().Name == "OneStyle")
                    {
                        var t = asm.GetType("OneStyle.RareItems");
                        _recordOf = t?.GetMethod("RecordOf", new[] { typeof(Item) });
                        var rt = _recordOf?.ReturnType;
                        _ilvl = rt?.GetProperty("ILvl");
                        _rarity = rt?.GetProperty("Rarity");
                        _affixes = rt?.GetProperty("Affixes");
                        var at = asm.GetType("OneStyle.RolledAffix");
                        _tier = at?.GetProperty("Tier");
                        _affixId = at?.GetProperty("Id");
                    }
        }
        catch { }
    }

    // Every member the filter reads must be found: with one missing, the affix lists would come back empty and every
    // item with a rule would fail it. Then the filter (and the Junk tab) stays off instead.
    private bool OneStyleReady { get { EnsureOs(); return _recordOf != null && _ilvl != null && _rarity != null && _affixes != null && _tier != null && _affixId != null && File.Exists(AffixFile()); } }

    // (item level, rarity 0-4 where 4 = Unique, affix quality, affixes) of a OneStyle item; default for other items.
    private OsInfo OneStyleStats(Item it)
    {
        if (!it.Id.Contains("OsR")) return default;
        if (_osCache.TryGetValue(it.Id, out var cached)) return cached;
        OsInfo res = default;
        try
        {
            EnsureOs();
            if (_recordOf != null && _ilvl != null)
            {
                object? rec = _recordOf.Invoke(null, new object[] { it });
                if (rec != null)
                {
                    int ilvl = (int)(_ilvl.GetValue(rec) ?? 0);
                    int rarity = _rarity != null ? Convert.ToInt32(_rarity.GetValue(rec)) : 0;
                    int quality = 0;
                    // null (not an empty list) when the affixes cannot be read: OneStyleFilter then leaves the item alone
                    List<(string, int)>? afx = null;
                    if (_rarity != null && _affixes?.GetValue(rec) is System.Collections.IEnumerable list && _tier != null && _affixId != null)
                    {
                        afx = new List<(string, int)>();
                        foreach (var af in list)
                        {
                            int tier = Convert.ToInt32(_tier.GetValue(af));
                            afx.Add((_affixId.GetValue(af)?.ToString() ?? "", tier));
                            quality += Math.Max(0, 6 - tier);
                        }
                    }
                    res = new OsInfo(ilvl, rarity, quality, afx);
                }
            }
        }
        catch { }
        _osCache[it.Id] = res;
        return res;
    }

    // Gear and ammo sort strongest first: item level (or wear requirement), then the game's tier (registry) order; everything else: highest stack gold value first.
    private void SortTab(BankInventoryComponent inv, BankTabInventory tab, int idx)
    {
        if (idx == Inbox) return;
        _osCache.Clear();
        long Val(ItemStack st) => (long)st.Item.SellsFor.Quantity * st.Quantity;
        int Tier(Item it) => inv.DefaultSortOrder.TryGetValue(it, out var o) ? o : int.MaxValue;
        // Highest skill-level requirement on the item (0 = none). Covers equipment and toolbelt gear, including items created by other mods.
        int Lvl(Item it)
        {
            int rolled = OneStyleStats(it).ILvl;
            if (rolled > 0) return rolled;
            int best = 0;
            if (it.Capabilities.TryGet<EquipmentCapability>(out var e) && e?.Requirements != null)
                foreach (var c in e.Requirements.Conditions) if (c is LevelCondition lc && lc.Level > best) best = lc.Level;
            return best;
        }
        bool gear = idx == Melee || idx == Ranged || idx == MagicGear || idx == Combat || idx == Skilling || idx == Junk;
        var rule = _cfg.Enabled ? RuleForTab(idx) : null;
        tab.SortItems(Comparer<ItemStack>.Create((a, b) =>
        {
            int g = Group(idx, a.Item).CompareTo(Group(idx, b.Item));
            if (g != 0) return g;
            bool tiered = gear || (idx == Craft && a.Item.Capabilities.Contains<EquipmentCapability>());
            if (!tiered) return Val(b).CompareTo(Val(a));
            if (rule != null)
            {
                int c = RuleScore(rule, b.Item).CompareTo(RuleScore(rule, a.Item));
                if (c != 0) return c;
            }
            int l = Lvl(b.Item).CompareTo(Lvl(a.Item));
            if (l != 0) return l;
            // Same item level: better rarity, then better affix tiers, then the game's own tier.
            var sa = OneStyleStats(a.Item); var sb = OneStyleStats(b.Item);
            int r = sb.Rarity.CompareTo(sa.Rarity);
            if (r != 0) return r;
            int q = sb.Quality.CompareTo(sa.Quality);
            return q != 0 ? q : Tier(b.Item).CompareTo(Tier(a.Item));
        }));
    }

    private void MoveStacks(BankInventoryComponent inv, BankTabInventory[] tabs)
    {
        var selected = inv.SelectedTab;
        int selIdx = selected != null ? inv.InventoryTabs.IndexOf(selected) : 0;
        int moved = 0;
        try
        {
            for (int t = 0; t < inv.InventoryTabs.Count; t++)
            {
                var tab = inv.InventoryTabs[t];
                foreach (var st in tab.Stacks.ToArray())
                {
                    int target = Classify(st.Item);
                    if (target < 0 || tabs[target] == tab) continue;
                    if (target == Junk && st.IsLocked) continue;
                    int idx = IndexOf(tab, st);
                    if (idx < 0) continue;
                    inv.SelectTabAt(t);
                    inv.MoveStackToTab(idx, inv.InventoryTabs.IndexOf(tabs[target]));
                    moved++;
                }
            }
        }
        finally
        {
            if (selIdx >= 0 && selIdx < inv.InventoryTabs.Count) inv.SelectTabAt(selIdx);
        }
        _ctx.Log($"Moved {moved} stack(s).");
    }

    private static int IndexOf(BankTabInventory tab, IReadonlyItemStack stack)
    {
        var s = tab.Stacks;
        for (int i = 0; i < s.Count; i++) if (s[i] == stack) return i;
        return -1;
    }
}
