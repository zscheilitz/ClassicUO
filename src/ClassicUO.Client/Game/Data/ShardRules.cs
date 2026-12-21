// SPDX-License-Identifier: BSD-2-Clause

using System;

using ClassicUO.Game.Managers;
using ClassicUO.Utility.Logging;

namespace ClassicUO.Game.Data
{
    /// <summary>
    /// Rules the server tells us -- at the character list, and again at login --
    /// because the client would otherwise decide them locally and get a different
    /// answer.
    ///
    /// Movement speed is the first. The client rate-limits its own walk requests at
    /// <see cref="MovementSpeed"/>'s step delays and will not queue more than
    /// Constants.MAX_STEP_COUNT unacknowledged steps; a server whose throttle is
    /// slower than that fills the queue and the player rubber-bands. The server is
    /// the authority on its own throttle, so it says what it is and we predict at
    /// that rate instead of at the one the OSI client shipped with in 1997.
    ///
    /// Name length is the reason the block arrives as early as it does. Character
    /// creation happens entirely in this scene -- the name box, the length it stops
    /// accepting at, and the validation behind the button -- so a shard that allows
    /// longer names than the sixteen the client ships with has to say so before the
    /// player types one, and there is no mobile to hang that on yet.
    ///
    /// Everything here is per-session. <see cref="Reset"/> puts the built-in
    /// defaults back -- on logout, and also when the login scene starts a new
    /// connection, because a player who reaches a character list and then goes
    /// elsewhere never passes through the game scene at all. A shard that says
    /// nothing gets stock behaviour, and one shard's rules never leak into the next.
    /// </summary>
    internal static class ShardRules
    {
        // Wire keys. Must match Scripts/Custom/ClientRules/ClientRuleSync.cs on the
        // server. Blocks are reserved by area: 0x0000 the sheet itself,
        // 0x0001-0x00FF movement, 0x0100-0x01FF character and naming.

        /// <summary>
        /// Which rule sheet the shard speaks, and the lowest client it vouches for:
        /// (sheet version &lt;&lt; 16) | minimum protocol.
        ///
        /// Key zero because the block arrives in key order, so this is read before
        /// any rule whose meaning a later sheet may have changed.
        /// </summary>
        public const ushort KEY_RULE_SHEET = 0x0000;

        public const ushort KEY_WALK_FOOT = 0x0001;
        public const ushort KEY_RUN_FOOT = 0x0002;
        public const ushort KEY_WALK_MOUNT = 0x0003;
        public const ushort KEY_RUN_MOUNT = 0x0004;

        /// <summary>Which ends of a bed a player on foot may step onto (0 neither, 1 the head, 2 both): Pathfinder.BedStep.</summary>
        public const ushort KEY_BED_HEADS = 0x0005;
        public const ushort KEY_MAX_NAME_LENGTH = 0x0100;

        // Character creation. Which of the client's own creation screens the shard
        // has any use for -- each of them decides something locally that this shard
        // then ignores, so the player is otherwise asked for a choice that is thrown
        // away, and in the skill pickers' case *made* to make it before Next works.
        public const ushort KEY_CREATION_PROFESSION = 0x0102;
        public const ushort KEY_CREATION_SKILL_PICKS = 0x0103;

        /// <summary>
        /// One key per race, KEY_CREATION_RACE_BASE + id, value 1 for offered.
        ///
        /// **The id is the server's, which is RaceType - 1**: ServUO numbers Human 0,
        /// Elf 1, Gargoyle 2, and this client's enum starts at one. The key tables
        /// are kept in step by hand and nothing checks them, so the off-by-one is
        /// written down at both ends rather than inferred at either.
        /// </summary>
        public const ushort KEY_CREATION_RACE_BASE = 0x0110;

        /// <summary>Races this client has buttons for.</summary>
        public const int CREATION_RACES = 3;

        // Ground clutter, 0x0200-0x0227: eight slots for each of the five seasons,
        // key = KEY_FLORA_BASE + season * FLORA_SLOTS_PER_SEASON + slot.
        public const ushort KEY_FLORA_BASE = 0x0200;

        public const int FLORA_SEASONS = 5;
        public const int FLORA_SLOTS_PER_SEASON = 8;

        /// <summary>The rule block layout this client understands.</summary>
        public const byte SUPPORTED_BLOCK_FORMAT = 1;

