// SPDX-License-Identifier: BSD-2-Clause

using System;
using ClassicUO.Game.Data;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Game.Data
{
    /// <summary>
    /// Which ends of a bed a player may step onto: key 0x0005 on the rule block. A
    /// client that allowed the step on a shard that does not would bounce off every bed, so
    /// the silence matters as much as the rule; and the shard has its own copy of the list of
    /// heads and of foot ends (BedSit and BedWalk in its Custom/Beds), so a graphic that
    /// changes here has to change there.
    /// </summary>
    public class ShardRulesBedHeadsTests : IDisposable
    {
        public ShardRulesBedHeadsTests()
        {
            ShardRules.Reset();
        }

        public void Dispose()
        {
            ShardRules.Reset();
        }

        [Fact]
        public void A_Shard_That_Says_Nothing_Leaves_Beds_In_The_Way()
        {
            ShardRules.BedHeads.Should().BeFalse();
            ShardRules.BedFeet.Should().BeFalse();
        }

        [Fact]
        public void One_Is_The_Head_Alone()
        {
            ShardRules.Apply(ShardRules.KEY_BED_HEADS, 1);
            ShardRules.BedHeads.Should().BeTrue();
            ShardRules.BedFeet.Should().BeFalse();
        }

        [Fact]
        public void Two_Is_Both_Ends()
        {
            ShardRules.Apply(ShardRules.KEY_BED_HEADS, 2);
            ShardRules.BedHeads.Should().BeTrue();
            ShardRules.BedFeet.Should().BeTrue();

            ShardRules.Apply(ShardRules.KEY_BED_HEADS, 0);
            ShardRules.BedHeads.Should().BeFalse();
            ShardRules.BedFeet.Should().BeFalse();
        }

        [Fact]
        public void The_Rule_Opens_And_Shuts_Them()
        {
            ShardRules.Apply(ShardRules.KEY_BED_HEADS, 1);
            ShardRules.BedHeads.Should().BeTrue();

            ShardRules.Apply(ShardRules.KEY_BED_HEADS, 0);
            ShardRules.BedHeads.Should().BeFalse();
        }

        [Fact]
        public void A_Logout_Drops_It()
        {
            ShardRules.Apply(ShardRules.KEY_BED_HEADS, 2);
            ShardRules.Reset();
            ShardRules.BedHeads.Should().BeFalse();
            ShardRules.BedFeet.Should().BeFalse();
        }

        [Fact]
        public void The_Heads_Are_The_Shards_Seventeen()
        {
            ushort[] shard =
            {
                0x0A5B, 0x0A5E, 0x0A63, 0x0A64, 0x0A66, 0x0A5D, 0x0A60, 0x0A69, 0x0A6A,
                0x0A81, 0x0A82, 0x0DB4, 0x0A70, 0x0A7A, 0x0A7C, 0x0A84, 0x0A8E
            };

            int heads = 0;

            for (int graphic = 0; graphic <= ushort.MaxValue; graphic++)
            {
                if (ChairTable.IsBedHead((ushort)graphic))
                {
                    heads++;
                    shard.Should().Contain((ushort)graphic);
                }
            }

            heads.Should().Be(shard.Length);
        }

        [Fact]
        public void The_Foot_Ends_Are_The_Shards_Twenty()
        {
            ushort[] shard =
            {
                0x0A5A, 0x0A5C, 0x0A5F, 0x0A65, 0x0A68, 0x0A61, 0x0A62, 0x0A6B,
                0x0A7E, 0x0A7F, 0x0DB0, 0x0DB1,
                0x0A71, 0x0A72, 0x0A78, 0x0A79, 0x0A86, 0x0A87, 0x0A8C, 0x0A8D
            };

            int feet = 0;

            for (int graphic = 0; graphic <= ushort.MaxValue; graphic++)
            {
                if (ChairTable.IsBedFoot((ushort)graphic))
                {
                    feet++;
                    shard.Should().Contain((ushort)graphic);
                    ChairTable.IsBedHead((ushort)graphic).Should().BeFalse();
                }

                if (ChairTable.IsBedFootBehind((ushort)graphic))
                {
                    ChairTable.IsBedFoot((ushort)graphic).Should().BeTrue();
                }
            }

            feet.Should().Be(shard.Length);
        }
    }
}
