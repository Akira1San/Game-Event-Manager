using Game;
using System.IO;
using System.Text;
using System.Text.Json;

// Spell, affix and loot tables, and the combined RPG run.
partial class Program
{
    static void RunRpgDataTests()
    {
// ------------------------------------------------------------------
// Task 9 E3: spell data table + `cast`
// ------------------------------------------------------------------

var castProg = parser.Parse("when every 0 seconds\n  cast \"Fireball\"\n");
var castSpec = ActionWords.Parse(castProg.Events[0].Body[0].Words, null);
Check(castSpec.Verb == ActionVerb.Cast && castSpec.Spell == "Fireball" && castSpec.Thing == "Fireball",
    "`cast \"Fireball\"` parses to ActionVerb.Cast with its spell name");

var castAtProg = parser.Parse("when every 0 seconds\n  cast \"Heal\" at player\n");
var castAtSpec = ActionWords.Parse(castAtProg.Events[0].Body[0].Words, null);
Check(castAtSpec.Verb == ActionVerb.Cast && castAtSpec.Spell == "Heal" && castAtSpec.To == "player",
    "`cast \"Heal\" at player` carries the spell and the target");

string castWarning = "";
var bareCastProg = parser.Parse("when every 0 seconds\n  cast Fireball\n");
var bareCastSpec = ActionWords.Parse(bareCastProg.Events[0].Body[0].Words, message => castWarning = message);
Check(bareCastSpec.Verb == ActionVerb.Unknown && castWarning.Contains("quotes"),
    "`cast` without a quoted spell name explains the quotes instead of guessing a target");

Check(Array.Exists(WordRegistry.All, entry => entry.Word == "cast"),
    "the word registry lists `cast` (docs, autocomplete and typo suggestions)");

// The table: `<Spell><Field>` globals, exactly like weapon data.
var spellParser = new EventParser();
SpellData.LoadData(spellParser.Parse(@"when game starts
  set FireballMana to 10
  set FireballCooldown to 1.2
  set FireballDamage to 20
  set FireballBlast to 180
  set FireballElement to ""fire""
  set FireballBullet to ""Fireball""
  set FireballSpeed to 420
"));
Check(SpellData.TryGet(null, "fireball", out SpellStats fireball) &&
      fireball.Name == "Fireball" && fireball.Mana == 10 && Math.Abs(fireball.Cooldown - 1.2) < 1e-9 &&
      fireball.Damage == 20 && fireball.Blast == 180 && fireball.Element == "fire" &&
      fireball.Bullet == "Fireball" && fireball.Speed == 420,
    "`<Spell><Field>` globals define a spell (casing-insensitive lookup)");
Check(!SpellData.TryGet(null, "Banana", out _), "a spell nobody defined is not invented");
Check(SpellData.KnownNames(null).Contains("Fireball"), "the unknown-spell help lists what the project has");

// Cooldowns: per actor AND per spell, so two spells on one sheet are independent.
var spellTimers = new Cooldowns();
var mage = new FakeActor("Mage");
spellTimers.Start(mage, "Fireball", 1.2);
Check(!spellTimers.Ready(mage, "Fireball") &&
      Math.Abs(spellTimers.Remaining(mage, "Fireball") - 1.2) < 1e-9,
    "a started cooldown is live and reports the seconds left");
Check(spellTimers.Ready(mage, "Heal"), "another spell on the same actor is still ready");
spellTimers.Tick(1.3);
Check(spellTimers.Ready(mage, "Fireball") && spellTimers.Completion(mage, "Fireball") == 1,
    "the cooldown expires on its own, counting one completion");
spellTimers.Start(mage, "Fireball", 1.2);
spellTimers.Clear(mage);
Check(spellTimers.Ready(mage, "Fireball") && spellTimers.Completion(mage, "Fireball") == 0,
    "a destroyed actor's cooldowns are cleared, completions and all");

// `my <Spell>Cooldown` is a computed readout (like `my Ammo`), never a stored live timer.
var spellWorld = new FakeWorld();
var spellMage = new FakeActor("Mage");
spellWorld.AddActor(spellMage);
var spellEngine = FreshEngine(spellWorld);
spellEngine.AddSheet(spellMage, spellParser.Parse("when game starts\n  set Mana to 30\n"));
spellEngine.Tick(0);
spellEngine.Cooldowns.Start(spellMage, "Fireball", 1.2);
var spellContext = new EventContext { Runtime = spellEngine, Variables = spellEngine.Variables, Me = spellMage };
Check(Math.Abs(spellContext.ReadMy("FireballCooldown").AsNumber() - 1.2) < 1e-9 &&
      Math.Abs(spellEngine.Cooldowns.Remaining(spellMage, "Fireball") - 1.2) < 1e-9,
    "`my FireballCooldown` reads the exact countdown (Task 37 F7 follow-up)");
Check(!spellEngine.Variables.HasLocal(spellMage, "FireballCooldown"),
    "the cooldown readout is computed, not a mirrored variable");

// The shipped data file defines the two spells the task names.
var spellDataEvents = spellParser.Parse(File.ReadAllText("Source/Game/GameFiles/SpellData.events"));
Check(spellDataEvents.Events.Count == 1, "SpellData.events parses (one `when game starts` block)");
SpellData.LoadData(spellDataEvents);
SpellData.TryGet(null, "Fireball", out SpellStats fileFireball);
SpellData.TryGet(null, "Heal", out SpellStats fileHeal);
Check(fileFireball != null && fileFireball.Mana == 10 && Math.Abs(fileFireball.Cooldown - 1.2) < 1e-9 &&
      fileFireball.Bullet == "Fireball" && fileFireball.Element == "fire",
    "the shipped SpellData.events defines Fireball's mana, cooldown and element");
Check(fileHeal != null && fileHeal.Bullet == "" && fileHeal.Mana == 15,
    "Heal is a no-projectile spell (the message branch)");

// ------------------------------------------------------------------
// Task 9 E7: item rarity + affix generator
// ------------------------------------------------------------------

var rareSpawnProg = parser.Parse("when me appears\n  spawn Ring at me rarity \"Rare\" level 12\n");
var rareSpawnSpec = ActionWords.Parse(rareSpawnProg.Events[0].Body[0].Words, null);
Check(rareSpawnSpec.Verb == ActionVerb.Spawn && rareSpawnSpec.Thing == "Ring" &&
      rareSpawnSpec.To == "me" && rareSpawnSpec.HasRarity && rareSpawnSpec.Rarity == "Rare" &&
      rareSpawnSpec.HasItemLevel && Math.Abs(rareSpawnSpec.ItemLevel - 12) < 1e-9,
    "`spawn Ring at me rarity \"Rare\" level 12` parses the item qualifiers");

var plainSpawnProg = parser.Parse("when me appears\n  spawn Sword at me\n");
var plainSpawnSpec = ActionWords.Parse(plainSpawnProg.Events[0].Body[0].Words, null);
Check(plainSpawnSpec.Verb == ActionVerb.Spawn && !plainSpawnSpec.HasRarity && !plainSpawnSpec.HasItemLevel,
    "a plain `spawn` rolls nothing, so every existing item sheet is untouched");

var bothSpawnProg = parser.Parse("when me appears\n  spawn Ring at me offset 20 rarity \"Magic\"\n");
var bothSpawnSpec = ActionWords.Parse(bothSpawnProg.Events[0].Body[0].Words, null);
Check(bothSpawnSpec.HasSpawnOffset && Math.Abs(bothSpawnSpec.SpawnOffset - 20) < 1e-9 &&
      bothSpawnSpec.HasRarity && bothSpawnSpec.Rarity == "Magic",
    "`offset` and `rarity` may appear together, in either order");

// Base + affix data and the generator's pure math.
var itemParser = new EventParser();
ItemData.LoadData(itemParser.Parse(@"when game starts
  set RingSlot to ""ring""
  set RingArmor to 3
"));
Check(ItemData.TryGet(null, "ring", out ItemBase testRing) && testRing.Slot == "ring" && testRing.Armor == 3,
    "`<Base><Field>` globals define an item base");

AffixData.LoadData(itemParser.Parse(@"when game starts
  set RareMinAffixes to 1
  set RareMaxAffixes to 3
  set FieryStat to ""FireResist""
  set FieryMin to 5
  set FieryMax to 15
  set FieryItemLevel to 1
  set FieryWord to ""Fiery""
  set FoxyStat to ""Dexterity""
  set FoxyMin to 6
  set FoxyMax to 14
  set FoxyItemLevel to 10
  set FoxyWord to ""Fox""
  set FoxySuffix to true
"));
var testRarity = AffixData.RarityFor(null, "rare");
Check(testRarity != null && testRarity.MinAffixes == 1 && testRarity.MaxAffixes == 3,
    "a rarity row sets its affix count range");
Check(AffixData.RarityFor(null, "Common") != null && AffixData.RarityFor(null, "Rare").MaxAffixes == 3,
    "built-in rarity counts survive when the data file has no row for them");
Check(AffixData.RarityFor(null, "Legendary") == null, "an unknown rarity is reported, not invented");
Check(ItemGenerator.AffixCount(testRarity, 5, 0.0) == 1 &&
      ItemGenerator.AffixCount(testRarity, 5, 0.999) == 3,
    "the affix count spans the rarity's range");
Check(ItemGenerator.AffixCount(testRarity, 1, 0.9) == 1,
    "the count is clamped to the eligible pool (a small pool never over-rolls)");
var fieryDef = AffixData.DefOf(null, "Fiery");
Check(fieryDef != null && fieryDef.Stat == "FireResist" && fieryDef.Min == 5 && fieryDef.Max == 15,
    "an affix row reads its stat and roll range");
Check(ItemGenerator.RollValue(fieryDef, 1, 0) == 5 && ItemGenerator.RollValue(fieryDef, 1, 1) == 15,
    "an affix rolls inside its min..max range");
Check(ItemGenerator.RollValue(fieryDef, 11, 0) > ItemGenerator.RollValue(fieryDef, 1, 0),
    "higher item levels roll stronger affix values");
Check(ItemGenerator.ComposeName(new ItemBase { Name = "Ring" }, new List<AffixDef>
      {
          new AffixDef { Name = "Fiery", Word = "Fiery" },
          new AffixDef { Name = "Fox", Word = "Fox", Suffix = true },
      }) == "Fiery Ring of the Fox",
    "the item's display name puts prefixes before and suffixes after the base");
Check(ItemGenerator.Roll(null, "Banana", "Rare", 1) == null, "a base nobody defined rolls nothing");

// The shipped tables, and a real roll through them.
var itemDataEvents = itemParser.Parse(File.ReadAllText("Source/Game/GameFiles/ItemData.events"));
var affixDataEvents = itemParser.Parse(File.ReadAllText("Source/Game/GameFiles/AffixData.events"));
Check(itemDataEvents.Events.Count == 1, "ItemData.events parses");
Check(affixDataEvents.Events.Count == 1, "AffixData.events parses");
ItemData.LoadData(itemDataEvents);
AffixData.LoadData(affixDataEvents);
Check(ItemData.TryGet(null, "Sword", out ItemBase dataSword) && dataSword.Damage == 12 && dataSword.Slot == "weapon",
    "the shipped ItemData.events defines the Sword's base damage");
Check(AffixData.All(null).Count == 20,
    "the shipped AffixData.events defines twenty affixes (eleven, the F12 depth rows and the runeword)");
Check(AffixData.RarityFor(null, "Rare").MaxAffixes == 3 && AffixData.RarityFor(null, "Common").MaxAffixes == 0,
    "the shipped rarities read Common 0 / Rare 1-3");

// ------------------------------------------------------------------
// Task 9 F6: weighted loot tables, and the level a drop rolls at
// ------------------------------------------------------------------

var lootSpawnProg = parser.Parse("when me appears\n  spawn item from \"Loot\" at me\n");
var lootSpawnSpec = ActionWords.Parse(lootSpawnProg.Events[0].Body[0].Words, null);
Check(lootSpawnSpec.Verb == ActionVerb.SpawnItem && lootSpawnSpec.Thing == "Loot" &&
      lootSpawnSpec.To == "me",
    "`spawn item from \"Loot\" at me` parses the table and the spot");

var lootRollProg = parser.Parse("when me appears\n  roll \"Rare\" from \"BossLoot\"\n");
var lootRollSpec = ActionWords.Parse(lootRollProg.Events[0].Body[0].Words, null);
Check(lootRollSpec.Verb == ActionVerb.RollLoot && lootRollSpec.Rarity == "Rare" &&
      lootRollSpec.HasRarity && lootRollSpec.Thing == "BossLoot",
    "`roll \"Rare\" from \"BossLoot\"` parses the rarity and the table");

var lootDataEvents = itemParser.Parse(File.ReadAllText("Source/Game/GameFiles/Loot.events"));
Loot.LoadData(lootDataEvents);
Check(lootDataEvents.Events.Count == 1, "Loot.events parses");
CheckStrings("BossLoot, Loot", string.Join(", ", Loot.TableNames()),
    "the shipped Loot.events defines both tables");
var lootEntries = Loot.Entries(null, "Loot");
Check(lootEntries.Count == 3, $"the Loot table has three rows (got {lootEntries.Count})");
double lootWeight = 0;
foreach (LootEntry shippedLootEntry in lootEntries)
    lootWeight += shippedLootEntry.Weight;
Check(Math.Abs(lootWeight - 100) < 1e-9, $"the Loot table's weights add up (got {lootWeight})");
Check(lootEntries[0].Base == "Ring" && lootEntries[0].Rarity == "Magic",
    "a row reads its base and rarity from the shipped file");
Check(Loot.Pick(lootEntries, 0) == lootEntries[0] && Loot.Pick(lootEntries, 0.99) == lootEntries[2],
    "a weighted pick walks the rows in file order");
Check(Loot.Pick(lootEntries, 0.6) == lootEntries[1],
    "the middle of the weights lands on the second row");
Check(Loot.Pick(new List<LootEntry> { new LootEntry { Weight = 0 } }, 0.5) == null,
    "a table with no weight in it picks nothing");

Check(Loot.TryRoll(null, "Nope", "", 1, out _, out _) == LootOutcome.UnknownTable,
    "an unknown table is reported, not invented");
Check(Loot.TryRoll(null, "Loot", "Legendary", 1, out _, out _) == LootOutcome.UnknownRarity,
    "an unknown rarity is reported");
Check(Loot.TryRoll(null, "Loot", "Rare", 12, out LootEntry pickedEntry, out ItemRoll tableRoll) == LootOutcome.Rolled &&
      pickedEntry != null && tableRoll != null && tableRoll.Base == pickedEntry.Base,
    "a table roll spawns the winning row's own base");

// The item level a drop rolls at: the dropper's `my Level`, then the ItemLevel global, then 1.
var lootLevelVariables = new EventVariables();
var lootDropper = new FakeActor("Zombie");
lootLevelVariables.SetLocal(lootDropper, "Level", Game.ValueBox.OfNumber(12));
Check(Math.Abs(Loot.LevelFor(lootLevelVariables, lootDropper) - 12) < 1e-9,
    "a drop reads the enemy's own `my Level`");
Check(Math.Abs(Loot.LevelFor(lootLevelVariables, new FakeActor("NoLevel")) - 1) < 1e-9,
    "a sheet with no level drops level-1 loot");
lootLevelVariables.SetGlobal("ItemLevel", Game.ValueBox.OfNumber(7));
Check(Math.Abs(Loot.LevelFor(lootLevelVariables, new FakeActor("NoLevel")) - 7) < 1e-9,
    "...unless the ItemLevel global says otherwise");

// The level gate: a level-1 drop never rolls a level-10 affix, a level-12 drop can.
Rng.Seed(5);
bool lowDropFoxy = false;
bool lowDropWrongLevel = false;
for (int i = 0; i < 200; i++)
{
    if (Loot.TryRoll(null, "BossLoot", "", 1, out _, out ItemRoll lowDrop) != LootOutcome.Rolled)
        continue;
    if (lowDrop.ItemLevel != 1)
        lowDropWrongLevel = true;
    if (lowDrop.AffixNames.Contains("Foxy"))
        lowDropFoxy = true;
}
Check(!lowDropFoxy, "a level-1 drop never rolls a level-10 affix");
Check(!lowDropWrongLevel, "a level-1 drop is rolled at item level 1");

Rng.Seed(9);
bool highDropFoxy = false;
bool highDropWrongLevel = false;
int highDropCount = 0;
for (int i = 0; i < 200; i++)
{
    if (Loot.TryRoll(null, "BossLoot", "", 12, out _, out ItemRoll highDrop) != LootOutcome.Rolled)
        continue;
    highDropCount++;
    if (highDrop.ItemLevel != 12)
        highDropWrongLevel = true;
    if (highDrop.AffixNames.Contains("Foxy"))
        highDropFoxy = true;
}
Check(highDropCount == 200 && !highDropWrongLevel, "a level-12 drop is rolled at item level 12");
Check(highDropFoxy, "the level-10 affix does appear in level-12 drops");

// `enemy type` now carries a Level, so a death can pass its own level.
EnemyTypes.LoadData(itemParser.Parse(File.ReadAllText("Source/Game/GameFiles/EnemyTypes.events")));
var levelRuntime = FreshEngine(new FakeWorld());
var levelZombie = new FakeActor("Zombie");
levelRuntime.AddSheet(levelZombie, arcadeEnemyProgram);
levelRuntime.Tick(0);
Check(Math.Abs(levelRuntime.Variables.GetLocal(levelZombie, "Level").AsNumber() - 1) < 1e-9,
    "`enemy type` writes the type's Level as `my Level`");
EnemyTypes.LoadData(null);

Rng.Seed(7);
ItemRoll rareRoll = ItemGenerator.Roll(null, "Ring", "Rare", 12);
Check(rareRoll != null && rareRoll.AffixNames.Count >= 1 && rareRoll.AffixNames.Count <= 3,
    "a rare ring rolls 1-3 affixes");
Check(rareRoll.Stats.Count == rareRoll.AffixNames.Count, "a ring with no base stats grants exactly its affixes");
CheckStrings("Rare", rareRoll.Rarity, "the roll records its rarity");
Check(rareRoll.DisplayName.Contains("Ring"), "the rolled item carries a display name");
bool duplicateStat = false;
for (int i = 0; i < rareRoll.Stats.Count; i++)
    for (int j = i + 1; j < rareRoll.Stats.Count; j++)
        if (rareRoll.Stats[i].Stat == rareRoll.Stats[j].Stat)
            duplicateStat = true;
Check(!duplicateStat, "the same stat never rolls twice on one item");

Check(ItemGenerator.Roll(null, "Ring", "Common", 5).AffixNames.Count == 0,
    "a common item rolls no affixes");

Rng.Seed(42);
ItemRoll repeatedA = ItemGenerator.Roll(null, "Ring", "Rare", 12);
Rng.Seed(42);
ItemRoll repeatedB = ItemGenerator.Roll(null, "Ring", "Rare", 12);
CheckStrings(string.Join(",", repeatedA.AffixNames), string.Join(",", repeatedB.AffixNames),
    "a seeded roll replays the exact same affixes");
Check(repeatedA.Stats.Count == repeatedB.Stats.Count, "...and the same stat count");

// Item-level gating: a level-1 roll never includes a level-10 affix.
Rng.Seed(3);
bool gatedAffixLeaked = false;
for (int i = 0; i < 50; i++)
{
    ItemRoll lowRoll = ItemGenerator.Roll(null, "Ring", "Rare", 1);
    foreach (string affixName in lowRoll.AffixNames)
        if (AffixData.DefOf(null, affixName).ItemLevel > 1)
            gatedAffixLeaked = true;
}
Check(!gatedAffixLeaked, "an affix above the item level never rolls");

Rng.Seed(11);
bool sawLateAffix = false;
for (int i = 0; i < 200; i++)
{
    ItemRoll highRoll = ItemGenerator.Roll(null, "Ring", "Rare", 12);
    if (highRoll.AffixNames.Contains("Foxy"))
        sawLateAffix = true;
}
Check(sawLateAffix, "the level-10 affix does roll at item level 12");

// Applying a roll: exactly the rolled numbers go on, and come back off.
var affixStore = new ItemAffixes();
var wearerVariables = new EventVariables();
var wearer = new FakeActor("Player");
var rolledRing = new FakeActor("Ring");
var manualRoll = new ItemRoll { Base = "Ring", Rarity = "Rare", DisplayName = "Fiery Ring" };
manualRoll.Stats.Add(new ItemStat("FireResist", 12));
manualRoll.Stats.Add(new ItemStat("damage", 3));
affixStore.Stamp(rolledRing, manualRoll);
Check(affixStore.HasRoll(rolledRing), "a stamped item remembers its roll");
Check(affixStore.Apply(wearerVariables, wearer, "Ring", rolledRing), "equipping a rolled item applies it");
Check(wearerVariables.GetLocal(wearer, "FireResist").AsNumber() == 12 &&
      wearerVariables.GetLocal(wearer, "damage").AsNumber() == 3,
    "the wearer gains exactly the rolled stats");
Check(affixStore.Remove(wearerVariables, wearer, "Ring"), "unequipping removes the roll");
Check(wearerVariables.GetLocal(wearer, "FireResist").AsNumber() == 0 &&
      wearerVariables.GetLocal(wearer, "damage").AsNumber() == 0,
    "the wearer's stats go back to exactly what they were");
Check(!affixStore.Apply(wearerVariables, wearer, "Sword", new FakeActor("Sword")),
    "a hand-authored item with no roll applies nothing (its own sheet does the work)");

// The bag keeps which actor was picked up, so `equip Ring` applies THAT ring's affixes.
var ringBagWorld = new FakeWorld();
var ringBagPlayer = new FakeActor("Player");
ringBagWorld.AddActor(ringBagPlayer);
var ringBagEngine = FreshEngine(ringBagWorld);
var droppedRing = new FakeActor("Ring");
ringBagEngine.Affixes.Stamp(droppedRing, manualRoll);
ringBagEngine.BagAdd(ringBagPlayer, "Ring", droppedRing);
Check(ringBagEngine.BagCount(ringBagPlayer, "Ring") == 1 && ringBagEngine.BagHas(ringBagPlayer, "Ring"),
    "`add Ring to my bag` still counts by name (`my bag` reads `Ring`)");
Check(ringBagEngine.TakeBagItem(ringBagPlayer, "Ring", out object takenRing) && ReferenceEquals(takenRing, droppedRing),
    "the bag reports which ring was carried out");
Check(ringBagEngine.BagCount(ringBagPlayer, "Ring") == 0, "taking an item decrements the count");
ringBagEngine.BagAdd(ringBagPlayer, "Ring", droppedRing);
ringBagEngine.TakeBagItem(ringBagPlayer, "Ring", out object wornRing);
ringBagEngine.EquipItem(ringBagPlayer, "Ring", wornRing);
Check(ringBagEngine.Variables.GetLocal(ringBagPlayer, "FireResist").AsNumber() == 12,
    "`equip` applies the rolled ring's stats to the wearer");
Check(ringBagEngine.IsEquipped(ringBagPlayer, "Ring"), "the wearer still records the item as worn");
ringBagEngine.UnequipItem(ringBagPlayer, "Ring");
Check(ringBagEngine.Variables.GetLocal(ringBagPlayer, "FireResist").AsNumber() == 0,
    "unequipping takes back exactly the rolled stats");

// ---- Task 9 F1: applied stats are keyed by the item instance, not by (wearer, name) ----
// Two rings are both called "Ring"; they must stack and unstack independently.
var twoRingStore = new ItemAffixes();
var twoRingVariables = new EventVariables();
var twoRingWearer = new FakeActor("Player");
var firstRing = new FakeActor("Ring");
var secondRing = new FakeActor("Ring");
var firstRoll = new ItemRoll { Base = "Ring", Rarity = "Rare", DisplayName = "Fiery Ring" };
firstRoll.Stats.Add(new ItemStat("FireResist", 10));
var secondRoll = new ItemRoll { Base = "Ring", Rarity = "Rare", DisplayName = "Strong Ring" };
secondRoll.Stats.Add(new ItemStat("FireResist", 25));
secondRoll.Stats.Add(new ItemStat("Strength", 4));
twoRingStore.Stamp(firstRing, firstRoll);
twoRingStore.Stamp(secondRing, secondRoll);
Check(twoRingStore.Apply(twoRingVariables, twoRingWearer, "Ring", firstRing),
    "the first of two same-named rings applies");
Check(twoRingStore.Apply(twoRingVariables, twoRingWearer, "Ring", secondRing),
    "the second ring applies instead of overwriting the first's record");
Check(twoRingVariables.GetLocal(twoRingWearer, "FireResist").AsNumber() == 35 &&
      twoRingVariables.GetLocal(twoRingWearer, "Strength").AsNumber() == 4,
    "two same-named rings stack (10 + 25 fire resist, +4 strength)");
Check(twoRingStore.Apply(twoRingVariables, twoRingWearer, "Ring", firstRing) &&
      twoRingVariables.GetLocal(twoRingWearer, "FireResist").AsNumber() == 35,
    "re-equipping the same instance is idempotent, not a second stack");
Check(twoRingStore.Remove(twoRingVariables, twoRingWearer, "Ring") &&
      twoRingVariables.GetLocal(twoRingWearer, "FireResist").AsNumber() == 25 &&
      twoRingVariables.GetLocal(twoRingWearer, "Strength").AsNumber() == 4,
    "unequipping one ring takes back only that ring's stats");
Check(twoRingStore.Remove(twoRingVariables, twoRingWearer, "Ring") &&
      twoRingVariables.GetLocal(twoRingWearer, "FireResist").AsNumber() == 0 &&
      twoRingVariables.GetLocal(twoRingWearer, "Strength").AsNumber() == 0,
    "unequipping the second ring returns the wearer to baseline");
Check(!twoRingStore.Remove(twoRingVariables, twoRingWearer, "Ring"),
    "unequipping a ring that is not worn removes nothing");

// The same two rings through the real path: bag -> equip -> unequip.
var twoRingWorld = new FakeWorld();
var twoRingPlayer = new FakeActor("Player");
var bagRingA = new FakeActor("Ring");
var bagRingB = new FakeActor("Ring");
twoRingWorld.AddActor(twoRingPlayer);
var twoRingEngine = FreshEngine(twoRingWorld);
twoRingEngine.Affixes.Stamp(bagRingA, firstRoll);
twoRingEngine.Affixes.Stamp(bagRingB, secondRoll);
twoRingEngine.BagAdd(twoRingPlayer, "Ring", bagRingA);
twoRingEngine.BagAdd(twoRingPlayer, "Ring", bagRingB);
twoRingEngine.TakeBagItem(twoRingPlayer, "Ring", out object equippedA);
twoRingEngine.EquipItem(twoRingPlayer, "Ring", equippedA);
twoRingEngine.TakeBagItem(twoRingPlayer, "Ring", out object equippedB);
twoRingEngine.EquipItem(twoRingPlayer, "Ring", equippedB);
Check(twoRingEngine.Variables.GetLocal(twoRingPlayer, "FireResist").AsNumber() == 35,
    "two same-named rings from the bag both count while worn");
twoRingEngine.UnequipItem(twoRingPlayer, "Ring");
twoRingEngine.UnequipItem(twoRingPlayer, "Ring");
Check(twoRingEngine.Variables.GetLocal(twoRingPlayer, "FireResist").AsNumber() == 0 &&
      twoRingEngine.Variables.GetLocal(twoRingPlayer, "Strength").AsNumber() == 0,
    "unequipping them in turn leaves no stats behind");

// A worn item that is destroyed hands its stats back (destroy on a ring, or a scene unload).
var brokenRingStore = new ItemAffixes();
var brokenRingVariables = new EventVariables();
var brokenRingWearer = new FakeActor("Player");
var brokenRing = new FakeActor("Ring");
var brokenRoll = new ItemRoll { Base = "Ring", Rarity = "Magic" };
brokenRoll.Stats.Add(new ItemStat("MaxMana", 15));
brokenRingStore.Stamp(brokenRing, brokenRoll);
brokenRingStore.Apply(brokenRingVariables, brokenRingWearer, "Ring", brokenRing);
Check(ReferenceEquals(brokenRingStore.WearerOf(brokenRing), brokenRingWearer) &&
      brokenRingVariables.GetLocal(brokenRingWearer, "MaxMana").AsNumber() == 15,
    "a worn instance reports its wearer");
brokenRingStore.Forget(brokenRingVariables, brokenRing);
Check(brokenRingVariables.GetLocal(brokenRingWearer, "MaxMana").AsNumber() == 0,
    "destroying a worn item takes its stats back off the wearer");
Check(!brokenRingStore.HasRoll(brokenRing),
    "a destroyed item also forgets its roll");

// ---- Task 37 F8: the cast decision is one rule, the bridge only executes it ----
// `SpellCasting.Decide` answers unknown / cooling / short mana / cast, and a cast has already spent
// the mana and started the spell's timer before it returns, so the two silent refusals are unit
// tests rather than a doc paragraph.
var castEngine = FreshEngine(new FakeWorld());
var castMage = new FakeActor("Mage");
HealthManager.Set(castEngine.Variables, castMage, "Mana", 30);
CastDecision castFirst = SpellCasting.Decide(castEngine.Variables, castEngine.Cooldowns, castMage, "Fireball");
Check(castFirst.Cast && castFirst.Spell != null && castFirst.Spell.Name == "Fireball",
    "a known, ready, affordable spell decides to cast");
Check(Math.Abs(HealthManager.Read(castEngine.Variables, castMage, "Mana") - 20) < 1e-9,
    "the decision spends the mana exactly once (30 -> 20)");
Check(!castEngine.Cooldowns.Ready(castMage, "Fireball"),
    "...and starts the spell's own timer in the shared table");

CastDecision castCooling = SpellCasting.Decide(castEngine.Variables, castEngine.Cooldowns, castMage, "Fireball");
Check(castCooling.Outcome == CastOutcome.CoolingDown && castCooling.Spell != null && !castCooling.Cast,
    "a spell whose timer is live is a cooldown refusal");
Check(Math.Abs(HealthManager.Read(castEngine.Variables, castMage, "Mana") - 20) < 1e-9 &&
      castEngine.Cooldowns.Remaining(castMage, "Fireball") > 0,
    "the cooldown refusal spends no mana and leaves the timer running");

castEngine.Cooldowns.Forget(castMage, "Fireball");
Check(SpellCasting.Decide(castEngine.Variables, castEngine.Cooldowns, castMage, "Fireball").Cast &&
      Math.Abs(HealthManager.Read(castEngine.Variables, castMage, "Mana") - 10) < 1e-9,
    "once the timer is ready the next cast goes through and spends again (20 -> 10)");

castEngine.Cooldowns.Forget(castMage, "Fireball");
HealthManager.Set(castEngine.Variables, castMage, "Mana", 3);
CastDecision castBroke = SpellCasting.Decide(castEngine.Variables, castEngine.Cooldowns, castMage, "Fireball");
Check(castBroke.Outcome == CastOutcome.NoMana && castBroke.Spell != null,
    "a purse too small for the cost is a mana refusal");
Check(Math.Abs(HealthManager.Read(castEngine.Variables, castMage, "Mana") - 3) < 1e-9 &&
      castEngine.Cooldowns.Ready(castMage, "Fireball"),
    "the mana refusal spends nothing and starts no timer");

var castCommoner = new FakeActor("Commoner");
Check(SpellCasting.Decide(castEngine.Variables, castEngine.Cooldowns, castCommoner, "Fireball").Outcome ==
      CastOutcome.NoMana && !castEngine.Variables.HasLocal(castCommoner, "Mana"),
    "an actor with no `my Mana` has no purse, so the cast is refused");

CastDecision castUnknown = SpellCasting.Decide(castEngine.Variables, castEngine.Cooldowns, castMage, "Teleport");
Check(castUnknown.Outcome == CastOutcome.UnknownSpell && castUnknown.Spell == null,
    "an undefined spell is UnknownSpell, so the bridge still warns instead of flashing");

// ---- Task 37 F9: one item per slot, from `ItemData.Slot` ----
// The rule is data, not a new word: `ItemData.events` says a ring's slot is `ring`, and that
// becomes the wearer's `my RingSlot`. A second ring swaps the first — its stats come back exactly,
// it returns to the bag and its `gets unequipped` runs — instead of stacking.
ItemData.LoadData(itemParser.Parse(File.ReadAllText("Source/Game/GameFiles/ItemData.events")));
Check(EquipSlots.VariableForSlot("ring") == "RingSlot" &&
      EquipSlots.VariableForSlot("weapon") == "WeaponSlot" &&
      EquipSlots.VariableForSlot("off hand") == "OffHandSlot" &&
      EquipSlots.VariableForSlot("RingSlot") == "RingSlot",
    "a base's Slot becomes the wearer variable (`ring` -> `my RingSlot`, `off hand` -> `OffHandSlot`)");
Check(EquipSlots.VariableForSlot("") == "" && EquipSlots.VariableForSlot("  ") == "",
    "an empty slot name asks for no variable");

var slotWorld = new FakeWorld();
var slotEngine = FreshEngine(slotWorld);
var slotPlayer = new FakeActor("Player");
slotWorld.AddActor(slotPlayer);
var slotRingA = new FakeActor("Ring");
var slotRingB = new FakeActor("Ring");
CheckStrings("RingSlot", slotEngine.SlotOf("Ring"), "`equip Ring` finds the ring slot in the data");
Check(slotEngine.SlotOf("Potion") == "",
    "an item with no base has no slot (hand-authored items are unchanged)");

var slotRollA = new ItemRoll { Base = "Ring", Rarity = "Magic", DisplayName = "Fiery Ring" };
slotRollA.Stats.Add(new ItemStat("FireResist", 10));
var slotRollB = new ItemRoll { Base = "Ring", Rarity = "Rare", DisplayName = "Strong Ring" };
slotRollB.Stats.Add(new ItemStat("FireResist", 25));
slotEngine.Affixes.Stamp(slotRingA, slotRollA);
slotEngine.Affixes.Stamp(slotRingB, slotRollB);

var slotProgram = parser.Parse(@"when me overlaps Bomb
  equip Ring");
var slotSheet = slotEngine.AddSheet(slotPlayer, slotProgram);
// the ring's own sheet hears `gets unequipped` with the wearer as `me`
var slotRingEvents = parser.Parse(@"when me gets unequipped
  set Displaced to 1");
slotEngine.AddSheet(slotRingA, slotRingEvents, "Ring");

slotEngine.BagAdd(slotPlayer, "Ring", slotRingA);
slotEngine.BagAdd(slotPlayer, "Ring", slotRingB);
slotEngine.PushContact(TriggerKind.Overlaps, slotSheet.Actor, bomb);
slotEngine.Tick(0);
CheckStrings("Ring", slotEngine.Variables.GetLocal(slotPlayer, "RingSlot").AsText(),
    "`equip Ring` writes the base's slot as `my RingSlot`");
Check(Math.Abs(slotEngine.Variables.GetLocal(slotPlayer, "FireResist").AsNumber() - 10) < 1e-9,
    "...and the first ring's roll is on the wearer");
Check(ReferenceEquals(slotEngine.Affixes.WornActor(slotPlayer, "Ring"), slotRingA),
    "the worn ring is the instance that was carried out of the bag");

slotEngine.PushContact(TriggerKind.Overlaps, slotSheet.Actor, bomb);
slotEngine.Tick(1);
Check(Math.Abs(slotEngine.Variables.GetLocal(slotPlayer, "FireResist").AsNumber() - 25) < 1e-9,
    "a second ring swaps the first instead of stacking (10 -> 25)");
Check(slotEngine.Variables.GetGlobal("Displaced").AsNumber() == 1,
    "the swapped-out ring's `gets unequipped` runs");
Check(slotEngine.BagCount(slotPlayer, "Ring") == 1 &&
      slotEngine.TakeBagItem(slotPlayer, "Ring", out object slotReturnedRing) &&
      ReferenceEquals(slotReturnedRing, slotRingA),
    "the swapped-out ring goes back to the bag with the actor that carried its roll");
slotEngine.BagAdd(slotPlayer, "Ring", slotRingA);

slotEngine.BagAdd(slotPlayer, "Sword");
string slotSwordDisplaced = slotEngine.EquipFromBag(slotPlayer, "Sword");
Check(slotSwordDisplaced == "" && slotEngine.Variables.GetLocal(slotPlayer, "WeaponSlot").AsText() == "Sword",
    "a sword fills `my WeaponSlot` without displacing anything");
Check(slotEngine.Variables.GetLocal(slotPlayer, "RingSlot").AsText() == "Ring" &&
      Math.Abs(slotEngine.Variables.GetLocal(slotPlayer, "FireResist").AsNumber() - 25) < 1e-9,
    "...and the ring in the ring slot is untouched (a sword cannot take it)");

slotEngine.UnequipItem(slotPlayer, "Ring");
Check(slotEngine.Variables.GetLocal(slotPlayer, "RingSlot").AsText() == "",
    "unequipping a ring empties `my RingSlot`");
Check(slotEngine.Variables.GetLocal(slotPlayer, "WeaponSlot").AsText() == "Sword",
    "...and leaves the other slots alone");

// ---- Task 37 F11: carried items are distinguishable, and `equip` can pick one ----
// `my bag` keeps the stack name (`Ring x2`); `my bag items` names each carried instance the way a
// player would (`Fiery Ring`), and `equip Ring 2` wears the second one.
var bagPickEquipSpec = parser.Parse("when me appears\n  equip Ring 2\n");
var bagPickEquipNode = (EquipNode)bagPickEquipSpec.Events[0].Body[0].Statement!;
Check(bagPickEquipNode.Thing == "Ring" && bagPickEquipNode.Index == 1,
    "`equip Ring 2` parses the count as a 0-based index (1)");
Check(((EquipNode)parser.Parse("when me appears\n  equip Sword\n").Events[0].Body[0].Statement!).Index == 0,
    "`equip Sword` still wears the first carried one");
ExpectParseError("when me appears\n  equip Ring 0\n", "from 1",
    "`equip Ring 0` is a friendly error, not a silent first item");

var bagPickWorld = new FakeWorld();
var bagPickEngine = FreshEngine(bagPickWorld);
var bagPickPlayer = new FakeActor("Player");
var bagPickRingA = new FakeActor("Ring");
var bagPickRingB = new FakeActor("Ring");
bagPickWorld.AddActor(bagPickPlayer);
var bagPickRollA = new ItemRoll { Base = "Ring", Rarity = "Magic", DisplayName = "Fiery Ring" };
bagPickRollA.Stats.Add(new ItemStat("FireResist", 10));
var bagPickRollB = new ItemRoll { Base = "Ring", Rarity = "Rare", DisplayName = "Strong Ring" };
bagPickRollB.Stats.Add(new ItemStat("FireResist", 25));
bagPickEngine.Affixes.Stamp(bagPickRingA, bagPickRollA);
bagPickEngine.Affixes.Stamp(bagPickRingB, bagPickRollB);
bagPickEngine.BagAdd(bagPickPlayer, "Ring", bagPickRingA);
bagPickEngine.BagAdd(bagPickPlayer, "Ring", bagPickRingB);
bagPickEngine.BagAdd(bagPickPlayer, "Sword");
CheckStrings("Ring x2, Sword", bagPickEngine.BagText(bagPickPlayer),
    "`my bag` still reads stack names (`Ring x2, Sword`)");
CheckStrings("Fiery Ring, Strong Ring, Sword", bagPickEngine.BagItemsText(bagPickPlayer),
    "`my bag items` names each carried instance (`Fiery Ring, Strong Ring, Sword`)");

var bagPickProgram = parser.Parse(@"when me overlaps Bomb
  set Shown to my bag items
  equip Ring 2");
var bagPickSheet = bagPickEngine.AddSheet(bagPickPlayer, bagPickProgram);
bagPickEngine.PushContact(TriggerKind.Overlaps, bagPickSheet.Actor, bomb);
bagPickEngine.Tick(0);
CheckStrings("Fiery Ring, Strong Ring, Sword", bagPickEngine.Variables.GetGlobal("Shown").AsText(),
    "a sheet reads `my bag items` as a value");
Check(Math.Abs(bagPickEngine.Variables.GetLocal(bagPickPlayer, "FireResist").AsNumber() - 25) < 1e-9,
    "`equip Ring 2` wears the second ring (25 fire resist, not the first one's 10)");
CheckStrings("Ring", bagPickEngine.Variables.GetLocal(bagPickPlayer, "RingSlot").AsText(),
    "...and it lands in the ring slot F9 gates");
CheckStrings("Fiery Ring, Sword", bagPickEngine.BagItemsText(bagPickPlayer),
    "the bag still holds the other ring, by its own name");
Check(bagPickEngine.EquipFromBag(bagPickPlayer, "Ring", 3) == "" &&
      Math.Abs(bagPickEngine.Variables.GetLocal(bagPickPlayer, "FireResist").AsNumber() - 25) < 1e-9,
    "asking for a ring the bag does not have changes nothing");

var bagTwinEngine = FreshEngine(new FakeWorld());
var bagTwinOwner = new FakeActor("Player");
var bagTwinRoll = new ItemRoll { Base = "Ring", Rarity = "Magic", DisplayName = "Fiery Ring" };
var bagTwinA = new FakeActor("Ring");
var bagTwinB = new FakeActor("Ring");
bagTwinEngine.Affixes.Stamp(bagTwinA, bagTwinRoll);
bagTwinEngine.Affixes.Stamp(bagTwinB, bagTwinRoll);
bagTwinEngine.BagAdd(bagTwinOwner, "Ring", bagTwinA);
bagTwinEngine.BagAdd(bagTwinOwner, "Ring", bagTwinB);
CheckStrings("Fiery Ring x2", bagTwinEngine.BagItemsText(bagTwinOwner),
    "two instances with the same display name collapse to `Fiery Ring x2`");

// ---- Task 37 F12: data depth — new stat names, base pools and a tier ladder ----
// The four depth names are spelling-guard entries first, so data may use them and a roll writes
// them as ordinary `my` values. `AllResist` is the one a consumer reads today (the typed-damage
// path); pierce, crit chance and leech are stored for the F2 damage path that will spend them.
Check(ItemStats.Canonical("allresist") == "AllResist" &&
      ItemStats.Canonical("firepierce") == "FirePierce" &&
      ItemStats.Canonical("critchance") == "CritChance" &&
      ItemStats.Canonical("lifeleech") == "LifeLeech",
    "the four depth stat names are known however they are cased");

var resistState = new EventVariables();
var resistVictim = new FakeActor("Zombie");
resistState.SetLocal(resistVictim, "FireResist", Game.ValueBox.OfNumber(20));
resistState.SetLocal(resistVictim, "AllResist", Game.ValueBox.OfNumber(10));
Check(Math.Abs(DamageTypes.ResistOf(resistState, resistVictim, "fire") - 30) < 1e-9 &&
      Math.Abs(DamageTypes.Mitigate(resistState, resistVictim, 100, "fire") - 70) < 1e-9,
    "`my AllResist` adds to the type resist the damage path subtracts (20 + 10 = 30%)");
Check(Math.Abs(DamageTypes.ResistOf(resistState, resistVictim, "cold") - 10) < 1e-9,
    "...and a type with no resist of its own still meets the general one");
Check(DamageTypes.ResistOf(resistState, resistVictim, "") == 0,
    "untyped damage meets no resistance (a general resist is per element)");
resistState.SetLocal(resistVictim, "AllResist", Game.ValueBox.OfNumber(120));
Check(Math.Abs(DamageTypes.ResistOf(resistState, resistVictim, "fire") - 100) < 1e-9,
    "the two resistances clamp together at full immunity");

// `Bases`: a base name or the slot that base wants, case-insensitively; no row means any item.
Check(ItemGenerator.Matches(new AffixDef { Bases = new List<string> { "weapon" } },
        new ItemBase { Name = "Sword", Slot = "weapon" }),
    "a `Bases` of `weapon` matches a base whose slot is a weapon");
Check(!ItemGenerator.Matches(new AffixDef { Bases = new List<string> { "weapon" } },
        new ItemBase { Name = "Ring", Slot = "ring" }),
    "...and refuses a ring");
Check(ItemGenerator.Matches(new AffixDef { Bases = new List<string> { "Ring" } },
        new ItemBase { Name = "ring", Slot = "ring" }) &&
      !ItemGenerator.Matches(new AffixDef { Bases = new List<string> { "Ring" } },
        new ItemBase { Name = "Sword", Slot = "weapon" }),
    "`Bases` may name the base itself, case-insensitively");
Check(ItemGenerator.Matches(new AffixDef(), new ItemBase { Name = "Amulet", Slot = "amulet" }),
    "an affix with no `Bases` row can roll on anything");

AffixDef cruelDef = AffixData.DefOf(null, "Cruel");
Check(cruelDef != null && cruelDef.Bases.Count == 1 && cruelDef.Bases[0] == "weapon",
    "`set CruelBases to \"weapon\"` reads as a one-entry pool");
Check(AffixData.DefOf(null, "Warded").Bases.Count == 2 && AffixData.DefOf(null, "Fiery").Bases.Count == 0,
    "a comma list parses into several bases, and an affix without one is open");
Check(AffixData.DefOf(null, "Warded").Stat == "AllResist" &&
      AffixData.DefOf(null, "Keen").Stat == "CritChance" &&
      AffixData.DefOf(null, "Piercing").Stat == "FirePierce" &&
      AffixData.DefOf(null, "Leeching").Stat == "LifeLeech",
    "the depth affixes grant the four new stats");

var f12RingBase = new ItemBase { Name = "Ring", Slot = "ring" };
var f12SwordBase = new ItemBase { Name = "Sword", Slot = "weapon" };
List<AffixDef> f12RingPool = ItemGenerator.PoolFor(null, f12RingBase, 20);
List<AffixDef> f12SwordPool = ItemGenerator.PoolFor(null, f12SwordBase, 20);
Check(f12RingPool.Exists(a => a.Name == "Warded") && !f12RingPool.Exists(a => a.Name == "Cruel") &&
      !f12RingPool.Exists(a => a.Name == "Keen") && !f12RingPool.Exists(a => a.Name == "Leeching"),
    "a ring's pool has the general resist and none of the weapon stat affixes");
Check(f12SwordPool.Exists(a => a.Name == "Cruel") && f12SwordPool.Exists(a => a.Name == "Piercing") &&
      !f12SwordPool.Exists(a => a.Name == "Warded"),
    "a sword's pool has the weapon affixes and not the jewellery one");

List<AffixDef> f12RingPool1 = ItemGenerator.PoolFor(null, f12RingBase, 1);
Check(f12RingPool1.Exists(a => a.Name == "Fiery") && !f12RingPool1.Exists(a => a.Name == "Blazing") &&
      !f12RingPool1.Exists(a => a.Name == "Infernal"),
    "the tier ladder gates on item level (Fiery at 1, Blazing from 6, Infernal from 12)");
Check(f12RingPool.Exists(a => a.Name == "Blazing") && f12RingPool.Exists(a => a.Name == "Infernal") &&
      AffixData.DefOf(null, "Blazing").Max > AffixData.DefOf(null, "Fiery").Max,
    "...higher tiers appear by level 12 and roll stronger than the first tier");

Rng.Seed(21);
bool ringRolledDamage = false;
bool ringRolledForeignAffix = false;
bool ringRolledAStatTwice = false;
for (int i = 0; i < 100; i++)
{
    ItemRoll f12Ring = ItemGenerator.Roll(null, "Ring", "Unique", 20);
    if (f12Ring.Stats.Exists(s => s.Stat == "damage"))
        ringRolledDamage = true;
    foreach (string affixName in f12Ring.AffixNames)
    {
        AffixDef rolledDef = AffixData.DefOf(null, affixName);
        if (!ItemGenerator.Matches(rolledDef, f12RingBase))
            ringRolledForeignAffix = true;
        string rolledStat = ItemStats.Canonical(rolledDef.Stat);
        if (f12Ring.AffixNames.FindAll(n => ItemStats.Canonical(AffixData.DefOf(null, n).Stat) == rolledStat).Count > 1)
            ringRolledAStatTwice = true;
    }
}
Check(!ringRolledDamage, "a hundred unique rings never roll weapon damage (the Cruel pool is weapons only)");
Check(!ringRolledForeignAffix, "...and never roll an affix their base does not allow");
Check(!ringRolledAStatTwice, "a tier ladder still grants each stat once per item");

Rng.Seed(22);
bool swordRolledCruel = false;
for (int i = 0; i < 100; i++)
    if (ItemGenerator.Roll(null, "Sword", "Unique", 20).AffixNames.Contains("Cruel"))
        swordRolledCruel = true;
Check(swordRolledCruel, "a sword's rolls do include the weapon damage affix");

// ------------------------------------------------------------------
// Task 37 Part F: one combined RPG run, as content
// ------------------------------------------------------------------

// The run is content, not a fixture: one GameFiles sheet, joined to the caster and the zombie the
// way an authored scene joins them. `when Q is pressed` goes to the caster's sheet only, and a
// stand-in for FlaxActions (the same shape the cooldown and buff checks use) hands the four bridge
// words to the runtime managers, so the sheet's own conditions, buff, cooldown, typed damage and
// loot are played as one loop instead of one word at a time.
string rpgSheetPath = "Source/Game/GameFiles/RPG_Duel.events";
var rpgProgram = parser.Parse(File.ReadAllText(rpgSheetPath));
Check(rpgProgram.Events.Count == 7,
    $"the combined RPG sheet keeps its seven blocks (got {rpgProgram.Events.Count})");

var rpgVerbs = new List<ActionVerb>();
string rpgRollTable = "";
bool rpgFireballIsTyped = false;
bool rpgBurnIsTyped = false;
foreach (EventNode rpgEvent in rpgProgram.Events)
{
    foreach (BodyLineNode rpgLine in rpgEvent.Body)
    {
        if (rpgLine.IsCondition || !(rpgLine.Statement is RawActionNode rpgRaw))
            continue;
        ActionSpec rpgSpec = ActionWords.Parse(rpgRaw.Words, _ => { });
        rpgVerbs.Add(rpgSpec.Verb);
        if (rpgSpec.Verb == ActionVerb.Damage && rpgSpec.Thing == "Zombie")
            rpgFireballIsTyped = rpgSpec.Type == "fire";
        if (rpgSpec.Verb == ActionVerb.Damage && rpgSpec.Thing == "me")
            rpgBurnIsTyped = rpgSpec.Type == "fire";
        if (rpgSpec.Verb == ActionVerb.RollLoot)
            rpgRollTable = rpgSpec.Thing;
    }
}
Check(rpgVerbs.Contains(ActionVerb.Damage) && rpgVerbs.Contains(ActionVerb.AddBuff) &&
      rpgVerbs.Contains(ActionVerb.PutOnCooldown) && rpgVerbs.Contains(ActionVerb.RollLoot),
    "the sheet carries the cast, the burn and the cooldown as real words");
Check(rpgFireballIsTyped, "the fireball is a typed hit on the zombie (`damage Zombie by 60 fire`)");
Check(rpgBurnIsTyped, "the burn tick is typed too, so the resist applies to the damage over time");

Check(rpgRollTable == "BossLoot", "the death rolls the ring table rather than a hand-written item");

Loot.LoadData(itemParser.Parse(File.ReadAllText("Source/Game/GameFiles/Loot.events")));
EnemyTypes.LoadData(itemParser.Parse(File.ReadAllText("Source/Game/GameFiles/EnemyTypes.events")));

var rpgWorld = new FakeWorld();
var rpgHero = new FakeActor("Hero");
var rpgZombie = new FakeActor("Zombie");
rpgWorld.AddActor(rpgHero);
rpgWorld.AddActor(rpgZombie);
var rpgEngine = FreshEngine(rpgWorld);
rpgEngine.AddSheet(rpgHero, rpgProgram);
rpgEngine.AddSheet(rpgZombie, rpgProgram);

object rpgDropped = null;
ItemRoll rpgDropRoll = null;
rpgEngine.OnRawAction = (context, words) =>
{
    ActionSpec spec = ActionWords.Parse(words, _ => { });
    switch (spec.Verb)
    {
        case ActionVerb.PutOnCooldown:
            rpgEngine.Cooldowns.Start(context.Me, spec.Thing, spec.Duration);
            break;
        case ActionVerb.AddBuff:
            BuffCommands.ExecuteAdd(context, spec);
            break;
        case ActionVerb.Damage:
            object victim = string.Equals(spec.Thing, "me", StringComparison.OrdinalIgnoreCase)
                ? context.Me
                : string.Equals(spec.Thing, "other", StringComparison.OrdinalIgnoreCase)
                    ? context.Other
                    : rpgEngine.FindNamedActor(spec.Thing);
            DamageTypes.Apply(context.Variables, victim, spec.Number, spec.Type);
            break;
        case ActionVerb.RollLoot:
            string rarity = spec.HasRarity ? spec.Rarity : "";
            if (Loot.TryRoll(context.Variables, spec.Thing, rarity,
                    Loot.LevelFor(context.Variables, context.Me), out _, out ItemRoll dropRoll) ==
                LootOutcome.Rolled)
                rpgDropRoll = dropRoll;
            break;
    }
};

rpgEngine.Tick(0);
Check(Math.Abs(rpgEngine.Variables.GetLocal(rpgZombie, "Health").AsNumber() - 45) < 1e-9 &&
      Math.Abs(rpgEngine.Variables.GetLocal(rpgZombie, "FireResist").AsNumber() - 50) < 1e-9,
    "`me appears` gives the duel its zombie body: 45 health and `my FireResist 50`");
Check(Math.Abs(rpgEngine.Variables.GetLocal(rpgZombie, "Level").AsNumber() - 1) < 1e-9,
    "...and the level `enemy type \"Zombie\"` writes, which the drop will roll at");

// ---- the cast ----
rpgEngine.RaisePush(rpgHero, new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
rpgEngine.Tick(0.05);
Check(Math.Abs(rpgEngine.Variables.GetLocal(rpgZombie, "Health").AsNumber() - 15) < 1e-9,
    "60 fire against `my FireResist 50` takes 30 off the zombie's 45 health");
Check(Math.Abs(rpgEngine.Variables.GetLocal(rpgHero, "Mana").AsNumber() - 80) < 1e-9 &&
      !rpgEngine.Cooldowns.Ready(rpgHero, "fireball"),
    "the first cast spends its mana and starts the shared `fireball` cooldown");
rpgEngine.Tick(0.15);
Check(Math.Abs(rpgEngine.Variables.GetLocal(rpgZombie, "BurnTicks").AsNumber() - 3) < 1e-9,
    "`when buff \"burn\" starts` runs on the zombie, not on the caster");

// ---- the refused second cast ----
double rpgCooling = rpgEngine.Cooldowns.Remaining(rpgHero, "fireball");
rpgEngine.RaisePush(rpgHero, new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
rpgEngine.Tick(0.25);
Check(Math.Abs(rpgEngine.Variables.GetLocal(rpgZombie, "Health").AsNumber() - 15) < 1e-9 &&
      Math.Abs(rpgEngine.Variables.GetLocal(rpgHero, "Mana").AsNumber() - 80) < 1e-9,
    "a press while `my \"fireball\" is ready` is false is refused: no damage, no mana");
Check(rpgEngine.Cooldowns.Remaining(rpgHero, "fireball") < rpgCooling + 1e-9,
    "the refused cast does not restart the cooldown either");

// ---- the burn ticks, resist and all ----
rpgEngine.Tick(1.35);
Check(Math.Abs(rpgEngine.Variables.GetLocal(rpgZombie, "Health").AsNumber() - 10) < 1e-9,
    "the first burn tick is typed too: 10 fire against `FireResist 50` lands 5, not 10");
rpgEngine.Tick(2.35);
Check(Math.Abs(rpgEngine.Variables.GetLocal(rpgZombie, "Health").AsNumber() - 5) < 1e-9,
    "the burn keeps ticking while `my BurnTicks` has a tick left");
rpgEngine.Tick(3.35);
Check(rpgEngine.Variables.GetLocal(rpgZombie, "Health").AsNumber() == 0 &&
      rpgEngine.Variables.GetLocal(rpgZombie, "BurnTicks").AsNumber() == 0,
    "the third tick finishes the zombie and its burn runs out with it");
Check(rpgEngine.Cooldowns.Ready(rpgHero, "fireball"),
    "the shared cooldown is ready again without anything polling for it");

// ---- the drop ----
rpgEngine.Tick(4.35);
// The bridge half of a drop: a scene actor named after the roll's base, its affixes stamped on it,
// and the item's sheet attached, so the pickup and the equip can find it by name.
if (rpgDropRoll != null)
{
    rpgDropped = new FakeActor(rpgDropRoll.Base);
    rpgWorld.AddActor(rpgDropped);
    rpgEngine.Affixes.Stamp(rpgDropped, rpgDropRoll);
    rpgEngine.AddSheet(rpgDropped, new ProgramFile());
}
Check(rpgDropped != null && rpgDropRoll != null && rpgDropRoll.Base == "Ring" &&
      rpgDropRoll.Rarity == "Rare",
    "the death rolls a rare ring out of `BossLoot`");
Check(rpgDropRoll != null && rpgDropRoll.ItemLevel == 1,
    "the drop rolls at the zombie's own level (1), not at a number written in the sheet");
Check(rpgDropRoll != null && rpgDropRoll.Stats.Count > 0 && rpgDropRoll.Stats.Count <= 3,
    "the rolled ring carries 1-3 affixes for the player to gain");

// ---- the player picks it up and equips it ----
rpgEngine.RaisePush(rpgHero, new PushSignal { Kind = TriggerKind.Clicked, Name = "Ring", Other = rpgDropped });
rpgEngine.Tick(0);
Check(rpgEngine.BagHas(rpgHero, "Ring"),
    "`when Ring is clicked` puts the dropped ring in the player's bag");

var rpgStatsBefore = new Dictionary<string, double>();
if (rpgDropRoll != null)
    foreach (ItemStat rolledStat in rpgDropRoll.Stats)
        rpgStatsBefore[rolledStat.Stat] = rpgEngine.Variables.GetLocal(rpgHero, rolledStat.Stat).AsNumber();
rpgEngine.RaisePush(rpgHero, new PushSignal { Kind = TriggerKind.KeyPressed, Name = "1" });
rpgEngine.Tick(0);
Check(rpgDropped != null && ReferenceEquals(rpgEngine.Affixes.WearerOf(rpgDropped), rpgHero),
    "pressing 1 equips the very ring the table rolled");
bool rpgStatsLanded = rpgDropRoll != null && rpgDropRoll.Stats.Count > 0;
if (rpgDropRoll != null)
    foreach (ItemStat rolledStat in rpgDropRoll.Stats)
        if (Math.Abs(rpgEngine.Variables.GetLocal(rpgHero, rolledStat.Stat).AsNumber() -
                     (rpgStatsBefore[rolledStat.Stat] + rolledStat.Value)) > 1e-9)
            rpgStatsLanded = false;
Check(rpgStatsLanded, "every rolled stat lands on the player exactly once");
// ------------------------------------------------------------------
// Task 37 F13: crit, penetration and life leech in the damage path
// ------------------------------------------------------------------
var combat = new EventVariables();
object target = new object();
combat.SetLocal(target, "MaxHealth", ValueBox.OfNumber(100));
combat.SetLocal(target, "Health", ValueBox.OfNumber(100));

var plainHit = Combat.Apply(combat, null, target, 20, "steel", 0);
Check(!plainHit.Critical && Math.Abs(plainHit.Result.HealthLost - 20) < 1e-9,
    "a hit with no attacker spends nothing extra: 20 steel takes 20 health");

object combatHero = new object();
combat.SetLocal(combatHero, "CritChance", ValueBox.OfNumber(50));
var noCritHit = Combat.Apply(combat, combatHero, target, 20, "steel", 0.75);
var critHit = Combat.Apply(combat, combatHero, target, 20, "steel", 0.25);
Check(!noCritHit.Critical && Math.Abs(noCritHit.Result.HealthLost - 20) < 1e-9 &&
      critHit.Critical && Math.Abs(critHit.Result.HealthLost - 40) < 1e-9,
    "`CritChance 50` doubles the hit when the roll is under 50 and leaves it alone above it");

combat.SetLocal(target, "Health", ValueBox.OfNumber(100));
combat.SetGlobal("CritMultiplier", ValueBox.OfNumber(3));
var tripleHit = Combat.Apply(combat, combatHero, target, 20, "steel", 0.1);
Check(tripleHit.Critical && Math.Abs(tripleHit.Amount - 60) < 1e-9 &&
      Math.Abs(tripleHit.Result.HealthLost - 60) < 1e-9,
    "the global `CritMultiplier` decides the crit's size (3 here), and the crit is the number the victim meets");
combat.SetGlobal("CritMultiplier", ValueBox.OfNumber(2));
Check(Math.Abs(Combat.CritMultiplierOf(combat, null) - 2) < 1e-9,
    "a crit multiplies by 2 when nothing sets `CritMultiplier`");

object fireVictim = new object();
combat.SetLocal(fireVictim, "MaxHealth", ValueBox.OfNumber(100));
combat.SetLocal(fireVictim, "Health", ValueBox.OfNumber(100));
combat.SetLocal(fireVictim, "FireResist", ValueBox.OfNumber(50));
object piercer = new object();
combat.SetLocal(piercer, "FirePierce", ValueBox.OfNumber(25));
var ordinaryFire = Combat.Apply(combat, null, fireVictim, 20, "fire", 0);
var piercedFire = Combat.Apply(combat, piercer, fireVictim, 20, "fire", 0);
Check(Math.Abs(ordinaryFire.Result.HealthLost - 10) < 1e-9 &&
      Math.Abs(piercedFire.Result.HealthLost - 15) < 1e-9,
    "`FirePierce 25` shaves 25 points off `FireResist 50`, so 20 fire lands 15 instead of 10");

combat.SetLocal(fireVictim, "AllResist", ValueBox.OfNumber(30));
var piercedGeneral = Combat.Apply(combat, piercer, fireVictim, 20, "fire", 0);
Check(Math.Abs(DamageTypes.ResistOf(combat, fireVictim, "fire", 25) - 55) < 1e-9 &&
      Math.Abs(piercedGeneral.Result.HealthLost - 9) < 1e-9,
    "pierce comes off the type's own resist, never off `AllResist` (50-25+30 = 55, so 20 fire lands 9)");
Check(DamageTypes.PierceStat("fire") == "FirePierce" && DamageTypes.PierceStat("Cold") == "ColdPierce" &&
      DamageTypes.PierceStat("") == "",
    "every damage type has a pierce stat name (`fire` becomes `FirePierce`)");

object leechVictim = new object();
combat.SetLocal(leechVictim, "MaxHealth", ValueBox.OfNumber(100));
combat.SetLocal(leechVictim, "Health", ValueBox.OfNumber(100));
object leechHero = new object();
combat.SetLocal(leechHero, "MaxHealth", ValueBox.OfNumber(100));
combat.SetLocal(leechHero, "Health", ValueBox.OfNumber(50));
combat.SetLocal(leechHero, "LifeLeech", ValueBox.OfNumber(50));
var leechHit = Combat.Apply(combat, leechHero, leechVictim, 20, "steel", 0);
Check(Math.Abs(leechHit.Result.HealthLost - 20) < 1e-9 && Math.Abs(leechHit.Leached - 10) < 1e-9 &&
      Math.Abs(HealthManager.Read(combat, leechHero, "Health") - 60) < 1e-9,
    "`LifeLeech 50` heals back half of the 20 health the victim actually lost");

object armoredVictim = new object();
combat.SetLocal(armoredVictim, "MaxHealth", ValueBox.OfNumber(100));
combat.SetLocal(armoredVictim, "Health", ValueBox.OfNumber(100));
combat.SetLocal(armoredVictim, "Armor", ValueBox.OfNumber(100));
object absorbedHero = new object();
combat.SetLocal(absorbedHero, "MaxHealth", ValueBox.OfNumber(100));
combat.SetLocal(absorbedHero, "Health", ValueBox.OfNumber(50));
combat.SetLocal(absorbedHero, "LifeLeech", ValueBox.OfNumber(50));
var absorbedHit = Combat.Apply(combat, absorbedHero, armoredVictim, 20, "steel", 0);
Check(Math.Abs(absorbedHit.Result.HealthLost) < 1e-9 && Math.Abs(absorbedHit.Leached) < 1e-9 &&
      Math.Abs(HealthManager.Read(combat, absorbedHero, "Health") - 50) < 1e-9,
    "a fully absorbed hit leeches nothing — leech is a share of real health lost");

// A hit on itself is not a hit between two creatures: crit and leech stay out of it, so a
// leeching hero cannot heal from a burn ticking on `me` or a storm catching its own caster.
object selfVictim = new object();
combat.SetLocal(selfVictim, "MaxHealth", ValueBox.OfNumber(100));
combat.SetLocal(selfVictim, "Health", ValueBox.OfNumber(50));
combat.SetLocal(selfVictim, "CritChance", ValueBox.OfNumber(100));
combat.SetLocal(selfVictim, "LifeLeech", ValueBox.OfNumber(50));
var selfHit = Combat.Apply(combat, selfVictim, selfVictim, 20, "steel", 0);
Check(!selfHit.Critical && Math.Abs(selfHit.Amount - 20) < 1e-9 &&
      Math.Abs(selfHit.Result.HealthLost - 20) < 1e-9 && Math.Abs(selfHit.Leached) < 1e-9 &&
      Math.Abs(HealthManager.Read(combat, selfVictim, "Health") - 30) < 1e-9,
    "a hit on itself skips crit and leech (`CritChance 100`, `LifeLeech 50`): the hero just loses the 20");

// The scene's own three sheets, parsed from disk: a syntax error in the RPG_Temp slice fails
// here instead of only showing up as a console warning when the scene is played.
foreach (string sheetName in new[] { "Game_rpg", "hero_rpg", "enemy_rpg" })
{
    ProgramFile rpgTempSheet = new EventParser().Parse(File.ReadAllText($"Source/Game/GameFiles/{sheetName}.events"));
    Check(rpgTempSheet.Events.Count > 0 && rpgTempSheet.Events[0].Body.Count > 0,
        $"the RPG_Temp sheet `{sheetName}.events` parses");
}

// The two guard sheets are RPG_Temp follow-ups too: they must parse, and their leash now says
// the negative directly instead of wrapping `unless me is near …` around the same question.
foreach (string guardSheet in new[] { "orc_rpg", "skeleton_rpg" })
{
    string guardText = File.ReadAllText($"Source/Game/GameFiles/{guardSheet}.events");
    ProgramFile guardProgram = new EventParser().Parse(guardText);
    Check(guardProgram.Events.Count > 0 && guardText.Contains("me is not near GuardPost_", StringComparison.Ordinal),
        $"the guard sheet `{guardSheet}.events` parses and reads its leash as `me is not near GuardPost_`");

    // The idle block used to `goto` the post it was already standing on. The bridge clears the
    // arrival contact for a goto to the spot the body occupies, so the guard arrived again and
    // again (two log lines per frame) and never roamed. One arrival block, and it must not walk
    // back to the post; the roaming happens on a timer with `wander` instead.
    int arrivalBlocks = 0;
    bool arrivalWalksBack = false;
    foreach (EventNode guardEvent in guardProgram.Events)
    {
        TriggerDescriptor arrival = TriggerClassifier.Classify(guardEvent);
        if (arrival.Kind != TriggerKind.Arrives || !arrival.RequireName.StartsWith("GuardPost_", StringComparison.Ordinal))
            continue;
        arrivalBlocks++;
        foreach (BodyLineNode guardLine in guardEvent.Body)
            if (!guardLine.IsCondition && guardLine.Statement is RawActionNode guardRaw &&
                ActionWords.Parse(guardRaw.Words, _ => { }).Verb == ActionVerb.Goto)
                arrivalWalksBack = true;
    }
    Check(arrivalBlocks == 1 && !arrivalWalksBack,
        $"the guard sheet `{guardSheet}.events` arrives once and does not walk back to the post it stands on");
    Check(guardText.Contains("wander speed", StringComparison.Ordinal),
        $"`{guardSheet}.events` roams its post with `wander` instead of standing still");

    // A bare `wander` re-rolls its heading after a random stretch of ticks, and a tick is one
    // frame: at an editor frame rate that is a few centimetres per leg, which reads as standing
    // still (the play report — the guards walked to the post and stopped). The roam has to ask
    // for a timed leg, so the walk covers the same ground at any frame rate.
    bool timedRoam = false;
    foreach (EventNode guardEvent in guardProgram.Events)
    {
        if (TriggerClassifier.Classify(guardEvent).Kind != TriggerKind.Every)
            continue;
        foreach (BodyLineNode guardLine in guardEvent.Body)
        {
            if (guardLine.IsCondition || !(guardLine.Statement is RawActionNode guardRaw))
                continue;
            var roam = ActionWords.Parse(guardRaw.Words, _ => { });
            if (roam.Verb == ActionVerb.Wander && roam.Duration > 0)
                timedRoam = true;
        }
    }
    Check(timedRoam,
        $"`{guardSheet}.events` roams on timed `wander` legs, so the walk does not shrink with the frame rate");

    // And the leg has to be ASKED FOR: the whole roam block is gated on `my mode is "idle"`, and
    // the condition parser read any trailing `is idle` as the production-queue question (see
    // ConstructionTests), which is false on a guard that never trained a unit. The block then
    // never ran and the guard stood at its post — the play report. Drive one roam cycle and
    // require the wander line to reach the bridge.
    string guardPost = guardSheet == "orc_rpg" ? "GuardPost_Orc" : "GuardPost_skeleton";
    var roamWorld = new FakeWorld();
    var roamGuard = new FakeActor(guardSheet);
    var roamPost = new FakeActor(guardPost);
    var roamHero = new FakeActor("Player");
    roamWorld.AddActor(roamGuard);
    roamWorld.AddActor(roamPost);
    roamWorld.AddActor(roamHero);
    roamWorld.SetDistance(roamGuard, roamPost, 0);
    roamWorld.SetDistance(roamGuard, roamHero, 5000);
    var roamEngine = FreshEngine(roamWorld);
    var roamLog = new List<string>();
    roamEngine.OnRawAction = (context, words) => roamLog.Add(J(words));
    roamEngine.AddSheet(roamGuard, guardProgram);
    for (int tick = 1; tick <= 350; tick++)
        roamEngine.Tick(tick * 0.02);
    Check(roamLog.Exists(line => line.StartsWith("wander speed", StringComparison.Ordinal)),
        $"`{guardSheet}.events` actually starts its roam leg once the guard is idle at its post");

    // The editor-play sight overlay is asked for on `me appears`, with this guard's own numbers,
    // so pressing Play shows the sight ring, the ray and the post leash without any editor work.
    string guardPostName = guardSheet == "orc_rpg" ? "GuardPost_Orc" : "GuardPost_skeleton";
    ActionSpec sightOverlay = null;
    foreach (EventNode guardEvent in guardProgram.Events)
    {
        if (TriggerClassifier.Classify(guardEvent).Kind != TriggerKind.Appears)
            continue;
        foreach (BodyLineNode guardLine in guardEvent.Body)
        {
            if (guardLine.IsCondition || !(guardLine.Statement is RawActionNode overlayRaw))
                continue;
            ActionSpec overlaySpec = ActionWords.Parse(overlayRaw.Words, _ => { });
            if (overlaySpec.Verb == ActionVerb.DebugSight)
                sightOverlay = overlaySpec;
        }
    }
    Check(sightOverlay != null && sightOverlay.HasSightRadius &&
          sightOverlay.HasPostRadius && sightOverlay.Thing == guardPostName &&
          sightOverlay.Number > 0 && sightOverlay.PostRadius > 0,
        $"`{guardSheet}.events` asks for the editor-play sight overlay at its own post and ranges");

    // Hearing (the Enemy.events lead) has to keep the leash: only an idle guard investigates, and
    // only from inside its own territory, so a shot across the map never calls it off its post.
    var heardSounds = new List<string>();
    foreach (EventNode guardEvent in guardProgram.Events)
    {
        TriggerDescriptor hearing = TriggerClassifier.Classify(guardEvent);
        if (hearing.Kind != TriggerKind.Hears)
            continue;
        heardSounds.Add(hearing.RequireName);
        bool idleOnly = false, insideLeash = false, walksToNoise = false;
        foreach (BodyLineNode guardLine in guardEvent.Body)
        {
            if (guardLine.IsCondition)
            {
                ConditionNode gate = Conditions.Parse(guardLine.Words);
                if (gate.Kind == ConditionKind.Equal && gate.Owner == "my" && gate.Name == "mode")
                    idleOnly = true;
                if (gate.Kind == ConditionKind.Near && !gate.Negated &&
                    gate.Thing.StartsWith("GuardPost_", StringComparison.Ordinal))
                    insideLeash = true;
                continue;
            }
            if (guardLine.Statement is RawActionNode noiseRaw &&
                ActionWords.Parse(noiseRaw.Words, _ => { }).Verb == ActionVerb.Goto &&
                ActionWords.Parse(noiseRaw.Words, _ => { }).Thing == "other")
                walksToNoise = true;
        }
        Check(idleOnly && insideLeash && walksToNoise,
            $"`{guardSheet}.events` investigates a heard \"{hearing.RequireName}\" only while idle and inside its post's leash, walking toward the noise with `goto other`");
    }
    Check(heardSounds.Contains("gunshot") && heardSounds.Contains("swing"),
        $"`{guardSheet}.events` reacts to both a gunshot and a swing he can hear");
    Check(guardText.Contains("my mode is \"investigate\"", StringComparison.Ordinal) &&
          guardText.Contains("me is not near GuardPost_", StringComparison.Ordinal),
        $"`{guardSheet}.events` drops an investigation that leaves the territory, like an over-long chase");

    // The swing comes from the scene's own hitbox (RPG_Temp follow-up). `Orc_hitbox` /
    // `Skeleton_hitbox` are trigger boxes a copy of `weapon_hitbox` left ~47 cm in front of the
    // guard at chest height, so the attack must land through that box — `damage area around` it,
    // shown for the swing and hidden again — instead of a radius around the body. The old gate
    // `me is near player by 1.5` was one and a half centimetres (the leash's 220 is cm), so it
    // never fired at the distance the chase stops at; the swing only happens at all because the
    // gate now reads 150.
    string swingHitbox = guardSheet == "orc_rpg" ? "Orc_hitbox" : "Skeleton_hitbox";
    bool swingsThroughHitbox = false;
    bool gateInCentimetres = false;
    foreach (EventNode swingEvent in guardProgram.Events)
    {
        if (TriggerClassifier.Classify(swingEvent).Kind != TriggerKind.Every)
            continue;
        var swingLines = new List<ActionSpec>();
        foreach (BodyLineNode swingLine in swingEvent.Body)
            if (!swingLine.IsCondition && swingLine.Statement is RawActionNode swingRaw)
                swingLines.Add(ActionWords.Parse(swingRaw.Words, _ => { }));
        if (swingLines.Any(line => line.Verb == ActionVerb.DamageArea && line.Thing == swingHitbox) &&
            swingLines.Any(line => line.Verb == ActionVerb.Show && line.Thing == swingHitbox) &&
            swingLines.Any(line => line.Verb == ActionVerb.Hide && line.Thing == swingHitbox))
            swingsThroughHitbox = true;
        foreach (BodyLineNode swingLine in swingEvent.Body)
            if (swingLine.IsCondition)
            {
                ConditionNode swingGate = Conditions.Parse(swingLine.Words);
                if (swingGate.Kind == ConditionKind.Near &&
                    string.Equals(swingGate.Thing, "Player", StringComparison.OrdinalIgnoreCase) &&
                    swingGate.Distance >= 100)
                    gateInCentimetres = true;
            }
    }
    Check(swingsThroughHitbox && gateInCentimetres,
        $"`{guardSheet}.events` swings through its own `{swingHitbox}` (`damage area around` it, shown for the swing) from a gate measured in centimetres");
    Check(File.ReadAllText("Content/scenes/RPG_Temp.scene").Contains($"\"Name\": \"{swingHitbox}\"", StringComparison.Ordinal),
        $"the RPG_Temp scene carries the `{swingHitbox}` trigger box the guard sheet swings through");

    // `facing forward` on every walk: the hitbox sits 47 cm in front of the model, so a guard that
    // walks a heading without turning onto it swings at the air beside (or behind) the hero.
    bool everyGuardGotoFacesForward = true;
    foreach (EventNode headingEvent in guardProgram.Events)
        foreach (BodyLineNode headingLine in headingEvent.Body)
            if (!headingLine.IsCondition && headingLine.Statement is RawActionNode headingRaw)
            {
                ActionSpec headingSpec = ActionWords.Parse(headingRaw.Words, _ => { });
                if (headingSpec.Verb == ActionVerb.Goto && !headingSpec.FaceForward)
                    everyGuardGotoFacesForward = false;
            }
    Check(everyGuardGotoFacesForward,
        $"every `goto` in `{guardSheet}.events` says `facing forward`, so the guard's hitbox leads the walk");

    // The chase stops 60 cm short of the hero (RPG_Temp follow-up). Nothing in PhysX keeps the two
    // apart: every body collider in the scene is a trigger, and `Player` has no body collider at
    // all, so `goto nearest player` walks to the hero's own pivot and the guard parks inside him.
    // One block must stop the walk and turn onto the hero, and the chase retick must give up at the
    // same distance - otherwise the retick re-issues the goto every 0.2 s and shoves him again.
    bool holdsAtDistance = false, retickStopsShort = false, chaseWalksShort = false;
    foreach (EventNode holdEvent in guardProgram.Events)
    {
        if (TriggerClassifier.Classify(holdEvent).Kind != TriggerKind.Every)
            continue;
        bool holdStops = false, holdFaces = false;
        double? holdGate = null;
        foreach (BodyLineNode holdLine in holdEvent.Body)
        {
            if (holdLine.IsCondition)
            {
                ConditionNode gate = Conditions.Parse(holdLine.Words);
                if (gate.Kind != ConditionKind.Near ||
                    !string.Equals(gate.Thing, "Player", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (gate.Negated)
                {
                    if (gate.Distance >= 50)
                        retickStopsShort = true; // the retick's "still too far to hold" gate
                }
                else if (gate.Distance > 0)
                    holdGate = gate.Distance;
                continue;
            }
            if (!(holdLine.Statement is RawActionNode holdRaw))
                continue;
            ActionSpec holdSpec = ActionWords.Parse(holdRaw.Words, _ => { });
            if (holdSpec.Verb == ActionVerb.StopMoving)
                holdStops = true;
            if (holdSpec.Verb == ActionVerb.Face &&
                string.Equals(holdSpec.Thing, "Player", StringComparison.OrdinalIgnoreCase))
                holdFaces = true;
            // The walk itself has to end 60 cm out: a 0.2 s gate only notices the distance after
            // the fact, and at 90-110 cm/s that lag is 18-22 cm of travel into the hero.
            if (holdSpec.Verb == ActionVerb.Goto && holdSpec.HasStopBy &&
                Math.Abs(holdSpec.StopBy - 60) < 1e-9)
                chaseWalksShort = true;
        }
        if (holdStops && holdFaces && holdGate.HasValue)
            holdsAtDistance = true;
    }
    Check(holdsAtDistance && retickStopsShort && chaseWalksShort,
        $"`{guardSheet}.events` holds 60 cm off the hero (`stop moving` + `face player`), the chase retick asks the same distance the other way round, and its walk ends there (`goto nearest player by 60`)");
}

// The drop (RPG_Temp): every enemy sheet places the scene's hidden `Drop_items` group on the corpse,
// shows it, rolls one of the three props and leaves the other two hidden. The group starts inactive,
// so a missing `show` means nothing drops at all even though every hide still logs — and a rule that
// lives only in a sheet no scene actor runs drops nothing either, which is how this went missing.
foreach (string dropSheet in new[] { "enemy_rpg", "orc_rpg", "skeleton_rpg" })
{
    string dropSheetPath = $"Source/Game/GameFiles/{dropSheet}.events";
    ProgramFile dropEnemyProgram = new EventParser().Parse(File.ReadAllText(dropSheetPath));
    EventNode deathDropEvent = null;
    foreach (EventNode dropEnemyEvent in dropEnemyProgram.Events)
    {
        foreach (BodyLineNode dropEnemyLine in dropEnemyEvent.Body)
        {
            if (dropEnemyLine.IsCondition || !(dropEnemyLine.Statement is RawActionNode dropEnemyRaw))
                continue;
            ActionSpec dropEnemySpec = ActionWords.Parse(dropEnemyRaw.Words, _ => { });
            if (dropEnemySpec.Verb == ActionVerb.Show && dropEnemySpec.Thing == "Drop_items")
                deathDropEvent = dropEnemyEvent;
        }
    }
    var deathDropActions = new List<ActionSpec>();
    var deathDropConditions = new List<ConditionNode>();
    if (deathDropEvent != null)
    {
        foreach (BodyLineNode deathLine in deathDropEvent.Body)
        {
            if (deathLine.IsCondition)
                deathDropConditions.Add(Conditions.Parse(deathLine.Words));
            else if (deathLine.Statement is RawActionNode deathRaw)
                deathDropActions.Add(ActionWords.Parse(deathRaw.Words, _ => { }));
        }
    }
    ActionSpec groupDrop = deathDropActions.FirstOrDefault(line => line.Verb == ActionVerb.Tween && line.Thing == "Drop_items");
    bool propsHidden = new[] { "Sword", "Axe", "Gold" }.All(prop =>
        deathDropActions.Any(line => line.Verb == ActionVerb.Hide && line.Thing == prop));
    Check(groupDrop != null && groupDrop.TweenProperty == TweenKind.Position && groupDrop.TweenTarget == "me" &&
          deathDropActions.Any(line => line.Verb == ActionVerb.Show && line.Thing == "Drop_items") && propsHidden,
        $"`{dropSheet}.events` drops `Drop_items` on the corpse: a position tween to `me`, the group shown, and the three props hidden first");
    Check(deathDropConditions.Any(cond => cond.Kind == ConditionKind.Equal && cond.Owner == "my" && cond.Name == "DropRoll") &&
          deathDropActions.Any(line => line.Verb == ActionVerb.Show && line.Thing == "Sword") &&
          deathDropActions.Any(line => line.Verb == ActionVerb.Show && line.Thing == "Axe") &&
          deathDropActions.Any(line => line.Verb == ActionVerb.Show && line.Thing == "Gold") &&
          File.ReadAllText(dropSheetPath).Contains("set my DropRoll to random 1 to 3", StringComparison.Ordinal),
        $"`{dropSheet}.events` rolls (`random 1 to 3` in `my DropRoll`) and shows exactly one prop through its `if` lines");
    // A dead enemy must leave the map. `hide me` only makes the actor inactive while the runtime keeps
    // ticking its sheet, so a hidden guard kept chasing the hero at 0 health.
    Check(deathDropActions.Any(line => line.Verb == ActionVerb.Destroy && line.Thing == "me") &&
          !deathDropActions.Any(line => line.Verb == ActionVerb.Hide && line.Thing == "me"),
        $"`{dropSheet}.events` destroys the body on death instead of hiding it");
    // A false `if` skips the rest of its block, so three rolls tested in a row left the cleanup and
    // the body behind for two of the three outcomes. Each test re-opens the gate first.
    Check(File.ReadAllText(dropSheetPath).Split("if my Health is lower than 1").Length - 1 >= 3,
        $"`{dropSheet}.events` re-opens the gate before each drop roll, so one roll's false `if` cannot skip the death");
}

// ...and the sheets the scene actually attaches are the ones holding the rule: a drop that only
// exists in a file no actor runs is a drop the player never sees.
string dropSceneText = File.ReadAllText("Content/scenes/RPG_Temp.scene");
// A sheet on an actor the scene tags `training` belongs to a dummy, not an enemy: RPG_Temp's
// `Give_exp` punching bag grants XP and refills instead of dying, so it has no corpse to drop on.
// The tag is the scene's own signal, so a new dummy does not have to be named here.
using var dropScene = JsonDocument.Parse(dropSceneText);
var dropTagsById = new Dictionary<string, List<string>>();
foreach (JsonElement dropEntry in dropScene.RootElement.GetProperty("Data").EnumerateArray())
{
    if (!dropEntry.TryGetProperty("ID", out JsonElement dropId))
        continue;
    var dropTags = new List<string>();
    if (dropEntry.TryGetProperty("Tags", out JsonElement dropTagList) &&
        dropTagList.ValueKind == JsonValueKind.Array)
        foreach (JsonElement dropTag in dropTagList.EnumerateArray())
            dropTags.Add(dropTag.GetString());
    dropTagsById[dropId.GetString()] = dropTags;
}
var dropEnemySheets = new List<string>();
foreach (JsonElement dropEntry in dropScene.RootElement.GetProperty("Data").EnumerateArray())
{
    if (!dropEntry.TryGetProperty("V", out JsonElement dropV) ||
        !dropV.TryGetProperty("EventFile", out JsonElement dropFile))
        continue;
    string dropSheetName = dropFile.GetString();
    if (dropSheetName == "hero_rpg" || dropSheetName == "DropItem")
        continue;
    if (dropEntry.TryGetProperty("ParentID", out JsonElement dropParentId) &&
        dropTagsById.TryGetValue(dropParentId.GetString(), out List<string> dropParentTags) &&
        dropParentTags.Contains("training"))
        continue;
    if (!dropEnemySheets.Contains(dropSheetName))
        dropEnemySheets.Add(dropSheetName);
}
bool everySceneEnemyDrops = dropEnemySheets.Count > 0;
foreach (string dropAttached in dropEnemySheets)
{
    string attachedPath = $"Source/Game/GameFiles/{dropAttached}.events";
    if (!File.Exists(attachedPath) ||
        !File.ReadAllText(attachedPath).Contains("tween Drop_items position to me in 0", StringComparison.Ordinal))
        everySceneEnemyDrops = false;
}
Check(everySceneEnemyDrops,
    "every enemy sheet RPG_Temp attaches carries the `Drop_items` death drop: " + string.Join(", ", dropEnemySheets));

// The wizard's fireball flies because its sheet gives it the stats a plain `spawn` never stamps:
// only a weapon's `spawn Bullet` and `cast "<Spell>"` write `my BulletSpeed` / `my TimeLeft` on the
// clone, so `Fireball.events` has to default them itself or the ball hangs at the wizard's hand.
string fireballText = File.ReadAllText("Source/Game/GameFiles/Fireball.events");
Check(fireballText.Contains("when me appears", StringComparison.Ordinal) &&
      fireballText.Contains("set my BulletSpeed to", StringComparison.Ordinal) &&
      fireballText.Contains("set my TimeLeft to", StringComparison.Ordinal) &&
      fireballText.Contains("my spawnedFrom is \"Fireball\"", StringComparison.Ordinal),
    "`Fireball.events` defaults `my BulletSpeed` and `my TimeLeft` on `me appears` for spawned copies only, so a plain `spawn Fireball` flies while the hidden template stays put");

// The wizard keeps his distance and his cadence: he casts only at a hero inside 1200 cm, the ball
// leaves 120 cm past the hitbox (a ball born on the hitbox sits inside its own collider, so the
// first step is blocked and it hangs at the hand), the single-shot clock is 2.5 s, and 200 cm/s
// keeps one frame's step under the 8 cm clamp on a 30 fps editor run.
string wizardText = File.ReadAllText("Source/Game/GameFiles/wizard_rpg.events");
Check(wizardText.Contains("when every 2.5 seconds", StringComparison.Ordinal) &&
      wizardText.Split("me is near player by 1200").Length - 1 >= 2 &&
      wizardText.Split("spawn Fireball at Wizard_hitbox offset 120").Length - 1 >= 2 &&
      fireballText.Contains("set my BulletSpeed to 200", StringComparison.Ordinal),
    "`wizard_rpg.events` casts only at a hero inside 1200 cm, 2.5 s apart, and spawns each ball 120 cm past the hitbox at 200 cm/s");

// The ball aims at the hero, not along the muzzle. `move forward` follows the clone's inherited
// orientation, which is `Wizard_hitbox`'s — an empty whose rotation is authored in the scene, not
// set by `face player`. So the ball snaps its own yaw onto the player when it appears, and the
// wizard snaps his (one-shot `look at`, since `face` only turns in the movement step and would aim
// this tick's ball with last tick's facing). `face player` stays for the continuous tracking.
Check(fireballText.Split("look at player").Length - 1 == 1 &&
      wizardText.Split("look at player").Length - 1 >= 2 &&
      wizardText.Split("face player").Length - 1 >= 2,
    "the fireball snaps its yaw onto the player on `me appears`, and the wizard does it once before each spawn (keeping `face player` for tracking)");

// The shared item sheet: one file for the three props, `my name` for the hover read, and a click
// in reach that takes the item into the bag and hides it again.
string dropItemText = File.ReadAllText("Source/Game/GameFiles/DropItem.events");
ProgramFile dropItemProgram = new EventParser().Parse(dropItemText);
int dropHoverBlocks = 0;
int dropClickBlocks = 0;
bool hoverNamesItem = false;
bool clickChecksReach = false;
foreach (EventNode dropItemEvent in dropItemProgram.Events)
{
    TriggerDescriptor dropItemTrigger = TriggerClassifier.Classify(dropItemEvent);
    if (dropItemTrigger.Kind == TriggerKind.Hovered)
        dropHoverBlocks++;
    if (dropItemTrigger.Kind == TriggerKind.Clicked && dropItemTrigger.RequireName == "me")
    {
        dropClickBlocks++;
        foreach (BodyLineNode dropItemLine in dropItemEvent.Body)
            if (dropItemLine.IsCondition)
            {
                ConditionNode reach = Conditions.Parse(dropItemLine.Words);
                if (reach.Kind == ConditionKind.Near && reach.Thing == "Player")
                    clickChecksReach = true;
            }
    }
}
hoverNamesItem = dropHoverBlocks == 1 && dropItemText.Contains("set text of ItemLabel to my name", StringComparison.Ordinal);
Check(hoverNamesItem,
    "`DropItem.events` reads the hovered item's own name into `ItemLabel` (one sheet for Sword, Axe and Gold)");
Check(dropClickBlocks == 3 && clickChecksReach &&
      new[] { "Sword", "Axe", "Gold" }.All(prop => dropItemText.Contains($"add {prop} to my bag", StringComparison.Ordinal)),
    "`DropItem.events` takes each of the three props into the bag on a click within reach");
Check(File.ReadAllText("Content/scenes/RPG_Temp.scene").Split("\"EventFile\": \"DropItem\"").Length - 1 == 3,
    "the RPG_Temp scene puts the `DropItem` sheet on all three props under `Drop_items`");

// The right click must aim at the mouse: `there` is the point the click landed on, and both the
// flight and the burn have to name it. A silently failed tween (an unparsed target, a missing
// `there`) leaves the sphere sitting on `weapon_spawn` in front of the hero, which reads as
// "it fired forward instead of at the cursor".
ProgramFile castProgram = new EventParser().Parse(File.ReadAllText("Source/Game/GameFiles/hero_rpg.events"));
ActionSpec castFlight = null;
ActionSpec castBurn = null;
foreach (EventNode castEvent in castProgram.Events)
{
    TriggerDescriptor castTrigger = TriggerClassifier.Classify(castEvent);
    if (castTrigger.Kind != TriggerKind.KeyPressed || castTrigger.RequireName != "Right Mouse")
        continue;
    foreach (BodyLineNode castLine in castEvent.Body)
    {
        if (castLine.IsCondition || !(castLine.Statement is RawActionNode castRaw))
            continue;
        ActionSpec castLineSpec = ActionWords.Parse(castRaw.Words, _ => { });
        if (castLineSpec.Verb == ActionVerb.Tween && castLineSpec.Thing == "weapon_spell" &&
            castLineSpec.TweenTarget == "there")
            castFlight = castLineSpec;
        if (castLineSpec.Verb == ActionVerb.DamageArea)
            castBurn = castLineSpec;
    }
}
Check(castFlight != null && castFlight.TweenProperty == TweenKind.Position && castFlight.Duration > 0,
    "the right click's spell flight is a position tween of `weapon_spell` to `there` (not to the hand)");
Check(castBurn != null && castBurn.Thing == "there",
    "the cast burns the clicked point (`damage area around there`), so its aim and its flight agree");

// The play-test props are driven by the hero's own sheet, so the words that show, swing, throw
// and walk are checked against the grammar here — a typo would otherwise only show up in play.
string heroSheetText = File.ReadAllText("Source/Game/GameFiles/hero_rpg.events");
ProgramFile rpgHeroProgram = new EventParser().Parse(heroSheetText);
var heroPropLines = new List<ActionSpec>();
foreach (EventNode heroEvent in rpgHeroProgram.Events)
{
    foreach (BodyLineNode heroLine in heroEvent.Body)
    {
        if (heroLine.IsCondition || !(heroLine.Statement is RawActionNode heroRaw))
            continue;
        heroPropLines.Add(ActionWords.Parse(heroRaw.Words, _ => { }));
    }
}
bool HeroHas(ActionVerb verb, string thing)
{
    return heroPropLines.Any(line => line.Verb == verb && line.Thing == thing);
}
Check(HeroHas(ActionVerb.Goto, "there"),
    "a left click walks the hero to the click point (`goto there`)");
// The click-walk also turns the body: a placeholder model that slides sideways never reads as
// walking, so the sheet asks for `facing forward` (the same qualifier a `goto <thing>` takes).
ActionSpec heroWalk = heroPropLines.FirstOrDefault(line => line.Verb == ActionVerb.Goto && line.Thing == "there");
Check(heroWalk != null && heroWalk.FaceForward,
    "the click-walk turns the hero onto the heading he walks (`goto there facing forward`)");
// The camera follows from the shot the scene authored — no faked height/depth globals.
Check(heroSheetText.Contains("camera follows Player", StringComparison.Ordinal),
    "the hero's sheet makes the camera follow the player from the shot the scene authored");
Check(File.ReadAllText("Content/scenes/RPG_Temp.scene").Contains("\"Name\": \"weapon_spawn\"", StringComparison.Ordinal),
    "RPG_Temp carries the `weapon_spawn` empty beside the hero that the cast snaps the sphere to");
// The hover read: a panel actor the bridge draws the amber box through. Without it the hover
// still works, it just has nothing to draw on, which is why the scene is checked here.
string heroSceneText = File.ReadAllText("Content/scenes/RPG_Temp.scene");
int hoverBoxAt = heroSceneText.IndexOf("\"Name\": \"HoverBox\"", StringComparison.Ordinal);
Check(hoverBoxAt >= 0 &&
      heroSceneText.IndexOf("Game.SelectionBoxPanel", hoverBoxAt, StringComparison.Ordinal) > hoverBoxAt,
    "RPG_Temp authors the `HoverBox` panel (control type SelectionBoxPanel) the hover read draws through");
// The scene's guards are `Orc` and `Sleleton`, and names are exact: a sheet that says `Enemy`
// matches no actor here, so every line under that word silently did nothing and only the bare
// `goto there` walk ran — which is what walked the hero onto the guard's own pivot.
string[] heroGuardNames = { "Orc", "Sleleton" };
// Task 37 E5: the swing spends `my MeleeDamage` (derived from Strength) instead of a literal, so
// a rolled attribute changes real damage. The amount is a `my` value node, not `spec.Number`.
bool SpendsMeleeDamage(ActionSpec line) =>
    line.AmountNode is VariableValue meleeAmount && meleeAmount.Owner == "my" &&
    meleeAmount.Name == "MeleeDamage";
ActionSpec boxHit = heroPropLines.FirstOrDefault(line => line.Verb == ActionVerb.Damage &&
    heroGuardNames.Any(name => line.Thing == "nearest " + name) && SpendsMeleeDamage(line));
Check(HeroHas(ActionVerb.Show, "weapon_hitbox") && HeroHas(ActionVerb.Hide, "weapon_hitbox") &&
      boxHit != null && boxHit.Type == "steel",
    "the box is unhidden, lands `my MeleeDamage` steel on a guard the scene really names and is hidden again after the `wait`");
// The hit and the swing sit in one block under the same two conditions: a plain move
// click leaves nothing armed, and an armed click that stops short neither hits nor shows the
// box. `ConditionsBefore` is the gate a line actually sits under — the condition lines above it
// in its own event.
List<string> ConditionsBefore(EventNode swingEvent, Func<ActionSpec, bool> match)
{
    var gates = new List<string>();
    foreach (BodyLineNode swingLine in swingEvent.Body)
    {
        if (swingLine.IsCondition)
        {
            gates.Add(string.Join(" ", swingLine.Words.Select(word => word.Text)));
            continue;
        }
        if (swingLine.Statement is RawActionNode swingRaw &&
            match(ActionWords.Parse(swingRaw.Words, _ => { })))
            return gates;
    }
    return null;
}
int boxShownAt = heroSheetText.IndexOf("show weapon_hitbox", StringComparison.Ordinal);
int boxSoundAt = heroSheetText.IndexOf("play sound \"swing\"", StringComparison.Ordinal);
int boxWaitAt = heroSheetText.IndexOf("wait 0.2 seconds", StringComparison.Ordinal);
// `when me appears` hides both props up front, so the swing's hide is the *last* one.
int boxHiddenAt = heroSheetText.LastIndexOf("hide weapon_hitbox", StringComparison.Ordinal);
Check(boxShownAt >= 0 && boxShownAt < boxSoundAt && boxSoundAt < boxWaitAt && boxWaitAt < boxHiddenAt,
    "one swing reads show -> sound -> hold 0.2 s -> hide, so the box always goes away again");
string LineText(BodyLineNode line) =>
    string.Join(" ", line.Words.Select(word => word.Text));
// Each guard is handled by name. A click arms the swing, remembers which guard it landed on
// (`my TargetGuard`, because the later retick and strike blocks cannot see the click's `other`),
// cancels the bare `goto there` the walking click issued in the same frame, and replaces it with a
// walk that ends 70 cm out: the click point sits on the guard's own body and nothing in this scene
// separates the two capsules (every body collider is a trigger). The hold block stops at the same
// 70 and swings there, and the retick asks the same distance the other way round, so the two polls
// cannot fight — out of reach he closes in, in reach he plants his feet.
foreach (string guardName in heroGuardNames)
{
    string walkThing = "nearest " + guardName;
    EventNode guardHoldBlock = rpgHeroProgram.Events.FirstOrDefault(heroEvent =>
        heroEvent.Body.Any(heroLine => heroLine.IsCondition &&
            LineText(heroLine) == $"me is near {guardName} by 70"));
    List<string> hitGates = guardHoldBlock == null ? null : ConditionsBefore(guardHoldBlock,
        line => line.Verb == ActionVerb.Damage && line.Thing == walkThing && SpendsMeleeDamage(line));
    List<string> swingGates = guardHoldBlock == null ? null : ConditionsBefore(guardHoldBlock,
        line => line.Verb == ActionVerb.Show && line.Thing == "weapon_hitbox");
    Func<List<string>, bool> armedAndInReach = gates => gates != null &&
        gates.Any(gate => gate.Contains("SwingWanted", StringComparison.Ordinal)) &&
        gates.Any(gate => gate.Contains("TargetGuard", StringComparison.Ordinal)) &&
        gates.Any(gate => gate.Contains("near " + guardName + " by 70", StringComparison.Ordinal));
    Check(armedAndInReach(hitGates),
        $"the `my MeleeDamage` steel on `{walkThing}` is gated by the armed click, the remembered guard and reach at once");
    Check(armedAndInReach(swingGates),
        $"the swing's box shares the `{guardName}` hit gate, so walking to empty floor never flashes it");

    EventNode guardClickBlock = rpgHeroProgram.Events.FirstOrDefault(heroEvent =>
        heroEvent.Trigger.Count == 3 && heroEvent.Trigger[0].Text == guardName &&
        heroEvent.Trigger[1].Text == "is" && heroEvent.Trigger[2].Text == "clicked");
    List<string> guardClickLines = guardClickBlock?.Body
        .Where(heroLine => !heroLine.IsCondition)
        .Select(LineText)
        .ToList();
    Check(guardClickBlock != null &&
          guardClickBlock.Body.Any(heroLine => heroLine.IsCondition && LineText(heroLine) == "unless Left Shift is held") &&
          guardClickLines.Contains("set my SwingWanted to 1") &&
          guardClickLines.Any(text => text.Contains("TargetGuard", StringComparison.Ordinal)) &&
          guardClickLines.Contains("stop moving") &&
          guardClickLines.Contains($"goto {walkThing} by 70 facing forward"),
        $"a click on `{guardName}` arms the swing, cancels the bare click-walk and re-issues it 70 cm short");

    ActionSpec guardWalkInSpec = heroPropLines.FirstOrDefault(line => line.Verb == ActionVerb.Goto &&
        line.Thing == walkThing);
    Check(guardWalkInSpec != null && guardWalkInSpec.HasStopBy &&
          Math.Abs(guardWalkInSpec.StopBy - 70) < 1e-9 && guardWalkInSpec.FaceForward,
        $"the walk to `{guardName}` ends 70 cm short because the `goto` says `by 70`, so no poll lag can walk the hero into him");

    List<string> guardHoldLines = guardHoldBlock?.Body
        .Where(heroLine => !heroLine.IsCondition)
        .Select(LineText)
        .ToList();
    Check(guardHoldBlock != null &&
          guardHoldBlock.Body.Any(heroLine => heroLine.IsCondition &&
              LineText(heroLine).Contains("TargetGuard", StringComparison.Ordinal)) &&
          guardHoldLines.Contains("stop moving") &&
          guardHoldLines.Contains($"look at {walkThing}"),
        $"`{guardName}` holds 70 cm off: `stop moving` and `look at {walkThing}` run in reach");

    bool guardRetick = rpgHeroProgram.Events.Any(heroEvent =>
        TriggerClassifier.Classify(heroEvent).Kind == TriggerKind.Every &&
        heroEvent.Body.Any(heroLine => heroLine.IsCondition &&
            LineText(heroLine) == $"me is not near {guardName} by 70") &&
        heroEvent.Body.Any(heroLine => !heroLine.IsCondition &&
            LineText(heroLine) == $"goto {walkThing} by 70 facing forward"));
    Check(guardRetick,
        $"the armed retick walks back to `{guardName}` while out of reach, asking the same 70 the hold asks");
}
EventNode heroClickBlock = rpgHeroProgram.Events.FirstOrDefault(heroEvent =>
    heroEvent.Trigger.Count == 4 && heroEvent.Trigger[0].Text == "Left" &&
    heroEvent.Trigger[1].Text == "Mouse" && heroEvent.Trigger[3].Text == "pressed");
List<string> heroClickLines = heroClickBlock?.Body
    .Where(heroLine => !heroLine.IsCondition)
    .Select(LineText)
    .Where(text => text.Length > 0)
    .ToList();
Check(heroClickLines != null && heroClickLines.Count >= 2 &&
      heroClickLines[0] == "set my SwingWanted to 0" &&
      heroClickLines[1] == "goto there facing forward",
    "every left click clears the arm before it walks, so only an enemy click leaves a swing armed");
// ...and `show` / `hide weapon_hitbox` must sit under the *same* condition block: `wait` carries
// the gate of its condition block, so a `hide` under a different gate is skipped and the box
// stays on screen.
bool boxGatedTogether = false;
foreach (EventNode boxEvent in rpgHeroProgram.Events)
{
    int boxConditions = 0;
    int boxShowGate = -1;
    int boxHideGate = -1;
    foreach (BodyLineNode boxLine in boxEvent.Body)
    {
        if (boxLine.IsCondition)
        {
            boxConditions++;
            continue;
        }
        if (boxLine.Statement is RawActionNode boxRaw)
        {
            ActionSpec boxSpec = ActionWords.Parse(boxRaw.Words, _ => { });
            if (boxSpec.Thing != "weapon_hitbox")
                continue;
            if (boxSpec.Verb == ActionVerb.Show && boxShowGate < 0)
                boxShowGate = boxConditions;
            else if (boxSpec.Verb == ActionVerb.Hide && boxHideGate < 0)
                boxHideGate = boxConditions;
        }
    }
    if (boxShowGate > 0 && boxShowGate == boxHideGate)
        boxGatedTogether = true;
}
Check(boxGatedTogether,
    "`show` and `hide weapon_hitbox` sit under the same condition block, so the `wait` cannot skip the hide");
// The spell is aimed, not homing: the sphere snaps onto the weapon_spawn empty and then flies to
// the clicked point (`there`), and the fire burns around that point — so a click on empty floor
// spends the mana and hurts nobody.
ActionSpec spellSpawn = heroPropLines.FirstOrDefault(line => line.Verb == ActionVerb.Tween &&
    line.Thing == "weapon_spell" && line.TweenTarget == "weapon_spawn" && line.Duration <= 0);
ActionSpec spellThrow = heroPropLines.FirstOrDefault(line => line.Verb == ActionVerb.Tween &&
    line.Thing == "weapon_spell" && line.TweenTarget == "there");
Check(HeroHas(ActionVerb.Show, "weapon_spell") && HeroHas(ActionVerb.Hide, "weapon_spell") &&
      spellSpawn != null && spellThrow != null && spellThrow.TweenProperty == TweenKind.Position &&
      heroPropLines.All(line => !(line.Verb == ActionVerb.Tween && line.Thing == "weapon_spell" &&
                                  (line.TweenTarget == "Enemy" || line.TweenTarget == "Player"))),
    "the sphere leaves the `weapon_spawn` empty and flies to the clicked point (`there`), not at an actor");
ActionSpec spellHit = heroPropLines.FirstOrDefault(line => line.Verb == ActionVerb.DamageArea &&
    line.Thing == "there" && Math.Abs(line.Number - 15) < 1e-9);
Check(spellHit != null && spellHit.Type == "fire" && spellHit.Radius > 0 &&
      heroSheetText.Contains("add -20 to my Mana", StringComparison.Ordinal),
    "the cast burns 15 fire around the landing point (aimed at empty floor it hurts nobody) and spends 20 mana");
// The right button also carries a default move order; the cast stops the hero first, so the body
// stays put and the shot is only ever aimed at the cursor.
int castGateAt = heroSheetText.IndexOf("unless my Mana is lower than 20", StringComparison.Ordinal);
int castSpendAt = heroSheetText.IndexOf("add -20 to my Mana", StringComparison.Ordinal);
int castStopAt = castGateAt < 0 ? -1 : heroSheetText.IndexOf("\n  stop\n", castGateAt, StringComparison.Ordinal);
Check(castStopAt > castGateAt && castStopAt < castSpendAt,
    "the cast stops the hero before spending, so the right click's move order cannot walk him at the cursor");
// Shift + left click is the stand attack: the click that walks without the modifier swings from
// where the hero stands with it. `Left Shift is held` is a condition on both blocks, so the
// modifier is read on the click's own frame instead of a remembered flag.
EventNode heroStandBlock = rpgHeroProgram.Events.FirstOrDefault(heroEvent =>
    heroEvent.Trigger.Count == 4 && heroEvent.Trigger[0].Text == "Left" &&
    heroEvent.Trigger[1].Text == "Mouse" && heroEvent.Trigger[3].Text == "pressed" &&
    heroEvent.Body.Any(heroLine => heroLine.IsCondition && LineText(heroLine) == "Left Shift is held"));
List<string> heroStandLines = heroStandBlock?.Body
    .Where(heroLine => !heroLine.IsCondition)
    .Select(LineText)
    .ToList();
Check(heroStandBlock != null && heroStandLines.Contains("stop") &&
      heroStandLines.All(text => !text.StartsWith("goto ", StringComparison.Ordinal)),
    "shift-click swings on the spot: the block stops the hero and never issues `goto there`");
// The damage is a shift block of its own: `if` gates everything under it in the same block, so a
// reach check in the swing block would have swallowed `show` and the sound too — a shift-click
// out of reach then looked like a dead button (see the box check below).
List<string> standHitGates = null;
foreach (EventNode standGatedEvent in rpgHeroProgram.Events)
{
    if (!standGatedEvent.Body.Any(standLine =>
            standLine.IsCondition && LineText(standLine) == "Left Shift is held"))
        continue;
    standHitGates = standHitGates ?? ConditionsBefore(standGatedEvent,
        line => line.Verb == ActionVerb.DamageArea && line.Thing == "weapon_hitbox");
}
Check(standHitGates != null &&
      standHitGates.Any(gate => gate.Contains("Left Shift is held", StringComparison.Ordinal)),
    "the stand attack lands through the front-mounted `weapon_hitbox` — the box is the reach, so it needs no actor name");
// The swing itself is not gated by reach: the box shows on every shift-click, so a whiff reads as
// a swing rather than a dead button. A stand attack that never turns would swing at whatever the
// hero already faced, so the block turns the body onto the clicked point first.
int standTurnAt = heroStandLines?.IndexOf("look at there") ?? -1;
int standSwingAt = heroStandLines?.IndexOf("show weapon_hitbox") ?? -1;
Check(standTurnAt >= 0 && standSwingAt > standTurnAt,
    "shift-click turns the body onto the clicked point (`look at there`) before it swings");
Check(heroStandBlock != null &&
      !ConditionsBefore(heroStandBlock, line => line.Verb == ActionVerb.Show &&
          line.Thing == "weapon_hitbox")!.Any(gate => gate.Contains("near Enemy", StringComparison.Ordinal)),
    "the stand attack's box is not reach-gated, so an out-of-reach swing still shows the hitbox");
Check(heroClickBlock != null && heroClickBlock.Body.Any(heroLine => heroLine.IsCondition &&
        LineText(heroLine) == "unless Left Shift is held"),
    "the walking click stands aside while `Left Shift` is held, so one click is either a walk or a swing");
bool everyGuardClickStandsAside = heroGuardNames.All(guardName =>
    rpgHeroProgram.Events.Any(heroEvent =>
        heroEvent.Trigger.Count == 3 && heroEvent.Trigger[0].Text == guardName &&
        heroEvent.Trigger[2].Text == "clicked" &&
        heroEvent.Body.Any(heroLine => heroLine.IsCondition && LineText(heroLine) == "unless Left Shift is held")));
Check(everyGuardClickStandsAside,
    "a shift-click on a guard arms no walk, so the stand attack leaves nothing to spend on arrival");

// ------------------------------------------------------------------
// Task 37 F14: a rolled item keeps its affixes across a save and a reload
// ------------------------------------------------------------------
var itemSaveWorld = new FakeWorld();
var itemSaveRuntime = FreshEngine(itemSaveWorld);
var itemSaveHero = new FakeActor("Hero");
var f14WornRing = new FakeActor("Fiery Ring");
var f14WornCharm = new FakeActor("Strong Charm");
var f14CarriedRing = new FakeActor("Mana Ring");
foreach (FakeActor item in new[] { itemSaveHero, f14WornRing, f14WornCharm, f14CarriedRing })
    itemSaveWorld.AddActor(item);
itemSaveRuntime.AddSheet(itemSaveHero, parser.Parse("when game starts\n  set Ready to 1\n"), "Hero");
HealthManager.Set(itemSaveRuntime.Variables, itemSaveHero, "MaxHealth", 100);
HealthManager.Set(itemSaveRuntime.Variables, itemSaveHero, "Health", 100);
itemSaveRuntime.Levels.Resume("Level1", 1, 0, 0, itemSaveRuntime.Variables);

var wornRingRoll = new ItemRoll { Base = "Ring", Rarity = "Rare", ItemLevel = 12, DisplayName = "Fiery Ring" };
wornRingRoll.Stats.Add(new ItemStat("FireResist", 10));
wornRingRoll.AffixNames.Add("Fiery");
var wornCharmRoll = new ItemRoll { Base = "Charm", Rarity = "Magic", ItemLevel = 6, DisplayName = "Strong Charm" };
wornCharmRoll.Stats.Add(new ItemStat("Strength", 4));
var carriedRingRoll = new ItemRoll { Base = "Ring", Rarity = "Magic", ItemLevel = 3, DisplayName = "Mana Ring" };
carriedRingRoll.Stats.Add(new ItemStat("MaxMana", 20));

itemSaveRuntime.Affixes.Stamp(f14WornRing, wornRingRoll);
itemSaveRuntime.BagAdd(itemSaveHero, "Ring", f14WornRing);
itemSaveRuntime.EquipFromBag(itemSaveHero, "Ring");
itemSaveRuntime.Affixes.Stamp(f14WornCharm, wornCharmRoll);
itemSaveRuntime.BagAdd(itemSaveHero, "Charm", f14WornCharm);
itemSaveRuntime.EquipFromBag(itemSaveHero, "Charm");
itemSaveRuntime.Affixes.Stamp(f14CarriedRing, carriedRingRoll);
itemSaveRuntime.BagAdd(itemSaveHero, "Ring", f14CarriedRing);

SaveData itemSave = SaveSnapshot.Capture(itemSaveRuntime, new SaveScene { Name = "Level1" });
SaveActor savedItemHero = null;
foreach (SaveActor entry in itemSave.Actors)
    if (entry.Actor == "Hero")
        savedItemHero = entry;
Check(itemSave.Items.Count == 3 && itemSave.Items[0].Actor == "Fiery Ring" &&
      itemSave.Items[1].Actor == "Mana Ring" && itemSave.Items[2].Actor == "Strong Charm",
    "a save keeps one record per rolled item, sorted by actor name");
SaveItemRoll savedWornRing = itemSave.Items[0];
Check(savedWornRing.Base == "Ring" && savedWornRing.Rarity == "Rare" &&
      savedWornRing.ItemLevel == 12 && savedWornRing.DisplayName == "Fiery Ring" &&
      savedWornRing.Stats.Count == 1 && savedWornRing.Stats[0].Stat == "FireResist" &&
      Math.Abs(savedWornRing.Stats[0].Value - 10) < 1e-9 &&
      savedWornRing.Affixes.Count == 1 && savedWornRing.Affixes[0] == "Fiery",
    "a roll record keeps its base, rarity, item level, display name, stats and affixes");
Check(savedWornRing.WornBy == "Hero" && savedWornRing.WornName == "Ring",
    "a worn item records who wore it and under which bag name");
Check(savedItemHero != null &&
      savedItemHero.Variables.Exists(v => v.Name == "FireResist" && Math.Abs(v.Number - 10) < 1e-9) &&
      savedItemHero.Variables.Exists(v => v.Name == "Strength" && Math.Abs(v.Number - 4) < 1e-9),
    "the wearer's saved variables already carry the affix stats the items added");
SaveBagEntry savedBagRing = savedItemHero?.Bag.Find(entry => entry.Thing == "Ring");
Check(savedBagRing != null && savedBagRing.Count == 1 && savedBagRing.Instances.Count == 1 &&
      savedBagRing.Instances[0] == "Mana Ring",
    "a bag entry names the carried instance, so the rolled ring in the bag comes back as itself");

string firstItemSave = SaveFile.Serialize(itemSave);

// A load into a fresh world with fresh actors of the same names: the scene reload brings new
// instances, and the save has to give each its own roll without re-applying the stats.
var itemLoadWorld = new FakeWorld();
var itemLoadRuntime = FreshEngine(itemLoadWorld);
var itemLoadHero = new FakeActor("Hero");
var itemLoadRing = new FakeActor("Fiery Ring");
var itemLoadCharm = new FakeActor("Strong Charm");
var itemLoadCarriedRing = new FakeActor("Mana Ring");
foreach (FakeActor item in new[] { itemLoadHero, itemLoadRing, itemLoadCharm, itemLoadCarriedRing })
    itemLoadWorld.AddActor(item);
var itemLookup = new Dictionary<string, object>
{
    ["Hero"] = itemLoadHero,
    ["Fiery Ring"] = itemLoadRing,
    ["Strong Charm"] = itemLoadCharm,
    ["Mana Ring"] = itemLoadCarriedRing,
};
bool itemSceneReloaded = false;
bool itemLoaded = SaveSnapshot.Load(itemLoadRuntime, itemSave,
    name =>
    {
        itemSceneReloaded = true;
        itemLoadRuntime.AddSheet(itemLoadHero, parser.Parse("when game starts\n  set Ready to 1\n"), "Hero");
        return name == "Level1";
    },
    null, null,
    name => itemLookup.TryGetValue(name, out object found) ? found : null);
Check(itemLoaded && itemSceneReloaded, "a save with rolled items loads after the scene reloads");
Check(Math.Abs(itemLoadRuntime.Variables.GetLocal(itemLoadHero, "FireResist").AsNumber() - 10) < 1e-9 &&
      Math.Abs(itemLoadRuntime.Variables.GetLocal(itemLoadHero, "Strength").AsNumber() - 4) < 1e-9,
    "restoring a worn roll does not double its stats (10 fire resist and 4 strength, not 20 and 8)");
Check(itemLoadRuntime.Affixes.HasRoll(itemLoadRing) && itemLoadRuntime.Affixes.HasRoll(itemLoadCharm) &&
      itemLoadRuntime.Affixes.HasRoll(itemLoadCarriedRing),
    "every rolled instance gets its own roll back");
Check(ReferenceEquals(itemLoadRuntime.Affixes.WornActor(itemLoadHero, "Ring"), itemLoadRing) &&
      ReferenceEquals(itemLoadRuntime.Affixes.WearerOf(itemLoadCharm), itemLoadHero),
    "a worn item is still worn by the same actor, keyed by the restored instance");
Check(itemLoadRuntime.BagCount(itemLoadHero, "Ring") == 1,
    "the carried ring is back in the bag exactly once");

string secondItemSave = SaveFile.Serialize(SaveSnapshot.Capture(itemLoadRuntime, new SaveScene { Name = "Level1" }));
Check(firstItemSave == secondItemSave, "save -> load -> save is byte-stable for worn and carried rolled items");

Check(itemLoadRuntime.TakeBagItem(itemLoadHero, "Ring", out object itemLoadTaken) &&
      ReferenceEquals(itemLoadTaken, itemLoadCarriedRing),
    "taking the carried ring out of the bag returns the rolled instance, not just an actor called Ring");
itemLoadRuntime.UnequipItem(itemLoadHero, "Ring");
itemLoadRuntime.UnequipItem(itemLoadHero, "Charm");
Check(Math.Abs(itemLoadRuntime.Variables.GetLocal(itemLoadHero, "FireResist").AsNumber()) < 1e-9 &&
      Math.Abs(itemLoadRuntime.Variables.GetLocal(itemLoadHero, "Strength").AsNumber()) < 1e-9,
    "unequipping a restored ring takes back exactly what its roll added (back to 0, never below)");

// ------------------------------------------------------------------
// Task 37 F15: the damage-number list is data-toggled and ages on its own
// ------------------------------------------------------------------
var numberState = new EventVariables();
var numberList = new DamageNumbers();
numberList.Add(numberState, 20, 1, 2, 3);
Check(numberList.Live.Count == 0,
    "damage numbers stay off until a sheet sets `DamageNumbers`, so no existing scene changes");

numberState.SetGlobal("DamageNumbers", ValueBox.OfNumber(1));
numberList.Add(numberState, 12.6, 4, 5, 6);
numberList.Add(numberState, 40, 0, 0, 0, true);
Check(numberList.Enabled && numberList.Live.Count == 2,
    "`set DamageNumbers to 1` turns the list on and a real hit pops one number");
Check(numberList.Live[0].Text == "13" && Math.Abs(numberList.Live[0].X - 4) < 1e-9 &&
      Math.Abs(numberList.Live[0].Y - 5) < 1e-9 && Math.Abs(numberList.Live[0].Z - 6) < 1e-9,
    "a number keeps the spot the hit landed at and reads as a whole number (12.6 shows 13)");
Check(numberList.Live[1].Critical && !numberList.Live[0].Critical,
    "a crit's number is flagged so the painter can tint it");

numberList.Step(0.25);
DamageNumber agedNumber = numberList.Live[0];
Check(Math.Abs(agedNumber.Alpha - (1 - 0.25 / DamageNumbers.DefaultLifetime)) < 1e-9 &&
      Math.Abs(agedNumber.RiseOffset - DamageNumbers.DefaultRise * (0.25 / DamageNumbers.DefaultLifetime)) < 1e-9,
    "a number fades and drifts up over its life");
numberList.Step(-1);
Check(Math.Abs(numberList.Live[0].Age - 0.25) < 1e-9,
    "a negative delta (a hitched frame) never rewinds a fade");
numberList.Step(DamageNumbers.DefaultLifetime);
Check(numberList.Live.Count == 0, "a number disappears on its own once its life is spent");

numberState.SetGlobal("DamageNumberLifetime", ValueBox.OfNumber(0.5));
numberState.SetGlobal("DamageNumberRise", ValueBox.OfNumber(10));
numberList.Add(numberState, 5, 0, 0, 0);
Check(Math.Abs(numberList.Live[0].Lifetime - 0.5) < 1e-9 && Math.Abs(numberList.Live[0].Rise - 10) < 1e-9,
    "the sheet's `DamageNumberLifetime` and `DamageNumberRise` decide how one behaves");
numberList.Clear();
Check(numberList.Live.Count == 0, "the list can be emptied (a scene unload or a load does)");

numberState.SetGlobal("DamageNumberLifetime", ValueBox.OfNumber(0));
numberList.Add(numberState, 5, 0, 0, 0);
Check(Math.Abs(numberList.Live[0].Lifetime - DamageNumbers.DefaultLifetime) < 1e-9,
    "a lifetime of 0 falls back to the default instead of making an invisible number");

numberList.Clear();
for (int i = 0; i < 40; i++)
    numberList.Add(numberState, i + 1, 0, 0, 0);
Check(numberList.Live.Count == DamageNumbers.MaxLive &&
      Math.Abs(numberList.Live[DamageNumbers.MaxLive - 1].Amount - 40) < 1e-9,
    "a busy fight is capped at the pool size, dropping the oldest number first");

Check(DamageNumbers.Labels(numberState).Length == 0,
    "a project that authors no `DamageNumberLabels` has no pool to paint on");
numberState.SetGlobal("DamageNumberLabels", ValueBox.OfText("Damage1, Damage2 , Damage3"));
CheckStrings("Damage1, Damage2, Damage3", string.Join(", ", DamageNumbers.Labels(numberState)),
    "the label pool is a comma list, trimmed and with blanks dropped");
numberList.Clear();
numberList.Step(1);
Check(numberList.Live.Count == 0, "stepping an empty list paints nothing");

// ------------------------------------------------------------------
// Task 9 E1: the melee bundle is weapon data plus two sheets
// ------------------------------------------------------------------
WeaponData.LoadData(parser.Parse(File.ReadAllText("Source/Game/GameFiles/WeaponData.events")));
WeaponData.TryGet(null, "Sword", out WeaponStats meleeSword);
WeaponData.TryGet(null, "Axe", out WeaponStats meleeAxe);
Check(meleeSword != null && meleeSword.Bullet == "" && Math.Abs(meleeSword.Damage - 12) < 1e-9 &&
      Math.Abs(meleeSword.FireRate - 0.6) < 1e-9 && Math.Abs(meleeSword.Knockback - 60) < 1e-9 &&
      Math.Abs(meleeSword.AmmoPerShot) < 1e-9,
    "the Sword row is melee: an empty `Bullet`, 12 damage, 0.6 s swings, no ammo spent");
Check(meleeAxe != null && meleeAxe.Bullet == "" && Math.Abs(meleeAxe.Damage - 20) < 1e-9 &&
      Math.Abs(meleeAxe.FireRate - 1.1) < 1e-9 && Math.Abs(meleeAxe.Knockback - 90) < 1e-9,
    "the Axe row is the heavier, slower melee weapon, with the same empty-bullet marker");

var meleeProgram = parser.Parse(File.ReadAllText("Source/Game/GameFiles/Melee.events"));
Check(meleeProgram.Events.Count > 0, "Melee.events parses (the player's melee bundle sheet)");
int meleeSteelHits = 0;
double meleeSwordDamage = 0;
double meleeAxeDamage = 0;
foreach (EventNode meleeEvent in meleeProgram.Events)
{
    foreach (BodyLineNode meleeLine in meleeEvent.Body)
    {
        if (meleeLine.IsCondition || !(meleeLine.Statement is RawActionNode meleeRaw))
            continue;
        ActionSpec meleeSpec = ActionWords.Parse(meleeRaw.Words, _ => { });
        if (meleeSpec.Verb != ActionVerb.Damage)
            continue;
        meleeSteelHits++;
        if (Math.Abs(meleeSpec.Number - 12) < 1e-9)
            meleeSwordDamage = meleeSpec.Number;
        if (Math.Abs(meleeSpec.Number - 20) < 1e-9)
            meleeAxeDamage = meleeSpec.Number;
        CheckStrings("nearest Enemy", meleeSpec.Thing,
            "a melee swing aims at `nearest Enemy` rather than a fixed actor");
        CheckStrings("steel", meleeSpec.Type, "a melee swing is a typed hit (`steel`), not a raw health write");
    }
}
Check(meleeSteelHits == 2 && Math.Abs(meleeSwordDamage - 12) < 1e-9 && Math.Abs(meleeAxeDamage - 20) < 1e-9,
    "the sheet carries one sword swing (12) and one axe swing (20)");

// The reach gate and the weapon gate, played headlessly. Only the two melee words and the
// sound cross into the bridge, so a stand-in plays those the way FlaxActions would.
var meleeWorld = new FakeWorld();
var meleeRuntime = FreshEngine(meleeWorld);
var meleePlayer = new FakeActor("Player");
var meleeEnemy = new FakeActor("Enemy");
meleeWorld.AddActor(meleePlayer);
meleeWorld.AddActor(meleeEnemy);
meleeWorld.SetDistance(meleePlayer, meleeEnemy, 3);
meleeRuntime.AddSheet(meleePlayer, meleeProgram);
meleeRuntime.AddSheet(meleeEnemy,
    parser.Parse(File.ReadAllText("Source/Game/GameFiles/Melee_Target.events")));
int meleeSwingsHeard = 0;
meleeRuntime.OnRawAction = (context, words) =>
{
    ActionSpec spec = ActionWords.Parse(words, _ => { });
    if (spec.Verb == ActionVerb.Damage)
    {
        object victim = string.Equals(spec.Thing, "nearest Enemy", StringComparison.OrdinalIgnoreCase)
            ? meleeEnemy
            : meleeRuntime.FindNamedActor(spec.Thing);
        Combat.Apply(context.Variables, context.Me, victim, spec.Number, spec.Type);
    }
    else if (spec.Verb == ActionVerb.PlaySound)
    {
        meleeSwingsHeard++;
    }
};
meleeRuntime.SessionStarted();
meleeRuntime.Tick(0);
CheckStrings("Sword", meleeRuntime.Variables.GetLocal(meleePlayer, "Weapon").AsText(),
    "`me appears` gives the bundle its default weapon, so `weapon is \"Sword\"` passes on the first swing");
Check(Math.Abs(meleeRuntime.Variables.GetLocal(meleeEnemy, "Health").AsNumber() - 60) < 1e-9,
    "the target sheet gives the dummy 60 health");

meleeRuntime.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Left Mouse" });
meleeRuntime.Tick(1);
Check(Math.Abs(meleeRuntime.Variables.GetLocal(meleeEnemy, "Health").AsNumber() - 48) < 1e-9 &&
      meleeSwingsHeard == 1,
    "a sword swing inside 6 units lands 12 steel and plays the swing sound");

meleeWorld.SetDistance(meleePlayer, meleeEnemy, 20);
meleeRuntime.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Left Mouse" });
meleeRuntime.Tick(2);
Check(Math.Abs(meleeRuntime.Variables.GetLocal(meleeEnemy, "Health").AsNumber() - 48) < 1e-9 &&
      meleeSwingsHeard == 1,
    "the same swing does nothing outside the 6-unit reach — no damage, no sound");

meleeWorld.SetDistance(meleePlayer, meleeEnemy, 4);
meleeRuntime.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "2" });
meleeRuntime.Tick(3);
meleeRuntime.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Left Mouse" });
meleeRuntime.Tick(4);
CheckStrings("Axe", meleeRuntime.Variables.GetLocal(meleePlayer, "Weapon").AsText(),
    "pressing 2 swaps the held weapon to the Axe");
Check(Math.Abs(meleeRuntime.Variables.GetLocal(meleeEnemy, "Health").AsNumber() - 28) < 1e-9,
    "the axe's 20 steel lands where the sword's 12 did, inside its own reach");

meleeRuntime.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "3" });
meleeRuntime.Tick(5);
meleeRuntime.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Left Mouse" });
meleeRuntime.Tick(6);
CheckStrings("Pistol", meleeRuntime.Variables.GetLocal(meleePlayer, "Weapon").AsText(),
    "pressing 3 goes back to the Pistol, which the ranged branch reads");
Check(Math.Abs(meleeRuntime.Variables.GetLocal(meleeEnemy, "Health").AsNumber() - 28) < 1e-9,
    "holding the Pistol disables the melee swings instead of firing a sword at range");

// ------------------------------------------------------------------
// Task 9 E2: mana, regeneration and a potion that cannot overfill
// ------------------------------------------------------------------
var manaRuntime = FreshEngine(new FakeWorld());
var manaPlayer = new FakeActor("Player");
manaRuntime.AddSheet(manaPlayer, parser.Parse(File.ReadAllText("Source/Game/GameFiles/Mana.events")));
manaRuntime.SessionStarted();
manaRuntime.Tick(0);
Check(Math.Abs(manaRuntime.Variables.GetLocal(manaPlayer, "MaxMana").AsNumber() - 100) < 1e-9 &&
      Math.Abs(manaRuntime.Variables.GetLocal(manaPlayer, "Mana").AsNumber() - 100) < 1e-9,
    "`me appears` gives the player a full 100-point mana pool");

manaRuntime.Variables.SetLocal(manaPlayer, "Mana", ValueBox.OfNumber(50));
manaRuntime.Tick(1.5);
Check(Math.Abs(manaRuntime.Variables.GetLocal(manaPlayer, "Mana").AsNumber() - 51) < 1e-9,
    "one point a second comes back while the pool is below its cap");

manaRuntime.BagAdd(manaPlayer, "ManaPotion");
manaRuntime.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
manaRuntime.Tick(1.5);
Check(Math.Abs(manaRuntime.Variables.GetLocal(manaPlayer, "Mana").AsNumber() - 91) < 1e-9 &&
      !manaRuntime.BagHas(manaPlayer, "ManaPotion"),
    "drinking a potion spends it and adds its 40 mana");

manaRuntime.BagAdd(manaPlayer, "ManaPotion");
manaRuntime.Variables.SetLocal(manaPlayer, "Mana", ValueBox.OfNumber(95));
manaRuntime.RaisePushAll(new PushSignal { Kind = TriggerKind.KeyPressed, Name = "Q" });
manaRuntime.Tick(1.5);
Check(Math.Abs(manaRuntime.Variables.GetLocal(manaPlayer, "Mana").AsNumber() - 100) < 1e-9,
    "a potion at 95 fills to the 100 cap and never above it");
Check(manaRuntime.Variables.GetLocal(manaPlayer, "MaxMana").AsNumber() == 100,
    "drinking never changes the cap it is measured against");

// The clamp reads its own two variables: a comparison's right-hand `my <name>` is the
// acting sheet's value. It used to parse as a global called `my` (0), which made every
// `if my Mana is higher than my MaxMana` true — the bug this pool's clamp found.
var capEngine = FreshEngine(new FakeWorld());
var capPlayer = new FakeActor("Player");
capEngine.AddSheet(capPlayer, parser.Parse(@"when game starts
  set my Mana to 50
  set my MaxMana to 100
when every 1 seconds
  if my Mana is higher than my MaxMana
  add 1 to Over
when every 1 seconds
  if my MaxMana is higher than my Mana
  add 1 to Under"));
capEngine.SessionStarted();
capEngine.Tick(0);
capEngine.Tick(1.5);
Check(capEngine.Variables.GetGlobal("Over").AsNumber() == 0 &&
      capEngine.Variables.GetGlobal("Under").AsNumber() == 1,
    "a comparison's right-hand `my <variable>` reads the actor's own value, not a global");

// ------------------------------------------------------------------
// Task 37 E5: the four attributes an affix rolls actually feed the hero
// ------------------------------------------------------------------
// `ItemStats.Names` has accepted Strength / Dexterity / Vitality / Energy since F12, and
// `equip` writes a rolled one as an ordinary `my` value — so the only thing missing was a
// consumer. The hero sheet is that consumer, and its four `when my <attribute> changes` blocks
// are pure runtime lines: the suite runs them as written, with no copied arithmetic and no
// formula in C#. That is also the gear path, because a ring's affix arrives as a `my` write.
var attributeSheet = new ProgramFile();
foreach (EventNode attributeEvent in rpgHeroProgram.Events)
{
    if (attributeEvent.Trigger.Count >= 3 && attributeEvent.Trigger[0].Text == "my" &&
        !attributeEvent.FromBind && attributeEvent.Trigger[2].Text == "changes" &&
        (attributeEvent.Trigger[1].Text == "Strength" || attributeEvent.Trigger[1].Text == "Dexterity" ||
         attributeEvent.Trigger[1].Text == "Vitality" || attributeEvent.Trigger[1].Text == "Energy"))
        attributeSheet.Events.Add(attributeEvent);
}
Check(attributeSheet.Events.Count == 4,
    "the hero sheet derives health, mana, crit and melee damage from all four attributes (E5)");
Check(heroSheetText.Contains("set my MaxHealth to 90 + my Vitality * 5", StringComparison.Ordinal) &&
      heroSheetText.Contains("set my MaxMana to 20 + my Energy * 10", StringComparison.Ordinal) &&
      heroSheetText.Contains("set my CritChance to 40 + my Dexterity", StringComparison.Ordinal) &&
      heroSheetText.Contains("set my Strength to 14", StringComparison.Ordinal),
    "`me appears` paints the same derived stats from the four attributes, so the first frame is not blank");

// `if` gates every line below it in the same block, so the threshold step must be the last
// statement of `me appears`: beside the other stats it would swallow the arm, the level, the
// weapon label, the camera follow and the potions for the sheet's own Strength 14.
EventNode appearBlock = rpgHeroProgram.Events.FirstOrDefault(heroEvent =>
    heroEvent.Trigger.Count == 2 && heroEvent.Trigger[0].Text == "me" &&
    heroEvent.Trigger[1].Text == "appears");
List<string> appearLines = appearBlock?.Body
    .Where(appearLine => !appearLine.IsCondition)
    .Select(LineText)
    .ToList();
Check(appearBlock != null &&
      appearBlock.Body.Any(appearLine => appearLine.IsCondition &&
          LineText(appearLine) == "if my Strength is higher than 15") &&
      appearLines.LastOrDefault() == "set my MeleeDamage to 18",
    "`me appears` ends on the Strength step, so Strength 14 cannot gate the level, weapon, camera or potions");
EventNode strengthWatcherBlock = rpgHeroProgram.Events.FirstOrDefault(heroEvent =>
    !heroEvent.FromBind && heroEvent.Trigger.Count == 3 && heroEvent.Trigger[0].Text == "my" &&
    heroEvent.Trigger[1].Text == "Strength" && heroEvent.Trigger[2].Text == "changes");
List<string> strengthWatcherLines = strengthWatcherBlock?.Body
    .Where(watcherLine => !watcherLine.IsCondition)
    .Select(LineText)
    .ToList();
Check(strengthWatcherLines != null &&
      strengthWatcherLines.LastOrDefault() == "set my MeleeDamage to 18",
    "the Strength watcher's `if` step is its last line too, so nothing is gated behind it");

var attributeRuntime = FreshEngine(new FakeWorld());
var attributeHero = new FakeActor("Player");
attributeRuntime.AddSheet(attributeHero, attributeSheet);
attributeRuntime.SessionStarted();
attributeRuntime.Tick(0); // the change watchers take their baseline here
attributeRuntime.Variables.SetLocal(attributeHero, "Vitality", ValueBox.OfNumber(6));
attributeRuntime.Variables.SetLocal(attributeHero, "Energy", ValueBox.OfNumber(8));
attributeRuntime.Variables.SetLocal(attributeHero, "Dexterity", ValueBox.OfNumber(10));
attributeRuntime.Variables.SetLocal(attributeHero, "Strength", ValueBox.OfNumber(14));
attributeRuntime.Tick(1);
Check(Math.Abs(attributeRuntime.Variables.GetLocal(attributeHero, "MeleeDamage").AsNumber() - 12) < 1e-9,
    "Strength 14 is under the threshold, so `my MeleeDamage` stays 12 steel");
Check(Math.Abs(attributeRuntime.Variables.GetLocal(attributeHero, "MaxHealth").AsNumber() - 120) < 1e-9 &&
      Math.Abs(attributeRuntime.Variables.GetLocal(attributeHero, "MaxMana").AsNumber() - 100) < 1e-9 &&
      Math.Abs(attributeRuntime.Variables.GetLocal(attributeHero, "CritChance").AsNumber() - 50) < 1e-9,
    "Vitality 6 / Energy 8 / Dexterity 10 become 120 MaxHealth, 100 MaxMana and 50% CritChance");

attributeRuntime.Variables.SetLocal(attributeHero, "Strength", ValueBox.OfNumber(17));
attributeRuntime.Tick(2);
Check(Math.Abs(attributeRuntime.Variables.GetLocal(attributeHero, "MeleeDamage").AsNumber() - 18) < 1e-9,
    "Strength 17 is above the threshold, so `my MeleeDamage` steps to 18 steel — the E5 done-when");

attributeRuntime.Variables.SetLocal(attributeHero, "Vitality", ValueBox.OfNumber(10));
attributeRuntime.Variables.SetLocal(attributeHero, "Energy", ValueBox.OfNumber(12));
attributeRuntime.Variables.SetLocal(attributeHero, "Dexterity", ValueBox.OfNumber(12));
attributeRuntime.Tick(3);
Check(Math.Abs(attributeRuntime.Variables.GetLocal(attributeHero, "MaxHealth").AsNumber() - 140) < 1e-9 &&
      Math.Abs(attributeRuntime.Variables.GetLocal(attributeHero, "MaxMana").AsNumber() - 140) < 1e-9 &&
      Math.Abs(attributeRuntime.Variables.GetLocal(attributeHero, "CritChance").AsNumber() - 52) < 1e-9,
    "a later change (the shape a rolled ring makes) re-derives all three stats on the spot");

EnemyTypes.LoadData(null);

// ------------------------------------------------------------------
// Task 37 E6: XP and levels — kill grants XP, threshold levels up,
// threshold never re-fires on the same pool.
// ------------------------------------------------------------------
// The hero sheet already carries this rule (parsed from disk at line 989+); here we run it
// headlessly to prove the loop: kills grant XP, the threshold fires once, XP resets, cap rises.
var xpEngine = FreshEngine(new FakeWorld());
var xpHero = new FakeActor("Hero");
var xpProgram = parser.Parse(@"when game starts
  set my Level to 1
  set my XP to 0
  set my MaxXP to 99
when EnemyKills changes
  add 25 to my XP
  if my XP is higher than my MaxXP
  set my Level to my Level + 1
  set my XP to 0
  set my MaxXP to my MaxXP + 50");
xpEngine.AddSheet(xpHero, xpProgram);
xpEngine.SessionStarted();
xpEngine.Tick(0);

// Four kills = 100 XP crosses the 99 threshold: level 1 -> 2.
for (int kill = 1; kill <= 4; kill++)
{
    xpEngine.Variables.SetGlobal("EnemyKills", ValueBox.OfNumber(kill));
    xpEngine.Tick(1);
}
Check(Math.Abs(xpEngine.Variables.GetLocal(xpHero, "Level").AsNumber() - 2) < 1e-9 &&
      Math.Abs(xpEngine.Variables.GetLocal(xpHero, "XP").AsNumber() - 0) < 1e-9 &&
      Math.Abs(xpEngine.Variables.GetLocal(xpHero, "MaxXP").AsNumber() - 149) < 1e-9,
    "four kills (100 XP) cross the 99 threshold: level 2, XP resets to 0, MaxXP 149");

// The threshold must not re-fire on the same pool: more kills without crossing again.
for (int kill = 5; kill <= 5; kill++)
{
    xpEngine.Variables.SetGlobal("EnemyKills", ValueBox.OfNumber(kill));
    xpEngine.Tick(1);
}
Check(Math.Abs(xpEngine.Variables.GetLocal(xpHero, "Level").AsNumber() - 2) < 1e-9,
    "a fifth kill (26 XP) stays under the new 149 cap: level stays 2, threshold never re-fires");

// ------------------------------------------------------------------
// Task 54 Part A: SkillData table — one row per skill, every attribute a field.
// ------------------------------------------------------------------

var skillParser = new EventParser();
SkillData.LoadData(skillParser.Parse(@"when game starts
  set FireMasteryCost to 1
  set FireMasteryMaxLevel to 5
  set FireMasteryPrereq to """"
  set FireMasteryPrereqLevel to 0
  set FireMasteryBuff to ""burn""
  set FireMasteryBuffAmount to 3

  set FireballCost to 1
  set FireballMaxLevel to 1
  set FireballPrereq to ""Fire Mastery""
  set FireballPrereqLevel to 3
  set FireballBuff to """"
  set FireballBuffAmount to 0
  set FireballSpell to ""Fireball""

  set IceMasteryCost to 1
  set IceMasteryMaxLevel to 5
  set IceMasteryPrereq to """"
  set IceMasteryPrereqLevel to 0
  set IceMasteryBuff to ""chill""
  set IceMasteryBuffAmount to 3
"));
Check(SkillData.TryGet(null, "FireMastery", out SkillStats fireMastery) &&
      fireMastery.Name == "FireMastery" && fireMastery.Cost == 1 && fireMastery.MaxLevel == 5 &&
      fireMastery.Prereq == "" && fireMastery.PrereqLevel == 0 && fireMastery.Buff == "burn" &&
      fireMastery.BuffAmount == 3 && fireMastery.Spell == "",
    "`<Skill><Field>` globals define a skill (case-insensitive lookup)");
Check(!SkillData.TryGet(null, "Banana", out _), "a skill nobody defined is not invented");
Check(SkillData.KnownNames(null).Contains("FireMastery") &&
      SkillData.KnownNames(null).Contains("Fireball") &&
      SkillData.KnownNames(null).Contains("IceMastery"),
    "the unknown-skill help lists what the project has");
Check(SkillData.CanonicalFor(null, "firemastery") == "FireMastery" &&
      SkillData.CanonicalFor(null, "FIREBALL") == "Fireball",
    "canonical row matching returns the file's own spelling");
Check(SkillData.TryGet(null, "Fireball", out SkillStats skillFireball) &&
      skillFireball.Cost == 1 && skillFireball.MaxLevel == 1 && skillFireball.Prereq == "Fire Mastery" &&
      skillFireball.PrereqLevel == 3 && skillFireball.Buff == "" && skillFireball.BuffAmount == 0 &&
      skillFireball.Spell == "Fireball",
    "a skill with a prerequisite and a spell unlock reads every field");
Check(SkillData.TryGet(null, "IceMastery", out SkillStats iceMastery) &&
      iceMastery.Buff == "chill" && iceMastery.BuffAmount == 3,
    "an ice skill reads its buff and amount");

// Fields the file never sets keep the built-in default.
Check(SkillData.TryGet(null, "Fireball", out SkillStats defaults) &&
      defaults.Cost == 1 && defaults.MaxLevel == 1,
    "unset fields keep their built-in default");

// A skill defined only as live globals (no data file) is still a valid row.
var liveOnly = new EventVariables();
liveOnly.SetGlobal("MysticBladeCost", ValueBox.OfNumber(2));
liveOnly.SetGlobal("MysticBladeMaxLevel", ValueBox.OfNumber(3));
Check(SkillData.TryGet(liveOnly, "MysticBlade", out SkillStats mystic) &&
      mystic.Cost == 2 && mystic.MaxLevel == 3,
    "a skill that exists only as live globals is a valid row");
Check(!SkillData.TryGet(liveOnly, "MysticBlade2", out _),
    "a live-global row needs at least one matching field");

// The shipped data file is the tree (SkillData.FileName names it), and it carries the three
// nodes the task names.
Check(SkillData.FileName == "SkillTree", "the skill table loads `SkillTree.events`, the one copy");
var skillDataEvents = skillParser.Parse(File.ReadAllText("Source/Game/GameFiles/SkillTree.events"));
Check(skillDataEvents.Events.Count == 1, "SkillTree.events parses (one `when game starts` block)");
SkillData.LoadData(skillDataEvents);
SkillData.TryGet(null, "FireMastery", out SkillStats skillFileFireMastery);
SkillData.TryGet(null, "Fireball", out SkillStats skillFileFireball);
SkillData.TryGet(null, "IceMastery", out SkillStats skillFileIceMastery);
Check(skillFileFireMastery != null && skillFileFireMastery.Buff == "burn" && skillFileFireMastery.BuffAmount == 3,
    "the shipped SkillTree.events defines Fire Mastery's burn buff");
Check(skillFileFireball != null && skillFileFireball.Spell == "Fireball" && skillFileFireball.PrereqLevel == 3,
    "Fireball unlocks the Fireball spell behind Fire Mastery level 3");
Check(skillFileIceMastery != null && skillFileIceMastery.Buff == "chill",
    "Ice Mastery grants the chill buff");
SkillData.LoadData(null);

// ------------------------------------------------------------------
// Task 54 Part B: spend skill point + point pool.
// ------------------------------------------------------------------

var skillVars = new EventVariables();
object skillActor = new object();
var spendParser = new EventParser();
var skillDataFile = spendParser.Parse(File.ReadAllText("Source/Game/GameFiles/SkillTree.events"));
SkillData.LoadData(skillDataFile);
SkillTree.AwardPoints(skillVars, skillActor, 5);
Check(SkillTree.ReadPoints(skillVars, skillActor) == 5, "awarded skill points read back");

// Spend once: Fire Mastery costs 1, max 5, no prerequisite.
Check(SkillTree.Spend(skillVars, skillActor, "fire mastery") == SkillSpendResult.Success,
    "spending a point on a known affordable skill succeeds");
Check(SkillTree.ReadPoints(skillVars, skillActor) == 4, "one point deducted");
Check(SkillTree.ReadLevel(skillVars, skillActor, "Fire Mastery") == 1, "level incremented to 1");

// Spending again raises it to 2; case and spacing do not matter.
Check(SkillTree.Spend(skillVars, skillActor, "FIRE MASTERY") == SkillSpendResult.Success &&
      SkillTree.ReadLevel(skillVars, skillActor, "FireMastery") == 2,
    "the level stacks and the lookup is case-insensitive");

// Fireball costs 1 but needs Fire Mastery at level 3 — blocked until the prereq is met.
Check(SkillTree.Spend(skillVars, skillActor, "Fireball") == SkillSpendResult.MissingPrerequisite &&
      SkillTree.ReadLevel(skillVars, skillActor, "Fireball") == 0,
    "a skill whose prerequisite is below the required level cannot be learned");

// Burn points up to the cap, then the cap gates.
while (SkillTree.ReadLevel(skillVars, skillActor, "Fire Mastery") < 5)
    SkillTree.Spend(skillVars, skillActor, "Fire Mastery");
Check(SkillTree.ReadLevel(skillVars, skillActor, "Fire Mastery") == 5, "reached the level cap");
SkillTree.AwardPoints(skillVars, skillActor, 1);
int pointsBeforeRefusal = SkillTree.ReadPoints(skillVars, skillActor);
Check(SkillTree.Spend(skillVars, skillActor, "Fire Mastery") == SkillSpendResult.AtMaxLevel,
    "at max level the spend is refused");
Check(SkillTree.ReadPoints(skillVars, skillActor) == pointsBeforeRefusal,
    "no points are spent on a refused spend");

// Unknown skill is refused without inventing anything.
Check(SkillTree.Spend(skillVars, skillActor, "Banana") == SkillSpendResult.UnknownSkill,
    "an unknown skill cannot be learned");

// No points → refused.
var broke = new EventVariables();
Check(SkillTree.Spend(broke, skillActor, "Fire Mastery") == SkillSpendResult.NoPoints,
    "with zero skill points the spend is refused");
Check(SkillTree.ReadLevel(broke, skillActor, "Fire Mastery") == 0, "nothing changed on a refusal");

// Fireball is now learnable: Fire Mastery is at 5 (meets prereq level 3) and we award a point.
SkillTree.AwardPoints(skillVars, skillActor, 1);
Check(SkillTree.Spend(skillVars, skillActor, "Fireball") == SkillSpendResult.Success &&
      SkillTree.ReadLevel(skillVars, skillActor, "Fireball") == 1,
    "once the prerequisite is met and a point is available, Fireball can be learned");

// Value reads.
Check(spendParser.Parse("when game starts\n  set X to my skill points\n").Events.Count == 1,
    "`my skill points` parses as a value");
Check(spendParser.Parse("when game starts\n  set X to my \"Fire Mastery\" level\n").Events.Count == 1,
    "`my \"<skill>\" level` parses as a value");

// Trigger parse: when skill learned "<skill>".
var skillTrigger = TriggerClassifier.Classify(spendParser.Parse(
    "when skill learned \"Fire Mastery\"\n  print \"audit\"\n").Events[0]);
Check(skillTrigger.Kind == TriggerKind.SkillLearned &&
      skillTrigger.RequireName == "Fire Mastery",
    "`when skill learned \"<skill>\"` classifies to SkillLearned with the skill name");
SkillData.LoadData(null);

// ------------------------------------------------------------------
// Task 54 Part C: effect application (stat, buff, spell unlock).
// ------------------------------------------------------------------

var effectParser = new EventParser();
SkillData.LoadData(effectParser.Parse(@"when game starts
  set PyromancyCost to 1
  set PyromancyMaxLevel to 3
  set PyromancyStat to ""FireDamage""

  set EmberCost to 1
  set EmberMaxLevel to 2
  set EmberBuff to ""burn""
  set EmberStat to ""FireDamage""

  set FireballCost to 1
  set FireballMaxLevel to 1
  set FireballSpell to ""Fireball""
"));
Check(SkillData.TryGet(null, "Pyromancy", out SkillStats pyromancy) &&
      pyromancy.Stat == "FireDamage",
    "a skill row reads its permanent Stat field");

var effectVars = new EventVariables();
object effectActor = new object();
var effectBuffs = new Buffs();
var effects = new SkillEffects();
SkillTree.AwardPoints(effectVars, effectActor, 3);
Check(SkillTree.Learn(effectVars, effectBuffs, effects, effectActor, "Pyromancy") == SkillSpendResult.Success &&
      Math.Abs(effectVars.GetLocal(effectActor, "FireDamage").AsNumber() - 1) < 1e-9,
    "learning a stat node adds one point to my <Stat>");
SkillTree.Learn(effectVars, effectBuffs, effects, effectActor, "Pyromancy");
SkillTree.Learn(effectVars, effectBuffs, effects, effectActor, "Pyromancy");
Check(Math.Abs(effectVars.GetLocal(effectActor, "FireDamage").AsNumber() - 3) < 1e-9,
    "three levels add +3 (one add per point)");
Check(effects.Applied.Count == 3, "each level is recorded separately");

// Same level twice is a no-op, not a double stack.
SkillData.TryGet(null, "Pyromancy", out SkillStats pyromancyStats);
Check(effects.Apply(effectVars, effectBuffs, effectActor, pyromancyStats, 3) == null &&
      Math.Abs(effectVars.GetLocal(effectActor, "FireDamage").AsNumber() - 3) < 1e-9,
    "re-applying the same (actor, skill, level) never double-stacks");

// A buff node applies a permanent buff that survives a long tick.
SkillTree.AwardPoints(effectVars, effectActor, 1);
Check(SkillTree.Learn(effectVars, effectBuffs, effects, effectActor, "Ember") == SkillSpendResult.Success &&
      effectBuffs.IsActive(effectActor, "burn"),
    "a buff node applies its named buff on learn");
effectBuffs.Tick(effectVars, 1000);
Check(effectBuffs.IsActive(effectActor, "burn") &&
      double.IsPositiveInfinity(effectBuffs.TimeLeft(effectActor, "burn")),
    "a skill buff is permanent: a long tick does not end it");
Check(Math.Abs(effectVars.GetLocal(effectActor, "FireDamage").AsNumber() - 4) < 1e-9,
    "Ember's stat add lands beside its buff");

// Reset takes back exactly what was recorded, no drift.
Check(effects.RemoveAll(effectVars, effectBuffs, effectActor),
    "reset removes the actor's recorded effects");
Check(Math.Abs(effectVars.GetLocal(effectActor, "FireDamage").AsNumber()) < 1e-9 &&
      !effectBuffs.IsActive(effectActor, "burn") &&
      effects.Applied.Count == 0,
    "reset subtracts exactly +4 and ends the buff");
Check(!effects.RemoveAll(effectVars, effectBuffs, effectActor),
    "a second reset has nothing left to take back");

// A skill never learned contributes nothing.
var untouchedEffects = new SkillEffects();
Check(!untouchedEffects.RemoveAll(effectVars, effectBuffs, effectActor),
    "a skill never learned contributes nothing to reset");

// Spell unlock: cast is refused until the node that names the spell is learned.
var spellParser2 = new EventParser();
SpellData.LoadData(spellParser2.Parse(@"when game starts
  set FireballMana to 10
  set FireballCooldown to 1.2
  set FireballDamage to 20
  set FireballBullet to ""Fireball""

  set HealMana to 15
  set HealCooldown to 2
  set HealBullet to """"
"));
var spellVars = new EventVariables();
object spellActor = new object();
spellVars.SetLocal(spellActor, "Mana", ValueBox.OfNumber(100));
Check(!SkillTree.IsSpellUnlocked(spellVars, spellActor, "Fireball"),
    "a spell named by a skill is locked before that skill is learned");
var lockedCast = SpellCasting.Decide(spellVars, new Cooldowns(), spellActor, "Fireball");
Check(lockedCast.Outcome == CastOutcome.Locked && !lockedCast.Cast,
    "cast refuses a locked spell before spending mana");
Check(Math.Abs(spellVars.GetLocal(spellActor, "Mana").AsNumber() - 100) < 1e-9,
    "a locked cast spends no mana");

var spellEffects = new SkillEffects();
SkillTree.AwardPoints(spellVars, spellActor, 1);
Check(SkillTree.Learn(spellVars, new Buffs(), spellEffects, spellActor, "Fireball") == SkillSpendResult.Success &&
      SkillTree.IsSpellUnlocked(spellVars, spellActor, "Fireball"),
    "learning the node unlocks its spell");
var unlockedCast = SpellCasting.Decide(spellVars, new Cooldowns(), spellActor, "Fireball");
Check(unlockedCast.Outcome == CastOutcome.Cast,
    "the unlocked spell casts normally");
Check(SkillTree.IsSpellUnlocked(spellVars, spellActor, "Heal"),
    "a spell no skill names stays unlocked, so a project without skill trees is unchanged");

// No skill table at all: every spell stays castable (backward compatibility).
SkillData.LoadData(null);
Check(SkillTree.IsSpellUnlocked(spellVars, spellActor, "Fireball"),
    "with no SkillData loaded, no spell is gated");

SpellData.LoadData(null);

// ------------------------------------------------------------------
// Task 54 Part D: reset skills — refund the points, take back the effects.
// ------------------------------------------------------------------

var resetParser = new EventParser();
SkillData.LoadData(resetParser.Parse(@"when game starts
  set PyromancyCost to 1
  set PyromancyMaxLevel to 3
  set PyromancyStat to ""FireDamage""

  set EmberCost to 1
  set EmberMaxLevel to 2
  set EmberBuff to ""burn""

  set FireballCost to 1
  set FireballMaxLevel to 1
  set FireballPrereq to ""Pyromancy""
  set FireballPrereqLevel to 2
  set FireballSpell to ""Fireball""
"));

var resetVars = new EventVariables();
object resetActor = new object();
var resetBuffs = new Buffs();
var resetEffects = new SkillEffects();
SkillTree.AwardPoints(resetVars, resetActor, 4);
Check(SkillTree.Learn(resetVars, resetBuffs, resetEffects, resetActor, "Pyromancy") == SkillSpendResult.Success &&
      SkillTree.Learn(resetVars, resetBuffs, resetEffects, resetActor, "Pyromancy") == SkillSpendResult.Success &&
      SkillTree.Learn(resetVars, resetBuffs, resetEffects, resetActor, "Fireball") == SkillSpendResult.Success &&
      SkillTree.Learn(resetVars, resetBuffs, resetEffects, resetActor, "Ember") == SkillSpendResult.Success,
    "two Pyromancy levels, Fireball and Ember are bought with four points");
Check(SkillTree.ReadPoints(resetVars, resetActor) == 0 &&
      SkillTree.ReadLevel(resetVars, resetActor, "Pyromancy") == 2 &&
      SkillTree.ReadLevel(resetVars, resetActor, "Fireball") == 1 &&
      SkillTree.ReadLevel(resetVars, resetActor, "Ember") == 1,
    "the spend left no points and the levels read back");
Check(Math.Abs(resetVars.GetLocal(resetActor, "FireDamage").AsNumber() - 2) < 1e-9 &&
      resetBuffs.IsActive(resetActor, "burn") &&
      SkillTree.IsSpellUnlocked(resetVars, resetActor, "Fireball"),
    "the learned nodes left their stat, buff and spell unlock in place");

Check(SkillTree.Reset(resetVars, resetBuffs, resetEffects, resetActor) == 4,
    "reset refunds one point per level learned");
Check(SkillTree.ReadPoints(resetVars, resetActor) == 4,
    "`my skill points` is back to what it was before any spend");
Check(SkillTree.ReadLevel(resetVars, resetActor, "Pyromancy") == 0 &&
      SkillTree.ReadLevel(resetVars, resetActor, "Fireball") == 0 &&
      SkillTree.ReadLevel(resetVars, resetActor, "Ember") == 0,
    "reset clears every learned level");
Check(Math.Abs(resetVars.GetLocal(resetActor, "FireDamage").AsNumber()) < 1e-9 &&
      !resetBuffs.IsActive(resetActor, "burn") &&
      resetEffects.Applied.Count == 0,
    "reset takes back exactly the stat adds and ends the recorded buffs");
Check(!SkillTree.IsSpellUnlocked(resetVars, resetActor, "Fireball"),
    "a spell the reset tree no longer reaches locks again");

Check(SkillTree.Reset(resetVars, resetBuffs, resetEffects, resetActor) == 0 &&
      SkillTree.ReadPoints(resetVars, resetActor) == 4,
    "a second reset has nothing to give back and mints no points");

var neverResetVars = new EventVariables();
object neverResetActor = new object();
SkillTree.AwardPoints(neverResetVars, neverResetActor, 2);
Check(SkillTree.Reset(neverResetVars, new Buffs(), new SkillEffects(), neverResetActor) == 0 &&
      SkillTree.ReadPoints(neverResetVars, neverResetActor) == 2,
    "a skill never learned contributes nothing to reset");

// Parse + trigger edges: `reset skills` is one action, `when skills reset` one trigger.
var resetSpec = ActionWords.Parse(
    resetParser.Parse("when me appears\n  reset skills\n").Events[0].Body[0].Words, _ => { });
Check(resetSpec.Verb == ActionVerb.ResetSkills,
    "`reset skills` parses to ResetSkills (and is not read as `restart scene`)");
Check(TriggerClassifier.Classify(resetParser.Parse("when skills reset\n  print \"audit\"\n").Events[0]).Kind ==
      TriggerKind.SkillsReset,
    "`when skills reset` classifies to SkillsReset");
Check(TriggerClassifier.Classify(resetParser.Parse("when my skills reset\n  print \"audit\"\n").Events[0]).Kind ==
      TriggerKind.SkillsReset,
    "`when my skills reset` reads the same");
SkillData.LoadData(null);

// ------------------------------------------------------------------
// Task 54 Part E: the shipped SkillTree.events, played end to end.
// ------------------------------------------------------------------

var treeParser = new EventParser();
var skillTreeEvents = treeParser.Parse(File.ReadAllText("Source/Game/GameFiles/SkillTree.events"));
Check(skillTreeEvents.Events.Count == 1, "SkillTree.events parses (one `when game starts` block)");
SkillData.LoadData(skillTreeEvents);
Check(SkillData.KnownSkills(null).Count == 6, "the shipped tree defines six nodes over three branches");
Check(SkillData.TryGet(null, "Lightning Mastery", out SkillStats lightningNode) &&
      lightningNode.Prereq == "Ice Mastery" && lightningNode.PrereqLevel == 2,
    "the lightning core is gated on the ice branch");
Check(SkillData.TryGet(null, "Storm Bolt", out SkillStats stormNode) &&
      stormNode.Prereq == "Fire Mastery" && stormNode.PrereqLevel == 2 &&
      stormNode.Spell == "StormBolt",
    "the lightning finisher cross-links back to fire and names its spell");

var treeRuntime = new EventRuntime();
var treeHero = new object();
var treeContext = new EventContext
{
    Variables = treeRuntime.Variables,
    World = treeRuntime.World,
    Me = treeHero,
    Runtime = treeRuntime,
};
SkillTree.AwardPoints(treeRuntime.Variables, treeHero, 10);

// spend -> level -> stat and buff
Check(SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Fire Mastery") ==
      SkillSpendResult.Success &&
      SkillTree.ReadLevel(treeRuntime.Variables, treeHero, "Fire Mastery") == 1 &&
      Math.Abs(treeRuntime.Variables.GetLocal(treeHero, "FireDamage").AsNumber() - 1) < 1e-9 &&
      treeRuntime.Buffs.IsActive(treeHero, "burn"),
    "one point buys level 1, its stat point and its buff");

// prerequisite gate: the activation waits for level 3, and a refusal costs nothing
int treePoints = SkillTree.ReadPoints(treeRuntime.Variables, treeHero);
Check(SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Fireball") ==
      SkillSpendResult.MissingPrerequisite &&
      SkillTree.ReadLevel(treeRuntime.Variables, treeHero, "Fireball") == 0 &&
      SkillTree.ReadPoints(treeRuntime.Variables, treeHero) == treePoints,
    "Fireball waits for Fire Mastery 3 and a refusal spends nothing");

SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Fire Mastery");
SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Fire Mastery");
Check(SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Fireball") ==
      SkillSpendResult.Success &&
      SkillTree.ReadLevel(treeRuntime.Variables, treeHero, "Fireball") == 1 &&
      SkillTree.IsSpellUnlocked(treeRuntime.Variables, treeHero, "Fireball"),
    "level 3 opens Fireball, level 1 and castable");

// cross gate: the lightning branch needs ice, which also brings its own buff
Check(SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Lightning Mastery") ==
      SkillSpendResult.MissingPrerequisite,
    "the lightning branch waits for the ice branch");
SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Ice Mastery");
SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Ice Mastery");
Check(treeRuntime.Buffs.IsActive(treeHero, "chill"), "Ice Mastery starts its chill buff");
Check(SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Lightning Mastery") ==
      SkillSpendResult.Success &&
      SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Storm Bolt") ==
      SkillSpendResult.Success,
    "ice 2 opens lightning, and fire 3 satisfies the finisher's fire prerequisite");
Check(SkillTree.IsSpellUnlocked(treeRuntime.Variables, treeHero, "StormBolt"),
    "the finisher unlocks the spell it names");

// maxed block: the level cap is the same state `is maxed` reads
SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Fire Mastery");
SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Fire Mastery");
Check(SkillTree.ReadLevel(treeRuntime.Variables, treeHero, "Fire Mastery") == 5 &&
      SkillTree.ReadPoints(treeRuntime.Variables, treeHero) == 0,
    "ten points buy the whole tree: Fire Mastery to its cap and every other node once");
// A point in hand, so the cap is the answer rather than the empty pool.
SkillTree.AwardPoints(treeRuntime.Variables, treeHero, 1);
int atCap = SkillTree.ReadPoints(treeRuntime.Variables, treeHero);
Check(SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Fire Mastery") ==
      SkillSpendResult.AtMaxLevel &&
      SkillTree.ReadPoints(treeRuntime.Variables, treeHero) == atCap &&
      SkillTree.ReadLevel(treeRuntime.Variables, treeHero, "Fire Mastery") == 5,
    "at the cap the spend is refused and keeps the point");

// the two condition words read the same state spend gates on
var learnedProg = new EventParser().Parse("when me appears\n  my \"Fire Mastery\" is learned\n");
var learnedNode = Conditions.Parse(learnedProg.Events[0].Body[0].Words);
Check(learnedNode.Kind == ConditionKind.SkillLearned && Conditions.Evaluate(learnedNode, treeContext),
    "`my \"<skill>\" is learned` is true for a node that was bought");
var maxedProg = new EventParser().Parse("when me appears\n  my \"Fire Mastery\" is maxed\n");
var maxedNode = Conditions.Parse(maxedProg.Events[0].Body[0].Words);
Check(maxedNode.Kind == ConditionKind.SkillMaxed && Conditions.Evaluate(maxedNode, treeContext),
    "`my \"<skill>\" is maxed` is true at the cap");
var notLearnedProg = new EventParser().Parse("when me appears\n  my \"Ice Armor\" is not learned\n");
var notLearnedNode = Conditions.Parse(notLearnedProg.Events[0].Body[0].Words);
Check(notLearnedNode.Kind == ConditionKind.SkillLearned && notLearnedNode.Negated &&
      Conditions.Evaluate(notLearnedNode, treeContext),
    "`is not learned` inverts it, and a node never bought is not learned");
var unmaxedProg = new EventParser().Parse("when me appears\n  my \"Ice Armor\" is maxed\n");
var unmaxedNode = Conditions.Parse(unmaxedProg.Events[0].Body[0].Words);
Check(unmaxedNode.Kind == ConditionKind.SkillMaxed && !Conditions.Evaluate(unmaxedNode, treeContext),
    "a node below its cap is not maxed (and one never bought is not either)");

// reset refund: every point back, every level, stat and buff gone
Check(SkillTree.Reset(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero) == 10,
    "reset refunds one point per level over the whole tree");
Check(SkillTree.ReadPoints(treeRuntime.Variables, treeHero) == 11 &&
      SkillTree.ReadLevel(treeRuntime.Variables, treeHero, "Fire Mastery") == 0 &&
      SkillTree.ReadLevel(treeRuntime.Variables, treeHero, "Fireball") == 0 &&
      SkillTree.ReadLevel(treeRuntime.Variables, treeHero, "Ice Mastery") == 0 &&
      SkillTree.ReadLevel(treeRuntime.Variables, treeHero, "Lightning Mastery") == 0 &&
      SkillTree.ReadLevel(treeRuntime.Variables, treeHero, "Storm Bolt") == 0,
    "every bought point is back (plus the one the cap refused) and every branch is unlearned");
Check(Math.Abs(treeRuntime.Variables.GetLocal(treeHero, "FireDamage").AsNumber()) < 1e-9 &&
      Math.Abs(treeRuntime.Variables.GetLocal(treeHero, "IceDamage").AsNumber()) < 1e-9 &&
      Math.Abs(treeRuntime.Variables.GetLocal(treeHero, "LightningDamage").AsNumber()) < 1e-9 &&
      !treeRuntime.Buffs.IsActive(treeHero, "burn") &&
      !treeRuntime.Buffs.IsActive(treeHero, "chill"),
    "the reset takes back every stat point and ends both branch buffs");
Check(!SkillTree.IsSpellUnlocked(treeRuntime.Variables, treeHero, "Fireball") &&
      !SkillTree.IsSpellUnlocked(treeRuntime.Variables, treeHero, "StormBolt"),
    "both unlocked spells lock again with the levels");
Check(!Conditions.Evaluate(learnedNode, treeContext),
    "`is learned` answers false once the reset cleared the level");

// relearn: the same tree can be bought again from scratch
Check(SkillTree.Learn(treeRuntime.Variables, treeRuntime.Buffs, treeRuntime.Skills, treeHero, "Fire Mastery") ==
      SkillSpendResult.Success &&
      SkillTree.ReadLevel(treeRuntime.Variables, treeHero, "Fire Mastery") == 1 &&
      SkillTree.ReadPoints(treeRuntime.Variables, treeHero) == 10 &&
      Math.Abs(treeRuntime.Variables.GetLocal(treeHero, "FireDamage").AsNumber() - 1) < 1e-9,
    "a reset tree is bought again from level 0 with the refunded points");
SkillData.LoadData(null);

// ------------------------------------------------------------------
// Task 54 wiring: RPG_Temp's hero spends the shipped tree.
// ------------------------------------------------------------------

// The live table is the shipped tree — same six nodes, same cross prerequisites.
var wiredSkills = new EventParser().Parse(File.ReadAllText("Source/Game/GameFiles/SkillTree.events"));
SkillData.LoadData(wiredSkills);
Check(SkillData.KnownSkills(null).Count == 6 &&
      SkillData.TryGet(null, "Storm Bolt", out SkillStats wiredStorm) &&
      wiredStorm.Spell == "StormBolt" &&
      SkillData.TryGet(null, "Ice Armor", out SkillStats wiredArmor) &&
      wiredArmor.Stat == "Armor",
    "the game's skill table is the shipped fire / ice / lightning tree");
SkillData.LoadData(null);

// The spell the lightning finisher unlocks exists, so learning the node makes it castable.
string wiringSpells = File.ReadAllText("Source/Game/GameFiles/SpellData.events");
Check(wiringSpells.Contains("set StormBoltMana") && wiringSpells.Contains("set StormBoltBullet") &&
      wiringSpells.Contains("set StormBoltElement to \"lightning\""),
    "SpellData.events carries the StormBolt row the tree's finisher names");

// The hero sheet is the wiring a player touches: points, F, T and the two-register label.
string heroWiring = File.ReadAllText("Source/Game/GameFiles/hero_rpg.events");
Check(heroWiring.Contains("add 2 to my skill points"),
    "the hero starts with two points, so the first press of the key does something");
Check(heroWiring.Contains("when F is pressed") &&
      heroWiring.Contains("spend skill point on \"Fire Mastery\""),
    "F spends a point on the fire branch");
Check(heroWiring.Contains("when T is pressed") && heroWiring.Contains("reset skills") &&
      heroWiring.Contains("when skills reset"),
    "T resets the tree, and the sheet reacts on the reset edge");
Check(heroWiring.Contains("my \"Fire Mastery\" level and my FireDamage"),
    "the level line carries the skill level and the stat that level raises");

// ------------------------------------------------------------------
// Task 55: synergies — one skill's effect scales with another skill's level.
// ------------------------------------------------------------------

var synergyParser = new EventParser();
SkillData.LoadData(synergyParser.Parse(File.ReadAllText("Source/Game/GameFiles/SkillTree.events")));
string synergySource = File.ReadAllText("Source/Game/GameFiles/Synergies.events");
var synergyProgram = synergyParser.Parse(synergySource);
Check(synergyProgram.Events.Count == 4,
    "Synergies.events parses its four blocks (appear, Fire Mastery, Ice Mastery, reset)");
Check(synergySource.Contains("my FireballBaseDamage + my \"Fire Mastery\" level * 5") &&
      synergySource.Contains("my ChillBaseSeconds + my \"Ice Mastery\" level"),
    "each synergy is one `set` line reading `my \"<other skill>\" level` — no new word");
Check(synergySource.Contains("if my \"Fire Mastery\" is learned") &&
      synergySource.Contains("if my \"Ice Mastery\" is learned"),
    "each scaling block is gated on the other skill being learned (Part B)");
Check(heroWiring.Contains("include \"Synergies\""),
    "the hero sheet pulls the synergy library in with one include line");

// Headless play: the shipped synergy sheet on an actor that spends the shipped tree.
var synergyWorld = new FakeWorld();
var synergyHero = new FakeActor("Hero");
synergyWorld.AddActor(synergyHero);
var synergyEngine = FreshEngine(synergyWorld);
var synergySheetProgram = synergyParser.Parse(synergySource + @"
when F is pressed
  spend skill point on ""Fire Mastery""

when G is pressed
  spend skill point on ""Ice Mastery""

when T is pressed
  reset skills
");
synergyEngine.AddSheet(synergyHero, synergySheetProgram, "Hero");
// The bridge half of `spend skill point` / `reset skills`, so the test presses a key instead of
// calling SkillTree directly — the sheet and its triggers are what is played.
synergyEngine.OnRawAction = (context, words) =>
{
    ActionSpec spec = ActionWords.Parse(words, _ => { });
    if (spec.Verb == ActionVerb.SpendSkillPoint)
    {
        SkillSpendResult outcome = SkillTree.Learn(context.Variables, context.Runtime?.Buffs,
            context.Runtime?.Skills, context.Me, spec.Thing);
        if (outcome == SkillSpendResult.Success)
        {
            string learned = SkillData.CanonicalFor(context.Variables, spec.Thing);
            context.Runtime?.RaisePush(context.Me, new PushSignal
            {
                Kind = TriggerKind.SkillLearned,
                Name = string.IsNullOrEmpty(learned) ? spec.Thing : learned,
            });
        }
    }
    else if (spec.Verb == ActionVerb.ResetSkills)
    {
        SkillTree.Reset(context.Variables, context.Runtime?.Buffs, context.Runtime?.Skills, context.Me);
        context.Runtime?.RaisePush(context.Me, new PushSignal { Kind = TriggerKind.SkillsReset });
    }
};

synergyEngine.Tick(0);
Check(Math.Abs(synergyEngine.Variables.GetLocal(synergyHero, "FireballDamage").AsNumber() - 20) < 1e-9 &&
      Math.Abs(synergyEngine.Variables.GetLocal(synergyHero, "ChillSeconds").AsNumber() - 2) < 1e-9,
    "`me appears` paints the base numbers (Fireball 20, Chill 2s) before any investment");

// Part B: a level edge with no level behind it applies nothing.
synergyEngine.RaisePush(synergyHero, new PushSignal { Kind = TriggerKind.SkillLearned, Name = "Fire Mastery" });
synergyEngine.Tick(0.05);
Check(SkillTree.ReadLevel(synergyEngine.Variables, synergyHero, "Fire Mastery") == 0 &&
      Math.Abs(synergyEngine.Variables.GetLocal(synergyHero, "FireballDamage").AsNumber() - 20) < 1e-9,
    "a synergy on an unlearned skill applies nothing");

// Three levels of Fire Mastery: 20 + 3 * 5 = 35, recomputed on each learn edge.
SkillTree.AwardPoints(synergyEngine.Variables, synergyHero, 3);
for (int i = 0; i < 3; i++)
{
    synergyEngine.RaisePush(synergyHero, new PushSignal { Kind = TriggerKind.KeyPressed, Name = "F" });
    synergyEngine.Tick(0.1 + i * 0.1);
}
Check(SkillTree.ReadLevel(synergyEngine.Variables, synergyHero, "Fire Mastery") == 3 &&
      Math.Abs(synergyEngine.Variables.GetLocal(synergyHero, "FireballDamage").AsNumber() - 35) < 1e-9,
    "three levels of Fire Mastery take Fireball damage to 20 + 3 * 5 = 35");

// Reset removes the bonus exactly: the level is gone and the formula puts the base back.
synergyEngine.RaisePush(synergyHero, new PushSignal { Kind = TriggerKind.KeyPressed, Name = "T" });
synergyEngine.Tick(0.5);
Check(SkillTree.ReadLevel(synergyEngine.Variables, synergyHero, "Fire Mastery") == 0 &&
      Math.Abs(synergyEngine.Variables.GetLocal(synergyHero, "FireballDamage").AsNumber() - 20) < 1e-9 &&
      Math.Abs(synergyEngine.Variables.GetLocal(synergyHero, "ChillSeconds").AsNumber() - 2) < 1e-9 &&
      SkillTree.ReadPoints(synergyEngine.Variables, synergyHero) == 3,
    "`reset skills` clears the level and the synergy bonus goes back to the base");

// The second synergy scales the duration it is read for: Ice Mastery 2 makes Chill 4 seconds.
for (int i = 0; i < 2; i++)
{
    synergyEngine.RaisePush(synergyHero, new PushSignal { Kind = TriggerKind.KeyPressed, Name = "G" });
    synergyEngine.Tick(0.6 + i * 0.1);
}
Check(SkillTree.ReadLevel(synergyEngine.Variables, synergyHero, "Ice Mastery") == 2 &&
      Math.Abs(synergyEngine.Variables.GetLocal(synergyHero, "ChillSeconds").AsNumber() - 4) < 1e-9,
    "two levels of Ice Mastery take Chill from 2 to 2 + 2 = 4 seconds");

SkillData.LoadData(null);

// ------------------------------------------------------------------
// Task 56: runewords — a rolled affix that grants a skill level.
// ------------------------------------------------------------------

var runeParser = new EventParser();
SkillData.LoadData(runeParser.Parse(File.ReadAllText("Source/Game/GameFiles/SkillTree.events")));
string runeAffixSource = File.ReadAllText("Source/Game/GameFiles/AffixData.events");
AffixData.LoadData(runeParser.Parse(runeAffixSource));
ItemData.LoadData(runeParser.Parse(File.ReadAllText("Source/Game/GameFiles/ItemData.events")));

// Part A: the shipped runeword row, gated to the bases a rune belongs on.
AffixDef runeOfFire = AffixData.DefOf(null, "RuneOfFire");
Check(runeOfFire != null && runeOfFire.Stat == "FireballLevel" &&
      runeOfFire.Min == 1 && runeOfFire.Max == 1 && runeOfFire.ItemLevel == 1 &&
      runeOfFire.Word == "+1 Fireball" && runeOfFire.Bases.Count == 3,
    "AffixData.events carries RuneOfFire: a fixed +1 Fireball on weapon, ring or amulet");
Check(ItemGenerator.Matches(runeOfFire, new ItemBase { Name = "Ring", Slot = "ring" }) &&
      ItemGenerator.Matches(runeOfFire, new ItemBase { Name = "Sword", Slot = "weapon" }) &&
      !ItemGenerator.Matches(runeOfFire, new ItemBase { Name = "Bag", Slot = "bag" }),
    "the runeword's Bases allow jewellery and weapons and refuse anything else");
Check(ItemGenerator.PoolFor(null, new ItemBase { Name = "Ring", Slot = "ring" }, 20)
        .Exists(a => a.Name == "RuneOfFire"),
    "the skill-level affix passes the stat guard, so a ring's pool can roll it");
Check(Math.Abs(ItemGenerator.RollValue(runeOfFire, 12, 0.5) - 1) < 1e-9,
    "a fixed affix stays +1 at every item level (a level-12 ring is not a +2 runeword)");

// Part A/B: a Rare roll with only the runeword in the pool always lands on it.
var runeTable = new EventParser();
AffixData.LoadData(runeTable.Parse(@"when game starts
  set RuneOfFireStat to ""FireballLevel""
  set RuneOfFireMin to 1
  set RuneOfFireMax to 1
  set RuneOfFireItemLevel to 1
  set RuneOfFireWord to ""+1 Fireball""
  set RuneOfFireBases to ""ring""
"));
Rng.Seed(4);
ItemRoll runeRoll = ItemGenerator.Roll(null, "Ring", "Rare", 1);
Check(runeRoll != null && runeRoll.AffixNames.SequenceEqual(new[] { "RuneOfFire" }) &&
      runeRoll.Stats.Exists(s => s.Stat == "FireballLevel" && Math.Abs(s.Value - 1) < 1e-9),
    "a rolled Rare ring carries RuneOfFire as a FireballLevel +1 stat");

// Part B: the equip/unequip path applies and reverses it, so `my "Fireball" level` moves.
var runeWorld = new FakeWorld();
var runeHero = new FakeActor("Hero");
var runeRingActor = new FakeActor("Ring");
runeWorld.AddActor(runeHero);
runeWorld.AddActor(runeRingActor);
var runeEngine = FreshEngine(runeWorld);
SkillTree.AwardPoints(runeEngine.Variables, runeHero, 4);
for (int i = 0; i < 3; i++)
    SkillTree.Learn(runeEngine.Variables, runeEngine.Buffs, runeEngine.Skills, runeHero, "Fire Mastery");
Check(SkillTree.Learn(runeEngine.Variables, runeEngine.Buffs, runeEngine.Skills, runeHero, "Fireball") ==
      SkillSpendResult.Success &&
      SkillTree.ReadLevel(runeEngine.Variables, runeHero, "Fireball") == 1,
    "the hero buys Fireball to level 1 before the rune");

runeEngine.Affixes.Stamp(runeRingActor, runeRoll);
runeEngine.BagAdd(runeHero, "Ring", runeRingActor);
Check(runeEngine.EquipFromBag(runeHero, "Ring") == "",
    "the runeword ring equips through the ordinary bag/slot path");
var runeContext = new EventContext
{
    Runtime = runeEngine,
    Variables = runeEngine.Variables,
    Me = runeHero,
};
Check(SkillTree.ReadLevel(runeEngine.Variables, runeHero, "Fireball") == 2 &&
      Math.Abs(runeContext.ReadMy("skill level Fireball").AsNumber() - 2) < 1e-9,
    "equipping it raises `my \"Fireball\" level` from 1 to 2");
Check(SkillTree.IsSpellUnlocked(runeEngine.Variables, runeHero, "Fireball"),
    "the boosted level keeps the spell the node unlocks castable");

runeEngine.UnequipItem(runeHero, "Ring");
Check(SkillTree.ReadLevel(runeEngine.Variables, runeHero, "Fireball") == 1 &&
      Math.Abs(runeContext.ReadMy("skill level Fireball").AsNumber() - 1) < 1e-9,
    "unequipping takes the runeword's level back (2 -> 1), exactly what it added");

// Reset while the rune is worn: the item's level is cleared with the tree but refunds no point,
// and unequipping it afterwards cannot take the level below zero.
runeEngine.BagAdd(runeHero, "Ring", runeRingActor);
Check(runeEngine.EquipFromBag(runeHero, "Ring") == "" &&
      SkillTree.ReadLevel(runeEngine.Variables, runeHero, "Fireball") == 2,
    "the runeword goes back on for the reset case (Fireball 1 -> 2)");
Check(SkillTree.Reset(runeEngine.Variables, runeEngine.Buffs, runeEngine.Skills, runeHero) == 4,
    "reset refunds the four levels the hero bought, not the rune's fifth");
Check(SkillTree.ReadLevel(runeEngine.Variables, runeHero, "Fireball") == 0 &&
      SkillTree.ReadLevel(runeEngine.Variables, runeHero, "Fire Mastery") == 0 &&
      SkillTree.ReadPoints(runeEngine.Variables, runeHero) == 4,
    "every level is cleared and the pool is exactly what the hero spent");
runeEngine.UnequipItem(runeHero, "Ring");
Check(SkillTree.ReadLevel(runeEngine.Variables, runeHero, "Fireball") == 0 &&
      Math.Abs(runeContext.ReadMy("skill level Fireball").AsNumber()) < 1e-9,
    "unequipping after the reset leaves the level at 0, never -1");

// The rune still works after a reset: the clamp is the floor, not a broken record.
runeEngine.BagAdd(runeHero, "Ring", runeRingActor);
Check(runeEngine.EquipFromBag(runeHero, "Ring") == "" &&
      SkillTree.ReadLevel(runeEngine.Variables, runeHero, "Fireball") == 1,
    "the rune grants its level again in a reset build (0 -> 1)");
runeEngine.UnequipItem(runeHero, "Ring");

// A level written by hand was never bought, so a reset clears it and refunds nothing.
var handVars = new EventVariables();
object handActor = new object();
handVars.SetLocal(handActor, "FireballLevel", ValueBox.OfNumber(3));
Check(SkillTree.Reset(handVars, new Buffs(), new SkillEffects(), handActor) == 0 &&
      SkillTree.ReadLevel(handVars, handActor, "Fireball") == 0 &&
      SkillTree.ReadPoints(handVars, handActor) == 0,
    "a level a sheet writes by hand is cleared but refunds no point");

// A skill no SkillTree row defines is not a stat: the spelling guard still refuses typos.
Check(ItemStats.CanonicalSkillLevel(null, "BananaLevel") == null &&
      ItemStats.Canonical("BananaLevel") == null,
    "`<Skill>Level` passes only for a skill the tree defines — a typo is still refused");

AffixData.LoadData(null);
ItemData.LoadData(null);
SkillData.LoadData(null);

    }
}