        /// <summary>
        /// The rule sheet this client knows the keys of, which is also what the hello
        /// sends as its protocol version: they are the same statement, and two
        /// numbers that had to move together would eventually not.
        ///
        ///     1   movement, name length, flora
        ///     2   character creation -- races, profession page, skill pickers
        ///     3   bed heads a player may step onto
        ///
        /// Unlike the block format, a mismatch is not fatal in either direction: a
        /// newer shard's unknown keys are skipped by their own length byte, and a
        /// newer client simply never hears about rules an older shard has no opinion
        /// on. Whether the shard minds is the shard's own business, and it says so in
        /// the low half of key 0x0000.
        /// </summary>
        public const byte PROTOCOL_VERSION = 3;

        /// <summary>True once a rule block has been received this session.</summary>
        public static bool Received { get; private set; }

        /// <summary>Rule sheet the shard said it speaks, or 0 if it said nothing.</summary>
        public static int ShardSheetVersion { get; private set; }

        /// <summary>
        /// Lowest client protocol the shard vouches for, or 0 if it said nothing.
        /// Above <see cref="PROTOCOL_VERSION"/> it is telling this build it is too
        /// old to be relied on here -- the shard decides what to do about that, this
        /// end only reports it.
        /// </summary>
        public static int RequiredProtocol { get; private set; }

        /// <summary>What the client decides on its own, and what a silent shard gets.</summary>
        public const int DEFAULT_MAX_NAME_LENGTH = 16;

        /// <summary>
        /// Ceiling on the above, whatever a shard asks for. Every name field in the
        /// protocol is a fixed thirty-byte ASCII block in both directions, so a
        /// longer name could not survive the round trip even with both ends agreeing
        /// to it -- it would simply arrive truncated.
        /// </summary>
        public const int MAX_NAME_LENGTH_CEILING = 30;

        /// <summary>
        /// Longest character name this shard accepts.
        ///
        /// Read by the character creation screen for its name box and for its own
        /// copy of the name validation. Both run before any packet is sent, which is
        /// why this rule cannot wait for login.
        /// </summary>
        public static int MaxNameLength { get; private set; } = DEFAULT_MAX_NAME_LENGTH;

        /// <summary>
        /// Whether a player on foot may step onto the head of a bed and sit up in it. A bed
        /// is impassable in tiledata, so without this the step is refused here and the shard
        /// never hears of it; with a shard that says nothing it stays refused.
        /// </summary>
        public static bool BedHeads { get; private set; }

        /// <summary>The same for the foot end, where a player sits on the side of the bed (value 2 of the same rule).</summary>
        public static bool BedFeet { get; private set; }

        /// <summary>
        /// Ground clutter the shard draws in place of the map's own: the art id the
        /// map holds, and the art id to draw instead, in eight slots for each season.
        ///
        /// The flora is map statics out of the same file the server reads, so none of
        /// this moves anything -- a gravestone drawn over a sapling keeps the sapling's
        /// collision and line of sight. It is paint.
        ///
        /// It arrives here rather than in seasons.txt because season is one byte on the
        /// wire: desolation's seventy-two swaps come with that byte or not at all, and a
        /// shard that wants two of them has no way to say so in the protocol. Consulted
        /// by SeasonManager ahead of its own table, so a graphic named here is the
        /// shard's and every other graphic is still the client's.
        /// </summary>
        private static readonly ushort[] _floraFrom = new ushort[FLORA_SEASONS * FLORA_SLOTS_PER_SEASON];
        private static readonly ushort[] _floraTo = new ushort[FLORA_SEASONS * FLORA_SLOTS_PER_SEASON];

        /// <summary>True while any slot is filled. The fast way out of the lookup.</summary>
        public static bool HasFlora { get; private set; }

        /// <summary>
        /// Which races creation offers, indexed by the server's race id.
        ///
        /// Not the same question as the feature flags already answer. Those decide
        /// whether Next is greyed out once Elf or Gargoyle is picked, which leaves
        /// the buttons on screen as dead ends; this decides whether they are drawn at
        /// all. A shard that says nothing gets both, exactly as before.
        /// </summary>
        private static readonly bool[] _creationRaces = { true, true, true };

        /// <summary>
        /// Whether to open the profession page. A shard whose every character is
        /// Advanced has nothing on it: the professions would override the stats the
        /// player set with a fixed template, and the server discards the choice.
        /// </summary>
        public static bool OffersProfessionPage { get; private set; } = true;

