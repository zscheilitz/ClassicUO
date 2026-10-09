// SPDX-License-Identifier: BSD-2-Clause

using System;
using ClassicUO.Game.Data;
using ClassicUO.Game.Managers;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Game.Data
{
    /// <summary>
    /// Ground clutter a shard names for itself: keys 0x0200-0x0227 on the rule block,
    /// eight slots for each of the five seasons, each value a pair of art ids packed
    /// into the four bytes the block already carries.
    ///
    /// Worth testing because the season byte cannot express this. Desolation's
    /// seventy-two swaps arrive together with that byte or not at all, and a shard
    /// wanting two of them -- the graves, without the refuse and the blood -- has to
    /// say so out of band. The failure if the key arithmetic is wrong is not an error
    /// but a headstone in the wrong season, on every client at once.
    ///
    /// The other half of what is tested here is silence: nothing named leaves the
    /// client's own table alone, and a logout drops the whole thing, so the same
    /// build talking to an EA server draws that world exactly as Origin shipped it.
    /// </summary>
    public class ShardRulesFloraTests : IDisposable
    {
        private const ushort SAPLING = 0x0CE9;
        private const ushort OHII_TREE = 0x0C9E;
        private const ushort GRAVESTONE = 0x0ED7;

        /// <summary>A desolation row out of the client's own seasons.txt, named by nobody here.</summary>
        private const ushort STOCK_DESOLATION_GRAVE = 0x0ED7;

        public ShardRulesFloraTests()
        {
            ShardRules.Reset();
        }

        public void Dispose()
        {
            // The table is static and shared, and a shard's rules are per-session by
            // design; leave the next test the client's own defaults.
            ShardRules.Reset();
        }

        private static ushort Key(int season, int slot)
        {
            return (ushort)(ShardRules.KEY_FLORA_BASE + season * ShardRules.FLORA_SLOTS_PER_SEASON + slot);
        }

        private static int Packed(ushort from, ushort to)
        {
            return unchecked((int)(((uint)from << 16) | to));
        }

        private static void Push(params (int season, int slot, ushort from, ushort to)[] rows)
        {
            ShardRules.BeginBlock();

            foreach (var row in rows)
            {
                ShardRules.Apply(Key(row.season, row.slot), Packed(row.from, row.to));
            }
        }

        [Fact]
        public void A_Slot_Draws_The_Shards_Static_Instead()
        {
            Push((0, 0, SAPLING, GRAVESTONE));

            SeasonManager.GetSeasonGraphic(Season.Spring, SAPLING).Should().Be(GRAVESTONE);
        }

        [Fact]
        public void The_Key_Says_Which_Season()
        {
            // Spring is Felucca's here. A row landing a season out would put graves on
            // a facet nobody asked, and nothing would report it.
            Push((0, 0, SAPLING, GRAVESTONE));

            SeasonManager.GetSeasonGraphic(Season.Spring, SAPLING).Should().Be(GRAVESTONE);
            SeasonManager.GetSeasonGraphic(Season.Summer, SAPLING).Should().Be(SAPLING);
            SeasonManager.GetSeasonGraphic(Season.Fall, SAPLING).Should().NotBe(GRAVESTONE);

            Push((3, 5, SAPLING, GRAVESTONE));

            SeasonManager.GetSeasonGraphic(Season.Winter, SAPLING).Should().Be(GRAVESTONE);
            SeasonManager.GetSeasonGraphic(Season.Spring, SAPLING).Should().Be(SAPLING);
        }

        [Fact]
        public void Every_Slot_In_A_Season_Is_Read()
        {
            Push(
                (0, 0, SAPLING, GRAVESTONE),
                (0, ShardRules.FLORA_SLOTS_PER_SEASON - 1, OHII_TREE, 0x1182));

            SeasonManager.GetSeasonGraphic(Season.Spring, SAPLING).Should().Be(GRAVESTONE);
            SeasonManager.GetSeasonGraphic(Season.Spring, OHII_TREE).Should().Be(0x1182);
        }

        [Fact]
        public void A_Graphic_Nobody_Named_Still_Comes_From_The_Clients_Table()
        {
            // The push is an overlay, not a replacement. Desolation's own rows are in
            // seasons.txt and keep working, which is what leaves death's palette whole.
            Push((0, 0, SAPLING, GRAVESTONE));

            SeasonManager.GetSeasonGraphic(Season.Desolation, SAPLING).Should().Be(STOCK_DESOLATION_GRAVE);
            SeasonManager.GetSeasonGraphic(Season.Spring, 0x0C4E).Should().NotBe(GRAVESTONE);
        }

        [Fact]
        public void A_Block_Rebuilds_The_Table_Rather_Than_Adding_To_It()
        {
            Push((0, 0, SAPLING, GRAVESTONE));

            // The shard took the row out of its config and pushed again. Every block
            // carries every rule, so a row that stops being sent stops being drawn --
            // without that, taking a row back would need the player to relog.
            Push((0, 1, OHII_TREE, 0x1182));

            SeasonManager.GetSeasonGraphic(Season.Spring, SAPLING).Should().Be(SAPLING);
            SeasonManager.GetSeasonGraphic(Season.Spring, OHII_TREE).Should().Be(0x1182);
        }

        [Fact]
        public void Zero_Empties_A_Slot()
        {
            // What the server sends for a row it has, switched off. It has a key on the
            // wire either way, so this is the difference between off and never set.
            Push((0, 0, SAPLING, GRAVESTONE));

            ShardRules.BeginBlock();
            ShardRules.Apply(Key(0, 0), 0);

            ShardRules.HasFlora.Should().BeFalse();
            SeasonManager.GetSeasonGraphic(Season.Spring, SAPLING).Should().Be(SAPLING);
        }

        [Fact]
        public void Half_A_Swap_Is_Refused()
        {
            // Art id 0 is not a static. Drawing it would be an empty tile rather than a
            // visible error, so the slot keeps whatever it had.
            Push((0, 0, SAPLING, GRAVESTONE));

            ShardRules.Apply(Key(0, 0), Packed(SAPLING, 0));
            ShardRules.Apply(Key(0, 1), Packed(0, GRAVESTONE));

            SeasonManager.GetSeasonGraphic(Season.Spring, SAPLING).Should().Be(GRAVESTONE);
        }

        [Fact]
        public void A_Key_Past_The_Block_Is_Not_Flora()
        {
            // The range is exactly five seasons of eight. One past it is an unknown key,
            // ignored, and must not land in the last slot by arithmetic.
            ShardRules.BeginBlock();
            ShardRules.Apply(
                (ushort)(ShardRules.KEY_FLORA_BASE + ShardRules.FLORA_SEASONS * ShardRules.FLORA_SLOTS_PER_SEASON),
                Packed(SAPLING, GRAVESTONE));

            ShardRules.HasFlora.Should().BeFalse();
            SeasonManager.GetSeasonGraphic(Season.Desolation, SAPLING).Should().Be(STOCK_DESOLATION_GRAVE);
        }

        [Fact]
        public void Logout_Drops_The_Shards_Table()
        {
            // The guarantee that this build is still a stock client everywhere else:
            // one shard's look never follows the player to the next server.
            Push((0, 0, SAPLING, GRAVESTONE));

            ShardRules.Reset();

            ShardRules.HasFlora.Should().BeFalse();
            SeasonManager.GetSeasonGraphic(Season.Spring, SAPLING).Should().Be(SAPLING);
        }
    }
}