        /// <summary>
        /// Whether the Advanced page draws its skill pickers. A shard that allocates
        /// skills somewhere else discards these, and CreateCharTradeGump refuses Next
        /// until they are filled in -- so this is a gate removed, not just clutter.
        /// </summary>
        public static bool OffersSkillPicks { get; private set; } = true;

        /// <summary>Whether creation should draw a button for this race.</summary>
        public static bool OffersRace(RaceType race)
        {
            int id = (int) race - 1;

            if (id < 0 || id >= CREATION_RACES)
            {
                return true;
            }

            // Every race taken away is not a rule, it is a shard bug or a truncated
            // block, and a creation screen with no race at all cannot be finished.
            // Draw what the client shipped with instead.
            if (!_creationRaces[0] && !_creationRaces[1] && !_creationRaces[2])
            {
                return true;
            }

            return _creationRaces[id];
        }

        /// <summary>
        /// What this shard draws instead of <paramref name="graphic"/> in this season,
        /// or 0 for "nothing to say about it".
        /// </summary>
        public static ushort FloraSwap(Season season, ushort graphic)
        {
            int index = (int) season;

            if (!HasFlora || index < 0 || index >= FLORA_SEASONS)
            {
                return 0;
            }

            int at = index * FLORA_SLOTS_PER_SEASON;

            for (int i = at; i < at + FLORA_SLOTS_PER_SEASON; i++)
            {
                if (_floraTo[i] != 0 && _floraFrom[i] == graphic)
                {
                    return _floraTo[i];
                }
            }

            return 0;
        }

        /// <summary>
        /// Called before each block is read. Every push carries every rule the shard
        /// has, so the clutter table is rebuilt from the block rather than added to --
        /// which is what lets a shard take a row back on a live server instead of at
        /// the player's next login.
        /// </summary>
        public static void BeginBlock()
        {
            ClearFlora();
        }

        /// <summary>
        /// Apply one key/value pair. Unknown keys are ignored rather than rejected:        /// the server is free to send rules a newer client understands, and an older
        /// one should keep its default and carry on rather than refuse the block.
        /// </summary>
        public static void Apply(ushort key, int value)
        {
            switch (key)
            {
                case KEY_RULE_SHEET:
                    RuleSheet(value);
                    break;

                case KEY_WALK_FOOT:
                    MovementSpeed.STEP_DELAY_WALK = Sane(value, MovementSpeed.DEFAULT_STEP_DELAY_WALK);
                    break;

                case KEY_RUN_FOOT:
                    MovementSpeed.STEP_DELAY_RUN = Sane(value, MovementSpeed.DEFAULT_STEP_DELAY_RUN);
                    break;

                case KEY_WALK_MOUNT:
                    MovementSpeed.STEP_DELAY_MOUNT_WALK = Sane(value, MovementSpeed.DEFAULT_STEP_DELAY_MOUNT_WALK);
                    break;

                case KEY_RUN_MOUNT:
                    MovementSpeed.STEP_DELAY_MOUNT_RUN = Sane(value, MovementSpeed.DEFAULT_STEP_DELAY_MOUNT_RUN);
                    break;

                case KEY_BED_HEADS:
                    BedHeads = value != 0;
                    BedFeet = value >= 2;
                    break;

                case KEY_MAX_NAME_LENGTH:
                    MaxNameLength = NameLength(value);
                    break;

                case KEY_CREATION_PROFESSION:
                    OffersProfessionPage = value != 0;
                    break;

                case KEY_CREATION_SKILL_PICKS:
                    OffersSkillPicks = value != 0;
                    break;

                default:

                    if (key >= KEY_CREATION_RACE_BASE && key < KEY_CREATION_RACE_BASE + CREATION_RACES)
                    {
                        _creationRaces[key - KEY_CREATION_RACE_BASE] = value != 0;
                    }
                    else if (key >= KEY_FLORA_BASE && key < KEY_FLORA_BASE + FLORA_SEASONS * FLORA_SLOTS_PER_SEASON)
                    {
                        Flora(key - KEY_FLORA_BASE, value);
                    }
                    else
                    {
                        Log.Trace($"ShardRules: ignoring unknown key 0x{key:X4} = {value}");
                    }

                    break;
            }

            Received = true;
        }

        /// <summary>
        /// The sheet the shard is speaking, and the oldest client it vouches for.
        ///
        /// Neither is acted on here. Both ends already degrade correctly on their
        /// own -- unknown keys are skipped, unsent rules keep their defaults -- so
        /// this is a line in the log that turns "some rule did not take" from a
        /// mystery into a version mismatch somebody can name.
        /// </summary>
        private static void RuleSheet(int value)
        {
            ShardSheetVersion = (value >> 16) & 0xFFFF;
            RequiredProtocol = value & 0xFFFF;

            if (ShardSheetVersion > PROTOCOL_VERSION)
            {
                Log.Info
                (
                    $"ShardRules: shard speaks rule sheet {ShardSheetVersion}, this client knows {PROTOCOL_VERSION}. " +
                    "Rules newer than that are being skipped and their client defaults kept."
                );
            }

            if (RequiredProtocol > PROTOCOL_VERSION)
            {
                Log.Warn
                (
                    $"ShardRules: shard asks for client protocol {RequiredProtocol} and this one speaks {PROTOCOL_VERSION}. " +
                    "It may refuse the connection."
                );
            }
        }

        /// <summary>
        /// A step delay of zero would divide by zero in the animation lerp and a
        /// negative one would make every step instant, so a nonsense value falls back
        /// to the stock timing rather than wedging the client.
        /// </summary>
        private static int Sane(int value, int fallback)
        {
            if (value < 1 || value > 5000)
            {
                Log.Warn($"ShardRules: step delay {value} is out of range; keeping {fallback}.");

                return fallback;
            }

            return value;
        }

        /// <summary>
        /// A name limit the protocol cannot carry is a shard bug, and obeying it
        /// would hand the player a name that arrives at the server truncated. One
        /// below two would leave them unable to name a character at all. Either way
        /// the client keeps its own answer.
        /// </summary>
        private static int NameLength(int value)
        {
            if (value < 2 || value > MAX_NAME_LENGTH_CEILING)
            {
                Log.Warn($"ShardRules: name length {value} is out of range; keeping {DEFAULT_MAX_NAME_LENGTH}.");

                return DEFAULT_MAX_NAME_LENGTH;
            }

            return value;
        }

        /// <summary>
        /// One clutter slot: the art id the map holds in the high half, the art id to
        /// draw in the low half. Zero is an empty slot -- the shard saying it has
        /// nothing for this one, which is also how it takes a row back.
        /// </summary>
        private static void Flora(int slot, int value)
        {
            ushort from = (ushort) ((uint) value >> 16);
            ushort to = (ushort) value;

            if (value != 0 && (from == 0 || to == 0))
            {
                Log.Warn($"ShardRules: flora slot {slot} is half a swap (0x{from:X4} -> 0x{to:X4}); ignoring it.");

                return;
            }

            _floraFrom[slot] = from;
            _floraTo[slot] = to;

            if (to != 0)
            {
                HasFlora = true;
            }
        }

        private static void ClearFlora()
        {
            Array.Clear(_floraFrom, 0, _floraFrom.Length);
            Array.Clear(_floraTo, 0, _floraTo.Length);

            HasFlora = false;
        }

        /// <summary>Back to what the client ships with.</summary>
        public static void Reset()
        {
            MovementSpeed.STEP_DELAY_WALK = MovementSpeed.DEFAULT_STEP_DELAY_WALK;
            MovementSpeed.STEP_DELAY_RUN = MovementSpeed.DEFAULT_STEP_DELAY_RUN;
            MovementSpeed.STEP_DELAY_MOUNT_WALK = MovementSpeed.DEFAULT_STEP_DELAY_MOUNT_WALK;
            MovementSpeed.STEP_DELAY_MOUNT_RUN = MovementSpeed.DEFAULT_STEP_DELAY_MOUNT_RUN;

            BedHeads = false;
            BedFeet = false;

            MaxNameLength = DEFAULT_MAX_NAME_LENGTH;

            OffersProfessionPage = true;
            OffersSkillPicks = true;

            for (int i = 0; i < _creationRaces.Length; i++)
            {
                _creationRaces[i] = true;
            }

            ShardSheetVersion = 0;
            RequiredProtocol = 0;

            ClearFlora();

            Received = false;
        }
    }
}
